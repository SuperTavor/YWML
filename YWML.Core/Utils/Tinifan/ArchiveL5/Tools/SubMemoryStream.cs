using System;
using System.Buffers;
using System.Drawing;
using System.IO;

namespace YWML.Src.Utils.Tinifan.ArchiveL5.Tools
{
    public class SubMemoryStream
    {
        public long Offset;

        public long Size;

        public byte[] ByteContent;

        public Stream BaseStream;

        public string? FilePath;

        public Color Color = Color.Black;

        public SubMemoryStream(byte[] data)
        {
            Offset = 0;
            Size = data.Length;
            ByteContent = data;
        }

        public SubMemoryStream(Stream baseStream, long offset, long size)
        {
            Offset = offset;
            Size = size;
            BaseStream = baseStream;
        }

        public SubMemoryStream(string filePath, long size)
        {
            Offset = 0;
            Size = size;
            FilePath = filePath;
        }

        public void Read()
        {
            if (FilePath != null)
            {
                ByteContent = File.ReadAllBytes(FilePath);
                Size = ByteContent.Length;
                return;
            }

            ByteContent = new byte[Size];
            BaseStream.Seek(Offset, SeekOrigin.Begin);
            BaseStream.ReadExactly(ByteContent, 0, ByteContent.Length);
        }

        public void Seek()
        {
            BaseStream.Seek(Offset, SeekOrigin.Begin);
        }

        public int Read(byte[] buffer, int offset, int count)
        {
            long remainingBytes = Offset + Size - BaseStream.Position;
            if (remainingBytes <= 0)
                return 0;

            int bytesToRead = (int)Math.Min(count, remainingBytes);
            return BaseStream.Read(buffer, offset, bytesToRead);
        }

        public void CopyTo(Stream destination)
        {
            CopyTo(destination, null);
        }

        public void CopyTo(Stream destination, byte[]? sharedBuffer)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (ByteContent != null && (ByteContent.Length > 0 || (BaseStream == null && FilePath == null)))
            {
                destination.Write(ByteContent, 0, ByteContent.Length);
                return;
            }

            if (FilePath != null)
            {
                if (Size == 0)
                {
                    return;
                }

                using var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan);
                CopyRange(fs, destination, Size, sharedBuffer);
                return;
            }

            if (BaseStream == null || !BaseStream.CanRead)
            {
                if (ByteContent != null)
                {
                    destination.Write(ByteContent, 0, ByteContent.Length);
                    return;
                }

                throw new InvalidOperationException("SubMemoryStream is not readable.");
            }

            if (Size <= 0)
            {
                return;
            }

            BaseStream.Seek(Offset, SeekOrigin.Begin);
            CopyRange(BaseStream, destination, Size, sharedBuffer);
        }

        internal static void CopyRange(Stream source, Stream destination, long length, byte[]? sharedBuffer)
        {
            if (length <= 0)
            {
                return;
            }

            byte[]? rented = null;
            byte[] buffer;
            if (sharedBuffer != null)
            {
                buffer = sharedBuffer;
            }
            else
            {
                int bufferSize = (int)Math.Min(length, 65536);
                rented = ArrayPool<byte>.Shared.Rent(bufferSize);
                buffer = rented;
            }

            try
            {
                long remaining = length;
                int bytesRead;
                while (remaining > 0 && (bytesRead = source.Read(buffer, 0, (int)Math.Min(remaining, buffer.Length))) > 0)
                {
                    destination.Write(buffer, 0, bytesRead);
                    remaining -= bytesRead;
                }
            }
            finally
            {
                if (rented != null)
                {
                    ArrayPool<byte>.Shared.Return(rented);
                }
            }
        }
    }
}

