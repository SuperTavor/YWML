using System;
using System.Runtime.InteropServices;

namespace YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Archive.XPCK
{
    public static class XPCKSupport
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct Header
        {
            public uint Magic;
            public byte fc1;
            public byte fc2;
            public ushort tmp1;
            public ushort tmp2;
            public ushort tmp3;
            public ushort tmp4;
            public ushort tmp5;
            public uint tmp6;

            public ushort FileCount => (ushort)((fc2 & 0xf) << 8 | fc1);
            public int FileInfoOffset => tmp1 << 2;
            public int FilenameTableOffset => tmp2 << 2;
            public int DataOffset => tmp3 << 2;
            public int FileInfoSize => tmp4 << 2;
            public int FilenameTableSize => tmp5 << 2;
            public uint DataSize => tmp6 << 2;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct FileEntry
        {
            public uint Crc32;
            public ushort NameOffset;
            public ushort tmp;
            public ushort tmp2;
            public byte tmpZ;
            public byte tmp2Z;

            public uint FileOffset => (((uint)tmpZ << 16) | tmp) << 2;
            public uint FileSize => ((uint)tmp2Z << 16) | tmp2;
        }

        public static (int highByte, int lowByte) FileCountToHex(int fileCount)
        {
            int var2 = 0;

            for (int i = 0; i <= 12; i++)
            {
                if ((1 << i) > fileCount)
                {
                    var2 = i;
                    break;
                }
            }

            int result = ((var2 << 12) | fileCount) & 0xFFFF;

            return ((result >> 8) & 0xFF, result & 0xFF);
        }
    }
}
