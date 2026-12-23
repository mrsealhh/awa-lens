using System;
using System.Collections.Generic;
using System.Text;

namespace AwaLens.Core;

/// <summary>OLE2 复合文档（CFB）最小读取器：仅用于提取 XLS 的 Workbook / Book 流，带循环与越界保护。</summary>
internal sealed class WorkbookCfb
{
    private const int FreeSect = -1;
    private const int EndOfChain = -2;
    private const string BadFile = "该 XLS 文件已损坏或不是有效的 Excel 工作簿，请另存为 XLSX 后导入。";

    private sealed class DirEntry
    {
        public string Name = "";
        public int Type;
        public int StartSector;
        public long Size;
    }

    private readonly byte[] _file;
    private readonly int _sectorSize;
    private readonly int _miniSectorSize;
    private readonly int _majorVersion;
    private readonly int _miniCutoff;
    private readonly int _firstMiniFat;
    private readonly int _firstDirSector;
    private readonly List<int> _fat = new();
    private readonly List<int> _difat = new();

    private WorkbookCfb(byte[] file)
    {
        _file = file;
        if (file.Length < 512) throw new WorkbookImportException(BadFile);
        int sectorShift = ReadU16(file, 30);
        int miniShift = ReadU16(file, 32);
        if (sectorShift < 7 || sectorShift > 16) throw new WorkbookImportException(BadFile);
        _sectorSize = 1 << sectorShift;
        if (miniShift < 3 || miniShift > sectorShift) throw new WorkbookImportException(BadFile);
        _miniSectorSize = 1 << miniShift;
        _majorVersion = ReadU16(file, 26);
        long cutoff = ReadU32(file, 56);
        _miniCutoff = cutoff > 0 && cutoff <= (1 << 20) ? (int)cutoff : 4096;
        _firstDirSector = (int)ReadU32(file, 48);
        _firstMiniFat = (int)ReadU32(file, 60);
        BuildDifat();
        BuildFat();
    }

    public static byte[] ReadWorkbookStream(byte[] file)
    {
        var cfb = new WorkbookCfb(file);
        return cfb.ExtractWorkbook();
    }

    private byte[] ReadSector(int sectorId)
    {
        if (sectorId < 0) throw new WorkbookImportException(BadFile);
        long offset = ((long)sectorId + 1) * _sectorSize;
        if (offset < 512 || offset + _sectorSize > _file.Length) throw new WorkbookImportException(BadFile);
        var buf = new byte[_sectorSize];
        Buffer.BlockCopy(_file, (int)offset, buf, 0, _sectorSize);
        return buf;
    }

    private void BuildDifat()
    {
        for (int i = 0; i < 109; i++)
        {
            int v = (int)ReadU32(_file, 76 + i * 4);
            if (v != FreeSect) _difat.Add(v);
        }
        int numDifat = (int)ReadU32(_file, 72);
        int difatSector = (int)ReadU32(_file, 68);
        var visited = new HashSet<int>();
        int guard = 0;
        while (difatSector >= 0 && difatSector != EndOfChain && difatSector != FreeSect)
        {
            if (!visited.Add(difatSector)) throw new WorkbookImportException(BadFile);
            if (++guard > 65536) throw new WorkbookImportException(BadFile);
            byte[] sec = ReadSector(difatSector);
            int entries = _sectorSize / 4 - 1;
            for (int i = 0; i < entries; i++)
            {
                int v = (int)ReadU32(sec, i * 4);
                if (v != FreeSect) _difat.Add(v);
            }
            difatSector = (int)ReadU32(sec, entries * 4);
            if (guard > numDifat + 1 && difatSector >= 0) throw new WorkbookImportException(BadFile);
        }
    }

    private void BuildFat()
    {
        int numFatSectors = (int)ReadU32(_file, 44);
        int take = numFatSectors > 0 ? Math.Min(numFatSectors, _difat.Count) : _difat.Count;
        if (take <= 0) throw new WorkbookImportException(BadFile);
        var fatSectorIds = new HashSet<int>();
        for (int i = 0; i < take; i++)
        {
            int fatSector = _difat[i];
            if (!fatSectorIds.Add(fatSector)) throw new WorkbookImportException(BadFile);
            byte[] sec = ReadSector(fatSector);
            int count = _sectorSize / 4;
            if ((long)_fat.Count + count > 4_000_000) throw new WorkbookImportException(BadFile);
            for (int k = 0; k < count; k++)
            {
                _fat.Add((int)ReadU32(sec, k * 4));
            }
        }
    }

    private byte[] ReadFatChainAll(int start)
    {
        if (start == EndOfChain || start == FreeSect) return Array.Empty<byte>();
        var result = new List<byte>();
        var visited = new HashSet<int>();
        int sector = start;
        while (sector != EndOfChain && sector != FreeSect)
        {
            if (sector < 0 || sector >= _fat.Count) throw new WorkbookImportException(BadFile);
            if (!visited.Add(sector)) throw new WorkbookImportException(BadFile);
            if ((long)result.Count + _sectorSize > WorkbookSupport.MaxEntryBytes) throw new WorkbookImportException(BadFile);
            byte[] sec = ReadSector(sector);
            result.AddRange(sec);
            sector = _fat[sector];
        }
        return result.ToArray();
    }

    private byte[] ReadFatChainBytes(int start, long size)
    {
        if (size <= 0) return Array.Empty<byte>();
        if (size > WorkbookSupport.MaxEntryBytes) throw new WorkbookImportException(BadFile);
        var result = new byte[size];
        int offset = 0;
        int sector = start;
        var visited = new HashSet<int>();
        while (offset < size)
        {
            if (sector == EndOfChain || sector == FreeSect || sector < 0 || sector >= _fat.Count) throw new WorkbookImportException(BadFile);
            if (!visited.Add(sector)) throw new WorkbookImportException(BadFile);
            byte[] sec = ReadSector(sector);
            int copy = Math.Min(_sectorSize, (int)(size - offset));
            Buffer.BlockCopy(sec, 0, result, offset, copy);
            offset += copy;
            sector = _fat[sector];
        }
        return result;
    }

    private byte[] ExtractWorkbook()
    {
        byte[] dirBytes = ReadFatChainAll(_firstDirSector);
        var entries = new List<DirEntry>();
        int entryCount = dirBytes.Length / 128;
        for (int i = 0; i < entryCount; i++)
        {
            int off = i * 128;
            int nameLen = ReadU16(dirBytes, off + 64);
            string name = "";
            if (nameLen > 0 && nameLen <= 64)
            {
                int chars = nameLen / 2;
                if (chars > 0 && dirBytes[off + (chars - 1) * 2] == 0 && dirBytes[off + (chars - 1) * 2 + 1] == 0) chars--;
                if (chars > 0) name = Encoding.Unicode.GetString(dirBytes, off, chars * 2);
            }
            int type = dirBytes[off + 66];
            int startSector = (int)ReadU32(dirBytes, off + 116);
            long size;
            if (_majorVersion == 3)
            {
                size = ReadU32(dirBytes, off + 120);
            }
            else
            {
                ulong full = ReadU64(dirBytes, off + 120);
                if (full > int.MaxValue) throw new WorkbookImportException(BadFile);
                size = (long)full;
            }
            entries.Add(new DirEntry { Name = name, Type = type, StartSector = startSector, Size = size });
        }

        DirEntry? root = null;
        DirEntry? workbook = null;
        DirEntry? book = null;
        for (int i = 0; i < entries.Count; i++)
        {
            DirEntry e = entries[i];
            if (e.Type == 5 && root is null) root = e;
            else if (e.Type == 2)
            {
                if (workbook is null && e.Name.Equals("Workbook", StringComparison.OrdinalIgnoreCase)) workbook = e;
                else if (book is null && e.Name.Equals("Book", StringComparison.OrdinalIgnoreCase)) book = e;
            }
        }
        DirEntry? chosen = workbook ?? book;
        if (chosen is null || chosen.Size <= 0 || chosen.Size > int.MaxValue)
        {
            throw new WorkbookImportException(BadFile);
        }

        if (chosen.Size < _miniCutoff)
        {
            if (root is null) throw new WorkbookImportException(BadFile);
            byte[] miniStream = root.Size > 0 ? ReadFatChainBytes(root.StartSector, root.Size) : Array.Empty<byte>();
            byte[] miniFatBytes = ReadFatChainAll(_firstMiniFat);
            int miniCount = miniFatBytes.Length / 4;
            var miniFat = new int[miniCount];
            for (int i = 0; i < miniCount; i++) miniFat[i] = (int)ReadU32(miniFatBytes, i * 4);
            return ReadMiniChain(chosen.StartSector, chosen.Size, miniStream, miniFat);
        }
        return ReadFatChainBytes(chosen.StartSector, chosen.Size);
    }

    private byte[] ReadMiniChain(int start, long size, byte[] miniStream, int[] miniFat)
    {
        if (size <= 0) return Array.Empty<byte>();
        if (size > WorkbookSupport.MaxEntryBytes) throw new WorkbookImportException(BadFile);
        var result = new byte[size];
        int offset = 0;
        int sector = start;
        var visited = new HashSet<int>();
        while (offset < size)
        {
            if (sector < 0 || sector == EndOfChain || sector == FreeSect || sector >= miniFat.Length) throw new WorkbookImportException(BadFile);
            if (!visited.Add(sector)) throw new WorkbookImportException(BadFile);
            long miniOffset = (long)sector * _miniSectorSize;
            if (miniOffset < 0 || miniOffset >= miniStream.Length) throw new WorkbookImportException(BadFile);
            int copy = Math.Min(_miniSectorSize, (int)(size - offset));
            long available = miniStream.Length - miniOffset;
            if (available < copy) copy = (int)available;
            if (copy <= 0) throw new WorkbookImportException(BadFile);
            Buffer.BlockCopy(miniStream, (int)miniOffset, result, offset, copy);
            offset += copy;
            sector = miniFat[sector];
        }
        return result;
    }

    private static int ReadU16(byte[] b, int o)
    {
        if (o < 0 || o + 2 > b.Length) throw new WorkbookImportException(BadFile);
        return b[o] | (b[o + 1] << 8);
    }

    private static uint ReadU32(byte[] b, int o)
    {
        if (o < 0 || o + 4 > b.Length) throw new WorkbookImportException(BadFile);
        return (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
    }

    private static ulong ReadU64(byte[] b, int o)
    {
        return ReadU32(b, o) | ((ulong)ReadU32(b, o + 4) << 32);
    }
}
