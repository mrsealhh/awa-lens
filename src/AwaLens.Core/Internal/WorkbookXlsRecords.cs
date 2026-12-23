using System;
using System.Collections.Generic;
using System.Text;

namespace AwaLens.Core;

internal static partial class WorkbookXls
{
    private static ushort U16(byte[] b, int o)
    {
        if (o < 0 || o + 2 > b.Length) throw new WorkbookImportException(BadXls);
        return (ushort)(b[o] | (b[o + 1] << 8));
    }

    private static uint U32(byte[] b, int o)
    {
        if (o < 0 || o + 4 > b.Length) throw new WorkbookImportException(BadXls);
        return (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
    }

    private static byte[] Slice(byte[] b, int o, int len)
    {
        if (o < 0 || len < 0 || o + len > b.Length) throw new WorkbookImportException(BadXls);
        var result = new byte[len];
        if (len > 0) Buffer.BlockCopy(b, o, result, 0, len);
        return result;
    }

    private static XlsWorkbook ReadGlobals(byte[] stream)
    {
        if (stream.Length < 8) throw new WorkbookImportException(BadXls);
        int firstId = U16(stream, 0);
        int firstLen = U16(stream, 2);
        if (firstId != 0x0809 || firstLen < 4 || 4 + firstLen > stream.Length) throw new WorkbookImportException(BadXls);
        int version = U16(stream, 4);
        if (version != 0x0600) throw new WorkbookImportException(OldBiff);
        int bofType = U16(stream, 6);
        if (bofType != 0x0005) throw new WorkbookImportException(BadXls);

        var wb = new XlsWorkbook();
        int pos = 4 + firstLen;
        while (pos + 4 <= stream.Length)
        {
            int id = U16(stream, pos);
            int len = U16(stream, pos + 2);
            int dataOff = pos + 4;
            if (dataOff + len > stream.Length) throw new WorkbookImportException(BadXls);
            pos = dataOff + len;
            if (id == 0x000A) break;
            switch (id)
            {
                case 0x002F:
                    throw new WorkbookImportException(EncryptedXls);
                case 0x0022:
                    if (len >= 2) wb.Date1904 = U16(stream, dataOff) == 1;
                    break;
                case 0x003D:
                    if (len >= 12)
                    {
                        int active = U16(stream, dataOff + 10);
                        if (active >= 0) wb.ActiveTab = active;
                    }
                    break;
                case 0x0085:
                    if (len >= 8)
                    {
                        int sheetOffset = (int)U32(stream, dataOff);
                        byte state = stream[dataOff + 4];
                        byte kind = stream[dataOff + 5];
                        string name = DecodeShortString(stream, dataOff + 6, len - 6);
                        wb.Sheets.Add(new XlsSheetEntry
                        {
                            Name = name,
                            Index = wb.Sheets.Count,
                            Hidden = state != 0,
                            IsWorksheet = kind == 0,
                            Offset = sheetOffset,
                        });
                    }
                    break;
                case 0x041E:
                    if (len >= 5)
                    {
                        int fmtId = U16(stream, dataOff);
                        wb.Formats[fmtId] = DecodeUnicodeString(stream, dataOff + 2, len - 2);
                    }
                    break;
                case 0x00E0:
                    if (len >= 4) wb.XfFormatIds.Add(U16(stream, dataOff + 2));
                    break;
                case 0x00FC:
                    if (len < 8) throw new WorkbookImportException(BadXls);
                    {
                        var blocks = new List<byte[]> { Slice(stream, dataOff, len) };
                        while (pos + 4 <= stream.Length && U16(stream, pos) == 0x003C)
                        {
                            int clen = U16(stream, pos + 2);
                            int coff = pos + 4;
                            if (coff + clen > stream.Length) throw new WorkbookImportException(BadXls);
                            blocks.Add(Slice(stream, coff, clen));
                            pos = coff + clen;
                        }
                        ParseSst(blocks, wb.Sst);
                    }
                    break;
            }
        }
        return wb;
    }

    private static string DecodeShortString(byte[] data, int offset, int available)
    {
        if (available < 2 || offset < 0 || offset + available > data.Length) throw new WorkbookImportException(BadXls);
        int cch = data[offset];
        int flags = data[offset + 1];
        bool high = (flags & 1) != 0;
        int start = offset + 2;
        int need = high ? cch * 2 : cch;
        if (start + need > offset + available) throw new WorkbookImportException(BadXls);
        if (high) return Encoding.Unicode.GetString(data, start, need);
        var chars = new char[cch];
        for (int i = 0; i < cch; i++) chars[i] = (char)data[start + i];
        return new string(chars);
    }

    private static string DecodeUnicodeString(byte[] data, int offset, int available)
    {
        if (available < 3 || offset < 0 || offset + available > data.Length) throw new WorkbookImportException(BadXls);
        int cch = data[offset] | (data[offset + 1] << 8);
        int flags = data[offset + 2];
        bool high = (flags & 1) != 0;
        int start = offset + 3;
        int need = high ? cch * 2 : cch;
        if (start + need > offset + available) throw new WorkbookImportException(BadXls);
        if (high) return Encoding.Unicode.GetString(data, start, need);
        var chars = new char[cch];
        for (int i = 0; i < cch; i++) chars[i] = (char)data[start + i];
        return new string(chars);
    }

    private static void ParseSst(List<byte[]> blocks, List<string> output)
    {
        byte[] first = blocks[0];
        int total = (int)U32(first, 0);
        int unique = (int)U32(first, 4);
        if (unique < 0 || unique > 2_000_000) throw new WorkbookImportException(BadXls);
        var reader = new SstBlockReader(blocks, 8);
        for (int i = 0; i < unique; i++)
        {
            reader.SkipEmptyBlocks();
            if (reader.IsEnd) break;
            int cch = reader.ReadU16();
            byte flags = reader.ReadByte();
            bool high = (flags & 1) != 0;
            bool rich = (flags & 8) != 0;
            bool ext = (flags & 4) != 0;
            int runs = rich ? reader.ReadU16() : 0;
            int extSize = ext ? (int)reader.ReadU32() : 0;
            if (extSize < 0 || extSize > 20_000_000) throw new WorkbookImportException(BadXls);
            string text = reader.ReadChars(cch, high);
            if (runs > 0) reader.SkipBytes(runs * 4);
            if (extSize > 0) reader.SkipBytes(extSize);
            output.Add(text);
        }
        _ = total;
    }
}
