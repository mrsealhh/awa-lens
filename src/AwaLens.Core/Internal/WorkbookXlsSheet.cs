using System;
using System.Collections.Generic;
using System.Globalization;

namespace AwaLens.Core;

internal static partial class WorkbookXls
{
    private static SheetGrid ParseSheet(byte[] stream, XlsWorkbook wb, XlsSheetEntry sheet)
    {
        int pos = sheet.Offset;
        if (pos < 0 || pos + 4 > stream.Length) throw new WorkbookImportException(BadXls);
        if (U16(stream, pos) != 0x0809) throw new WorkbookImportException(BadXls);
        int firstLen = U16(stream, pos + 2);
        if (pos + 4 + firstLen > stream.Length) throw new WorkbookImportException(BadXls);
        pos += 4 + firstLen;

        var grid = new SheetGrid();
        int cellCount = 0;
        int depth = 1;
        int pendingRow = -1;
        int pendingCol = -1;
        bool pendingString = false;

        void AddValue(int row, int col, string? value)
        {
            cellCount++;
            if (cellCount > WorkbookSupport.MaxCells)
            {
                throw new WorkbookImportException("工作表单元格数量超过 300,000 个上限，请拆分或精简后再导入。");
            }
            if (!string.IsNullOrEmpty(value)) grid.Add(row, col, value);
        }

        while (pos + 4 <= stream.Length && depth > 0)
        {
            int id = U16(stream, pos);
            int len = U16(stream, pos + 2);
            int dataOff = pos + 4;
            if (dataOff + len > stream.Length) throw new WorkbookImportException(BadXls);
            pos = dataOff + len;

            if (id == 0x0809)
            {
                depth++;
                continue;
            }
            if (id == 0x000A)
            {
                depth--;
                if (depth == 0) break;
                continue;
            }
            if (depth > 1) continue;
            if (pendingString && id != 0x0207) pendingString = false;

            switch (id)
            {
                case 0x00FD:
                    if (len >= 10)
                    {
                        int row = U16(stream, dataOff);
                        int col = U16(stream, dataOff + 2);
                        int sstIndex = (int)U32(stream, dataOff + 6);
                        string text = sstIndex >= 0 && sstIndex < wb.Sst.Count ? wb.Sst[sstIndex] : "";
                        AddValue(row, col, text);
                    }
                    break;
                case 0x0204:
                    if (len >= 9)
                    {
                        int row = U16(stream, dataOff);
                        int col = U16(stream, dataOff + 2);
                        AddValue(row, col, DecodeUnicodeString(stream, dataOff + 6, len - 6));
                    }
                    break;
                case 0x0203:
                    if (len >= 14)
                    {
                        int row = U16(stream, dataOff);
                        int col = U16(stream, dataOff + 2);
                        int xf = U16(stream, dataOff + 4);
                        double value = ReadDouble(stream, dataOff + 6);
                        AddValue(row, col, NumberOrDate(value, wb, xf));
                    }
                    break;
                case 0x027E:
                    if (len >= 10)
                    {
                        int row = U16(stream, dataOff);
                        int col = U16(stream, dataOff + 2);
                        int xf = U16(stream, dataOff + 4);
                        double value = DecodeRk(U32(stream, dataOff + 6));
                        AddValue(row, col, NumberOrDate(value, wb, xf));
                    }
                    break;
                case 0x00BD:
                    if (len >= 12)
                    {
                        int row = U16(stream, dataOff);
                        int firstCol = U16(stream, dataOff + 2);
                        int count = (len - 6) / 6;
                        for (int i = 0; i < count; i++)
                        {
                            int pair = dataOff + 4 + i * 6;
                            if (pair + 6 > dataOff + len) break;
                            int xf = U16(stream, pair);
                            double value = DecodeRk(U32(stream, pair + 2));
                            AddValue(row, firstCol + i, NumberOrDate(value, wb, xf));
                        }
                    }
                    break;
                case 0x0006:
                    if (len >= 14)
                    {
                        int row = U16(stream, dataOff);
                        int col = U16(stream, dataOff + 2);
                        int xf = U16(stream, dataOff + 4);
                        if (stream[dataOff + 12] == 0xFF && stream[dataOff + 13] == 0xFF)
                        {
                            byte resultType = stream[dataOff + 6];
                            if (resultType == 0)
                            {
                                pendingRow = row;
                                pendingCol = col;
                                pendingString = true;
                            }
                            else if (resultType == 1)
                            {
                                AddValue(row, col, stream[dataOff + 8] != 0 ? "true" : "false");
                            }
                            else
                            {
                                AddValue(row, col, "");
                            }
                        }
                        else
                        {
                            double value = ReadDouble(stream, dataOff + 6);
                            AddValue(row, col, NumberOrDate(value, wb, xf));
                        }
                    }
                    break;
                case 0x0207:
                    if (pendingString && pendingRow >= 0 && pendingCol >= 0 && len >= 3)
                    {
                        string text = DecodeUnicodeString(stream, dataOff, len);
                        AddValue(pendingRow, pendingCol, text);
                        pendingString = false;
                    }
                    break;
                case 0x0205:
                    if (len >= 8)
                    {
                        int row = U16(stream, dataOff);
                        int col = U16(stream, dataOff + 2);
                        byte value = stream[dataOff + 6];
                        byte isError = stream[dataOff + 7];
                        AddValue(row, col, isError != 0 ? "" : (value != 0 ? "true" : "false"));
                    }
                    break;
                case 0x00D6:
                    if (len >= 9)
                    {
                        int row = U16(stream, dataOff);
                        int col = U16(stream, dataOff + 2);
                        AddValue(row, col, DecodeUnicodeString(stream, dataOff + 6, len - 6));
                    }
                    break;
            }
        }
        return grid;
    }

    private static double ReadDouble(byte[] data, int offset)
    {
        ulong bits = (ulong)U32(data, offset) | ((ulong)U32(data, offset + 4) << 32);
        return BitConverter.Int64BitsToDouble((long)bits);
    }

    private static double DecodeRk(uint rk)
    {
        bool divideBy100 = (rk & 1) != 0;
        bool isInteger = (rk & 2) != 0;
        double value;
        if (isInteger)
        {
            value = ((int)rk) >> 2;
        }
        else
        {
            ulong high = (ulong)(rk & 0xFFFFFFFC) << 32;
            value = BitConverter.Int64BitsToDouble((long)high);
        }
        if (divideBy100) value /= 100.0;
        return value;
    }

    private static string NumberOrDate(double value, XlsWorkbook wb, int xf)
    {
        if (wb.IsDateStyle(xf))
        {
            string? dateText = WorkbookSupport.ExcelSerialToText(value, wb.Date1904);
            if (dateText is not null) return dateText;
        }
        if (value == 0) value = 0;
        return value.ToString("G15", CultureInfo.InvariantCulture);
    }
}
