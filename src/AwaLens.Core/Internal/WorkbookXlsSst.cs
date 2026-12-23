using System;
using System.Collections.Generic;
using System.Text;

namespace AwaLens.Core;

internal static partial class WorkbookXls
{
    /// <summary>SST 跨 SST + CONTINUE 记录的字节读取器；字符数据跨界时读取新的选项字节。</summary>
    private sealed class SstBlockReader
    {
        private readonly List<byte[]> _blocks;
        private int _block;
        private int _pos;

        public SstBlockReader(List<byte[]> blocks, int startPos)
        {
            _blocks = blocks;
            _block = 0;
            _pos = startPos;
        }

        public void SkipEmptyBlocks()
        {
            while (_block < _blocks.Count && _pos >= _blocks[_block].Length)
            {
                _block++;
                _pos = 0;
            }
        }

        public bool IsEnd
        {
            get
            {
                SkipEmptyBlocks();
                return _block >= _blocks.Count;
            }
        }

        private byte NextByte()
        {
            SkipEmptyBlocks();
            if (_block >= _blocks.Count) throw new WorkbookImportException(BadXls);
            return _blocks[_block][_pos++];
        }

        public byte ReadByte() => NextByte();

        public ushort ReadU16()
        {
            int lo = NextByte();
            int hi = NextByte();
            return (ushort)(lo | (hi << 8));
        }

        public uint ReadU32()
        {
            uint b0 = NextByte();
            uint b1 = NextByte();
            uint b2 = NextByte();
            uint b3 = NextByte();
            return b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
        }

        public void SkipBytes(int count)
        {
            int remaining = count;
            while (remaining > 0)
            {
                SkipEmptyBlocks();
                if (_block >= _blocks.Count) throw new WorkbookImportException(BadXls);
                int avail = _blocks[_block].Length - _pos;
                int take = Math.Min(remaining, avail);
                _pos += take;
                remaining -= take;
            }
        }

        public string ReadChars(int cch, bool highByte)
        {
            if (cch <= 0) return "";
            var sb = new StringBuilder(cch);
            int remaining = cch;
            bool high = highByte;
            while (remaining > 0)
            {
                if (_block >= _blocks.Count) throw new WorkbookImportException(BadXls);
                byte[] cur = _blocks[_block];
                if (_pos >= cur.Length)
                {
                    _block++;
                    _pos = 0;
                    while (_block < _blocks.Count && _blocks[_block].Length == 0) _block++;
                    if (_block >= _blocks.Count) throw new WorkbookImportException(BadXls);
                    // 字符数据跨 CONTINUE：首字节为新的 grbit（bit0 = fHighByte）。
                    byte opt = _blocks[_block][_pos++];
                    high = (opt & 1) != 0;
                    cur = _blocks[_block];
                }
                int avail = cur.Length - _pos;
                if (high)
                {
                    int maxChars = avail / 2;
                    if (maxChars == 0)
                    {
                        _pos = cur.Length;
                        continue;
                    }
                    int take = Math.Min(remaining, maxChars);
                    for (int i = 0; i < take; i++)
                    {
                        sb.Append((char)(cur[_pos] | (cur[_pos + 1] << 8)));
                        _pos += 2;
                    }
                    remaining -= take;
                }
                else
                {
                    int take = Math.Min(remaining, avail);
                    for (int i = 0; i < take; i++) sb.Append((char)cur[_pos++]);
                    remaining -= take;
                }
            }
            return sb.ToString();
        }
    }
}
