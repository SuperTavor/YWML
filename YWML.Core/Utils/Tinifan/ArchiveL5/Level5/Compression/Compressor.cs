using System;

namespace YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Compression
{
    public static class Compressor
    {
        public static ICompression GetCompression(uint method)
        {
            switch (method)
            {
                case 0:
                    return new NoCompression.NoCompression();

                case 1:
                    return new LZ10.LZ10();

                case 2:
                    return new Huffman.Huffman(4);

                case 3:
                    return new Huffman.Huffman(8);

                case 4:
                    return new RLE.RLE();

                case 5:
                    return new ZLib.Zlib();

                default:
                    throw new NotSupportedException($"Unknown compression method {method}");
            }
        }

        public static byte[] Decompress(byte[] data)
        {
            int size = data[0] >> 3 | data[1] << 5 | data[2] << 13 | data[3] << 21;
            uint methodId = (uint)(data[0] & 0x7);
            ICompression method = GetCompression(methodId);

            if (method != null)
            {
                byte[] decompressed = method.Decompress(data);
                if (decompressed.Length == size)
                {
                    return decompressed;
                }

                int copyLength = Math.Min(size, decompressed.Length);
                byte[] trimmed = new byte[copyLength];
                Buffer.BlockCopy(decompressed, 0, trimmed, 0, copyLength);
                return trimmed;
            }

            return data;
        }
    }
}
