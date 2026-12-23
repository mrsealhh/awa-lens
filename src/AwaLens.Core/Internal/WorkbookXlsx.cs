using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace AwaLens.Core;

internal sealed class XlsxSheetEntry
{
    public string Name { get; init; } = "";
    public int Index { get; init; }
    public bool Hidden { get; init; }
    public string PartPath { get; init; } = "";
}

internal sealed class XlsxWorkbookModel : IDisposable
{
    public ZipArchive Archive { get; init; } = null!;
    public Dictionary<string, ZipArchiveEntry> Parts { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<XlsxSheetEntry> Sheets { get; } = new();
    public int ActiveTab { get; set; } = -1;
    public bool Date1904 { get; set; }
    public Dictionary<int, string> CustomFormats { get; } = new();
    public List<bool> XfIsDate { get; } = new();
    public List<string> SharedStrings { get; } = new();
    public string? SharedStringsPath { get; set; }
    public string? StylesPath { get; set; }

    public void Dispose()
    {
        Archive.Dispose();
    }
}

/// <summary>OOXML (.xlsx) 工作簿读取：纯 BCL ZipArchive + XmlReader / XDocument，禁用 DTD 与外部解析器。</summary>
internal static class WorkbookXlsx
{
    private const string MaxError = "Excel 文件内容损坏或格式不正确，无法读取。";

    public static bool HasWorkbookPart(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes, writable: false);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read, leaveOpen: true);
            ZipArchiveEntry? relsEntry = null;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string name = NormalizeName(entry.FullName);
                if (name.Length == 0) continue;
                names.Add(name);
                if (name.Equals("xl/workbook.xml", StringComparison.OrdinalIgnoreCase)) return true;
                if (name.Equals("_rels/.rels", StringComparison.OrdinalIgnoreCase)) relsEntry = entry;
            }
            if (relsEntry is null) return false;
            XDocument relDoc = LoadXml(ReadEntry(relsEntry));
            foreach (XElement rel in relDoc.Descendants())
            {
                if (!string.Equals(rel.Name.LocalName, "Relationship", StringComparison.Ordinal)) continue;
                string? type = rel.Attribute("Type")?.Value;
                if (type is null || !type.EndsWith("/officeDocument", StringComparison.OrdinalIgnoreCase)) continue;
                string? target = rel.Attribute("Target")?.Value;
                if (string.IsNullOrWhiteSpace(target)) continue;
                string resolved = ResolvePath("", target!);
                if (names.Contains(resolved)) return true;
            }
        }
        catch
        {
            // 不是合法 ZIP
        }
        return false;
    }

    public static IReadOnlyList<WorkbookSheetInfo> ListSheets(byte[] bytes)
    {
        using XlsxWorkbookModel model = OpenModel(bytes);
        int active = PickActiveIndex(model);
        var result = new List<WorkbookSheetInfo>();
        for (int i = 0; i < model.Sheets.Count; i++)
        {
            XlsxSheetEntry sheet = model.Sheets[i];
            if (sheet.Hidden) continue;
            result.Add(new WorkbookSheetInfo(sheet.Name, sheet.Index, sheet.Index == active, -1, -1));
        }
        return result;
    }

    public static LensDataset Parse(byte[] bytes, string datasetName, string sourceLabel, string? sheetName)
    {
        using XlsxWorkbookModel model = OpenModel(bytes);
        XlsxSheetEntry? selected = SelectSheet(model, sheetName);
        if (selected is null)
        {
            throw new WorkbookImportException("工作簿中没有可见的工作表，请取消隐藏或选择其他文件。");
        }
        LoadStyles(model);
        LoadSharedStrings(model);
        SheetGrid grid = ParseSheet(model, selected);
        if (grid.IsEmpty)
        {
            throw new WorkbookImportException($"工作表「{selected.Name}」为空，没有可导入的数据。");
        }
        List<string[]> records = grid.ToRecords();
        return WorkbookSupport.BuildDataset(records, datasetName, sourceLabel);
    }

    /// <summary>解析工作簿元数据与关系（不加载 styles / sharedStrings / 工作表 XML）。</summary>
    private static XlsxWorkbookModel OpenModel(byte[] bytes)
    {
        ZipArchive? archive = null;
        try
        {
            var ms = new MemoryStream(bytes, writable: false);
            archive = new ZipArchive(ms, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException)
        {
            throw new WorkbookImportException("Excel 文件已损坏或不是有效的 XLSX 压缩包，请重新导出后导入。");
        }

        var model = new XlsxWorkbookModel { Archive = archive };
        try
        {
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                string name = NormalizeName(entry.FullName);
                if (name.Length == 0 || entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                if (!model.Parts.ContainsKey(name)) model.Parts.Add(name, entry);
            }

            string workbookPath = "xl/workbook.xml";
            if (model.Parts.TryGetValue("_rels/.rels", out ZipArchiveEntry? rootRels))
            {
                XDocument relDoc = LoadXml(ReadEntry(rootRels));
                string? target = null;
                foreach (XElement rel in relDoc.Descendants())
                {
                    if (!string.Equals(rel.Name.LocalName, "Relationship", StringComparison.Ordinal)) continue;
                    string? type = rel.Attribute("Type")?.Value;
                    if (type is not null && type.EndsWith("/officeDocument", StringComparison.OrdinalIgnoreCase))
                    {
                        target = rel.Attribute("Target")?.Value;
                        if (!string.IsNullOrWhiteSpace(target)) break;
                    }
                }
                if (!string.IsNullOrWhiteSpace(target))
                {
                    string resolved = ResolvePath("", target!);
                    if (model.Parts.ContainsKey(resolved)) workbookPath = resolved;
                    else if (!model.Parts.ContainsKey("xl/workbook.xml"))
                    {
                        throw new WorkbookImportException("不是有效的 XLSX 工作簿：缺少工作簿主文件（" + resolved + "）。");
                    }
                }
            }

            if (!model.Parts.TryGetValue(workbookPath, out ZipArchiveEntry? workbookEntry))
            {
                if (model.Parts.TryGetValue("xl/workbook.xml", out ZipArchiveEntry? fallback))
                {
                    workbookEntry = fallback;
                    workbookPath = "xl/workbook.xml";
                }
                else
                {
                    throw new WorkbookImportException("不是有效的 XLSX 工作簿：缺少 xl/workbook.xml，请确认文件未损坏。");
                }
            }

            string workbookDir = DirectoryOf(workbookPath);
            var relTargets = new Dictionary<string, string>(StringComparer.Ordinal);
            string? sharedStringsPath = null;
            string? stylesPath = null;
            string relsPath = RelsPathFor(workbookPath);
            if (model.Parts.TryGetValue(relsPath, out ZipArchiveEntry? workbookRels))
            {
                XDocument relDoc = LoadXml(ReadEntry(workbookRels));
                foreach (XElement rel in relDoc.Descendants())
                {
                    if (!string.Equals(rel.Name.LocalName, "Relationship", StringComparison.Ordinal)) continue;
                    string? id = rel.Attribute("Id")?.Value;
                    string? target = rel.Attribute("Target")?.Value;
                    if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(target)) continue;
                    string? mode = rel.Attribute("TargetMode")?.Value;
                    if (string.Equals(mode, "External", StringComparison.OrdinalIgnoreCase)) continue;
                    string resolved = ResolvePath(workbookDir, target!);
                    relTargets[id!] = resolved;
                    string? type = rel.Attribute("Type")?.Value ?? "";
                    if (type.EndsWith("/sharedStrings", StringComparison.OrdinalIgnoreCase)) sharedStringsPath = resolved;
                    else if (type.EndsWith("/styles", StringComparison.OrdinalIgnoreCase)) stylesPath = resolved;
                }
            }
            if (sharedStringsPath is null)
            {
                string candidate = CombinePath(workbookDir, "sharedStrings.xml");
                if (model.Parts.ContainsKey(candidate)) sharedStringsPath = candidate;
            }
            if (stylesPath is null)
            {
                string candidate = CombinePath(workbookDir, "styles.xml");
                if (model.Parts.ContainsKey(candidate)) stylesPath = candidate;
            }
            model.SharedStringsPath = sharedStringsPath;
            model.StylesPath = stylesPath;

            XDocument wbDoc = LoadXml(ReadEntry(workbookEntry!));
            XElement? workbookPr = null;
            XElement? workbookView = null;
            foreach (XElement el in wbDoc.Descendants())
            {
                string local = el.Name.LocalName;
                if (workbookPr is null && local == "workbookPr") workbookPr = el;
                else if (workbookView is null && local == "workbookView") workbookView = el;
                else if (local == "sheet")
                {
                    string name = el.Attribute("name")?.Value ?? ("Sheet" + (model.Sheets.Count + 1).ToString(CultureInfo.InvariantCulture));
                    string state = el.Attribute("state")?.Value ?? "";
                    bool hidden = state.Equals("hidden", StringComparison.OrdinalIgnoreCase)
                        || state.Equals("veryHidden", StringComparison.OrdinalIgnoreCase);
                    string? rid = null;
                    foreach (XAttribute attr in el.Attributes())
                    {
                        if (string.Equals(attr.Name.LocalName, "id", StringComparison.Ordinal))
                        {
                            rid = attr.Value;
                            break;
                        }
                    }
                    int index = model.Sheets.Count;
                    string partPath;
                    if (!string.IsNullOrEmpty(rid) && relTargets.TryGetValue(rid!, out string? relPart))
                    {
                        partPath = relPart;
                    }
                    else
                    {
                        partPath = CombinePath(workbookDir, "worksheets/sheet" + (index + 1).ToString(CultureInfo.InvariantCulture) + ".xml");
                    }
                    model.Sheets.Add(new XlsxSheetEntry { Name = name, Index = index, Hidden = hidden, PartPath = partPath });
                }
            }

            if (workbookPr is not null)
            {
                string? d1904 = workbookPr.Attribute("date1904")?.Value;
                model.Date1904 = d1904 == "1" || string.Equals(d1904, "true", StringComparison.OrdinalIgnoreCase);
            }
            if (workbookView is not null)
            {
                string? activeTab = workbookView.Attribute("activeTab")?.Value;
                if (int.TryParse(activeTab, NumberStyles.Integer, CultureInfo.InvariantCulture, out int tab) && tab >= 0)
                {
                    model.ActiveTab = tab;
                }
            }
        }
        catch (WorkbookImportException)
        {
            archive.Dispose();
            throw;
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException or IOException or NotSupportedException or ArgumentException or FormatException)
        {
            archive.Dispose();
            throw new WorkbookImportException(MaxError);
        }
        return model;
    }

    private static int PickActiveIndex(XlsxWorkbookModel model)
    {
        if (model.ActiveTab >= 0 && model.ActiveTab < model.Sheets.Count && !model.Sheets[model.ActiveTab].Hidden)
        {
            return model.Sheets[model.ActiveTab].Index;
        }
        for (int i = 0; i < model.Sheets.Count; i++)
        {
            if (!model.Sheets[i].Hidden) return model.Sheets[i].Index;
        }
        return -1;
    }

    private static XlsxSheetEntry? SelectSheet(XlsxWorkbookModel model, string? sheetName)
    {
        if (model.Sheets.Count == 0)
        {
            throw new WorkbookImportException("工作簿中没有工作表，无法导入。");
        }
        if (!string.IsNullOrWhiteSpace(sheetName))
        {
            string wanted = sheetName!.Trim();
            foreach (XlsxSheetEntry s in model.Sheets)
            {
                if (string.Equals(s.Name.Trim(), wanted, StringComparison.Ordinal)) return s;
            }
            string names = string.Join("、", model.Sheets.ConvertAll(s => s.Name));
            throw new WorkbookImportException($"未找到工作表「{wanted}」，可用工作表：{names}。");
        }
        // 默认选择首个可见工作表（跳过隐藏表）。
        foreach (XlsxSheetEntry s in model.Sheets)
        {
            if (!s.Hidden) return s;
        }
        return null;
    }

    private static void LoadStyles(XlsxWorkbookModel model)
    {
        if (model.StylesPath is null || !model.Parts.TryGetValue(model.StylesPath, out ZipArchiveEntry? entry)) return;
        XDocument doc = LoadXml(ReadEntry(entry));
        foreach (XElement el in doc.Descendants())
        {
            if (string.Equals(el.Name.LocalName, "numFmt", StringComparison.Ordinal))
            {
                string? idText = el.Attribute("numFmtId")?.Value;
                string? code = el.Attribute("formatCode")?.Value;
                if (int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && code is not null)
                {
                    model.CustomFormats[id] = code;
                }
            }
        }
        XElement? cellXfs = null;
        foreach (XElement el in doc.Descendants())
        {
            if (string.Equals(el.Name.LocalName, "cellXfs", StringComparison.Ordinal))
            {
                cellXfs = el;
                break;
            }
        }
        if (cellXfs is null) return;
        foreach (XElement xf in cellXfs.Elements())
        {
            if (!string.Equals(xf.Name.LocalName, "xf", StringComparison.Ordinal)) continue;
            string? idText = xf.Attribute("numFmtId")?.Value;
            int id = 0;
            if (!string.IsNullOrEmpty(idText)) int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out id);
            model.XfIsDate.Add(WorkbookSupport.IsDateFormat(id, model.CustomFormats));
        }
    }

    private static void LoadSharedStrings(XlsxWorkbookModel model)
    {
        if (model.SharedStringsPath is null || !model.Parts.TryGetValue(model.SharedStringsPath, out ZipArchiveEntry? entry)) return;
        byte[] xml = ReadEntry(entry);
        using var ms = new MemoryStream(xml, writable: false);
        using XmlReader reader = CreateReader(ms);
        if (!reader.Read()) return;
        while (!reader.EOF)
        {
            if (reader.NodeType == XmlNodeType.Element && string.Equals(reader.LocalName, "si", StringComparison.Ordinal))
            {
                model.SharedStrings.Add(ReadRichContainer(reader, "si"));
                reader.Read();
                continue;
            }
            reader.Read();
        }
    }

    private static SheetGrid ParseSheet(XlsxWorkbookModel model, XlsxSheetEntry sheet)
    {
        if (!model.Parts.TryGetValue(sheet.PartPath, out ZipArchiveEntry? entry))
        {
            throw new WorkbookImportException($"找不到工作表「{sheet.Name}」的内容（{sheet.PartPath}），文件可能已损坏。");
        }
        byte[] xml = ReadEntry(entry);
        var grid = new SheetGrid();
        using var ms = new MemoryStream(xml, writable: false);
        using XmlReader reader = CreateReader(ms);
        if (!reader.Read()) throw new WorkbookImportException(MaxError);

        int currentRow = 0;
        int nextRow = 0;
        int nextCol = 0;
        long cellCount = 0;
        while (!reader.EOF)
        {
            if (reader.NodeType == XmlNodeType.Element)
            {
                if (string.Equals(reader.LocalName, "row", StringComparison.Ordinal))
                {
                    string? rAttr = reader.GetAttribute("r");
                    if (int.TryParse(rAttr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rowNum) && rowNum > 0)
                    {
                        currentRow = rowNum - 1;
                    }
                    else
                    {
                        currentRow = nextRow;
                    }
                    nextRow = currentRow + 1;
                    nextCol = 0;
                }
                else if (string.Equals(reader.LocalName, "c", StringComparison.Ordinal))
                {
                    cellCount++;
                    if (cellCount > WorkbookSupport.MaxCells)
                    {
                        throw new WorkbookImportException("工作表单元格数量超过 300,000 个上限，请拆分或精简后再导入。");
                    }
                    int col;
                    string? cellRef = reader.GetAttribute("r");
                    if (cellRef is not null && TryParseColumnIndex(cellRef, out int parsedCol))
                    {
                        col = parsedCol;
                    }
                    else
                    {
                        col = nextCol;
                    }
                    nextCol = col + 1;
                    ParseCell(reader, model, grid, currentRow, col);
                }
            }
            reader.Read();
        }
        return grid;
    }

    private static void ParseCell(XmlReader reader, XlsxWorkbookModel model, SheetGrid grid, int row, int col)
    {
        string type = reader.GetAttribute("t") ?? "";
        int styleIndex = -1;
        string? sAttr = reader.GetAttribute("s");
        if (!string.IsNullOrEmpty(sAttr)) int.TryParse(sAttr, NumberStyles.Integer, CultureInfo.InvariantCulture, out styleIndex);

        if (reader.IsEmptyElement) return;
        int cellDepth = reader.Depth;
        string? rawValue = null;
        string? inlineValue = null;
        reader.Read();
        while (!reader.EOF)
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == cellDepth)
            {
                break;
            }
            if (reader.NodeType == XmlNodeType.Element)
            {
                string local = reader.LocalName;
                if (local == "v")
                {
                    rawValue = reader.ReadElementContentAsString();
                    continue;
                }
                if (local == "is")
                {
                    if (reader.IsEmptyElement)
                    {
                        inlineValue = "";
                        reader.Read();
                    }
                    else
                    {
                        inlineValue = ReadRichContainer(reader, "is");
                        reader.Read();
                    }
                    continue;
                }
                if (local == "f")
                {
                    if (reader.IsEmptyElement) reader.Read();
                    else reader.Skip();
                    continue;
                }
            }
            reader.Read();
        }

        string value = ConvertCellValue(type, styleIndex, rawValue, inlineValue, model);
        if (value.Length > 0) grid.Add(row, col, value);
    }

    private static string ConvertCellValue(string type, int styleIndex, string? rawValue, string? inlineValue, XlsxWorkbookModel model)
    {
        if (type == "inlineStr")
        {
            if (inlineValue is not null) return inlineValue;
            if (rawValue is null) return "";
            return rawValue;
        }
        if (rawValue is null) return "";
        switch (type)
        {
            case "s":
                if (int.TryParse(rawValue.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx)
                    && idx >= 0 && idx < model.SharedStrings.Count)
                {
                    return model.SharedStrings[idx];
                }
                return "";
            case "b":
                {
                    string b = rawValue.Trim();
                    if (b == "1" || b.Equals("true", StringComparison.OrdinalIgnoreCase)) return "true";
                    if (b == "0" || b.Equals("false", StringComparison.OrdinalIgnoreCase)) return "false";
                    return b;
                }
            case "e":
                return "";
            case "str":
                return rawValue;
            case "d":
                return WorkbookSupport.IsoDateToText(rawValue);
            default:
                {
                    string trimmed = rawValue.Trim();
                    if (trimmed.Length == 0) return "";
                    bool isDateStyle = styleIndex >= 0 && styleIndex < model.XfIsDate.Count && model.XfIsDate[styleIndex];
                    if (isDateStyle && double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double serial))
                    {
                        string? converted = WorkbookSupport.ExcelSerialToText(serial, model.Date1904);
                        if (converted is not null) return converted;
                    }
                    return trimmed;
                }
        }
    }

    private static bool TryParseColumnIndex(string cellRef, out int col)
    {
        col = 0;
        int i = 0;
        int n = cellRef.Length;
        while (i < n)
        {
            char c = cellRef[i];
            if (c >= 'a' && c <= 'z') c = (char)(c - 32);
            if (c < 'A' || c > 'Z') break;
            col = checked(col * 26 + (c - 'A' + 1));
            i++;
        }
        if (i == 0) return false;
        col -= 1;
        if (col < 0) return false;
        // 末尾若有数字行号忽略；纯字母列引用也允许。
        return true;
    }

    private static string ReadRichContainer(XmlReader reader, string containerLocal)
    {
        if (reader.IsEmptyElement) return "";
        int rootDepth = reader.Depth;
        var sb = new StringBuilder();
        int phoneticDepth = -1;
        reader.Read();
        while (!reader.EOF)
        {
            if (reader.NodeType == XmlNodeType.EndElement)
            {
                if (reader.Depth == rootDepth && string.Equals(reader.LocalName, containerLocal, StringComparison.Ordinal))
                {
                    break;
                }
                if (phoneticDepth >= 0 && reader.Depth == phoneticDepth && string.Equals(reader.LocalName, "rPh", StringComparison.Ordinal))
                {
                    phoneticDepth = -1;
                }
                reader.Read();
                continue;
            }
            if (reader.NodeType == XmlNodeType.Element)
            {
                if (phoneticDepth < 0 && string.Equals(reader.LocalName, "rPh", StringComparison.Ordinal))
                {
                    if (!reader.IsEmptyElement) phoneticDepth = reader.Depth;
                    reader.Read();
                    continue;
                }
                if (phoneticDepth < 0 && string.Equals(reader.LocalName, "t", StringComparison.Ordinal))
                {
                    string text = reader.ReadElementContentAsString();
                    sb.Append(text);
                    continue;
                }
            }
            reader.Read();
        }
        return sb.ToString();
    }

    private static XmlReader CreateReader(Stream stream)
    {
        return XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = false,
            CloseInput = false,
        });
    }

    private static XDocument LoadXml(byte[] data)
    {
        using var ms = new MemoryStream(data, writable: false);
        using XmlReader reader = CreateReader(ms);
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static byte[] ReadEntry(ZipArchiveEntry entry)
    {
        if (entry.Length > WorkbookSupport.MaxEntryBytes)
        {
            throw new WorkbookImportException("Excel 文件内的工作表内容过大（解压后超过 64MB），请精简后再导入。");
        }
        using Stream stream = entry.Open();
        using var ms = new MemoryStream();
        byte[] buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > WorkbookSupport.MaxEntryBytes)
            {
                throw new WorkbookImportException("Excel 文件内的工作表内容过大（解压后超过 64MB），请精简后再导入。");
            }
            ms.Write(buffer, 0, read);
        }
        return ms.ToArray();
    }

    private static string NormalizeName(string name)
    {
        return name.Replace((char)92, '/').TrimStart('/');
    }

    private static string DirectoryOf(string path)
    {
        int slash = path.LastIndexOf('/');
        return slash > 0 ? path.Substring(0, slash) : "";
    }

    private static string RelsPathFor(string partPath)
    {
        int slash = partPath.LastIndexOf('/');
        string dir = slash > 0 ? partPath.Substring(0, slash) : "";
        string file = slash >= 0 ? partPath.Substring(slash + 1) : partPath;
        return (dir.Length > 0 ? dir + "/" : "") + "_rels/" + file + ".rels";
    }

    private static string CombinePath(string dir, string relative)
    {
        if (relative.StartsWith("/", StringComparison.Ordinal)) return relative.TrimStart('/');
        return ResolvePath(dir, relative);
    }

    private static string ResolvePath(string baseDir, string target)
    {
        string t = target.Replace((char)92, '/');
        try
        {
            if (t.IndexOf('%') >= 0) t = Uri.UnescapeDataString(t);
        }
        catch (UriFormatException)
        {
            // 保留原始 target
        }
        string combined;
        if (t.StartsWith("/", StringComparison.Ordinal))
        {
            combined = t.TrimStart('/');
        }
        else if (baseDir.Length > 0)
        {
            combined = baseDir.TrimEnd('/') + "/" + t;
        }
        else
        {
            combined = t;
        }
        var parts = combined.Split('/');
        var stack = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p.Length == 0 || p == ".") continue;
            if (p == "..")
            {
                if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
            }
            else
            {
                stack.Add(p);
            }
        }
        return string.Join("/", stack);
    }
}
