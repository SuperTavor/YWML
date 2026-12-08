using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Compression;
using YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Compression.NoCompression;
using YWML.Src.Utils.Tinifan.ArchiveL5.Tools;

namespace YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Archive.XPCK
{
    public class XPCK : IDisposable
    {
        public const uint MAGIC = 0x4B435058;
        public const int HEADER_SIZE = 20;

        private static readonly Encoding ShiftJisEncoding = Encoding.GetEncoding("Shift-JIS");

        public string Name => "XPCK";

        public Stream? BaseStream { get; private set; }

        public VirtualDirectory Directory { get; set; }

        public XPCKSupport.Header Header { get; private set; }

        public XPCK()
        {
            Directory = new VirtualDirectory("/");
        }

        public XPCK(Stream stream)
        {
            BaseStream = stream;
            Directory = Open();
        }

        public XPCK(byte[] fileByteArray)
        {
            BaseStream = new MemoryStream(fileByteArray);
            Directory = Open();
        }

        public static bool IsXpckMagic(ReadOnlySpan<byte> data)
        {
            return data.Length >= 4 && BinaryPrimitives.ReadUInt32LittleEndian(data) == MAGIC;
        }

        public static bool IsXpck(ReadOnlySpan<byte> data)
        {
            return data.Length >= HEADER_SIZE && IsXpckMagic(data);
        }

        public VirtualDirectory Open()
        {
            if (BaseStream == null)
            {
                throw new InvalidOperationException("No base stream is available.");
            }

            if (BaseStream.Length < HEADER_SIZE)
            {
                throw new InvalidDataException("The stream is too small to contain an XPCK header.");
            }

            var data = new BinaryDataReader(BaseStream);
            data.Seek(0);
            Header = data.ReadStruct<XPCKSupport.Header>();

            if (Header.Magic != MAGIC)
            {
                throw new InvalidDataException("The stream does not contain an XPCK archive.");
            }

            var folder = new VirtualDirectory("/");

            if (Header.FileCount == 0)
            {
                return folder;
            }

            int fileEntrySize = System.Runtime.InteropServices.Marshal.SizeOf<XPCKSupport.FileEntry>();

            if (Header.FileInfoOffset < HEADER_SIZE ||
                Header.FileInfoOffset + Header.FileCount * fileEntrySize > BaseStream.Length ||
                Header.FilenameTableOffset < HEADER_SIZE ||
                Header.FilenameTableOffset > BaseStream.Length ||
                Header.DataOffset - Header.FilenameTableOffset < 4 ||
                Header.DataOffset > BaseStream.Length)
            {
                throw new InvalidDataException("The XPCK header offsets are invalid.");
            }

            data.Seek((uint)Header.FileInfoOffset);
            XPCKSupport.FileEntry[] entries = data.ReadMultipleStruct<XPCKSupport.FileEntry>(Header.FileCount);

            data.Seek((uint)Header.FilenameTableOffset);
            byte[] fileNamesComp = Compressor.Decompress(data.GetSection(Header.DataOffset - Header.FilenameTableOffset));

            using var fileNames = new BinaryDataReader(fileNamesComp);
            foreach (var file in entries)
            {
                if (file.NameOffset >= fileNamesComp.Length ||
                    (long)Header.DataOffset + file.FileOffset + file.FileSize > BaseStream.Length)
                {
                    throw new InvalidDataException("An XPCK file entry points outside the archive.");
                }

                fileNames.Seek(file.NameOffset);
                string fileName = fileNames.ReadString(ShiftJisEncoding);

                folder.AddFile(fileName, new SubMemoryStream(BaseStream, Header.DataOffset + file.FileOffset, file.FileSize));
            }

            folder.SortAlphabetically();

            return folder;
        }

        public void Save(string fileName, IProgress<int>? progress = null)
        {
            using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None, 8192);
            WriteToStream(stream, progress);
        }

        public byte[] Save(IProgress<int>? progress = null)
        {
            using var stream = new MemoryStream();
            WriteToStream(stream, progress);
            return stream.ToArray();
        }

        private void WriteToStream(Stream stream, IProgress<int>? progress)
        {
            var writer = new BinaryDataWriter(stream);
            int nameOffset = 0;
            var tableName = new List<byte[]>();
            var nameOffsets = new Dictionary<string, int>();
            var fileOffset = new Dictionary<string, (int Offset, int Shift)>();

            progress?.Report(0);

            foreach (var file in Directory.Files)
            {
                byte[] fileNameByte = ShiftJisEncoding.GetBytes(file.Key + '\0');
                tableName.Add(fileNameByte);
                nameOffsets.Add(file.Key, nameOffset);
                nameOffset += fileNameByte.Length;
            }

            using var dataStream = new MemoryStream();
            var dataWriter = new BinaryDataWriter(dataStream);
            long totalBytes = Directory.Files.Sum(file => file.Value.Size);
            long bytesWritten = 0;

            foreach (var file in Directory.Files)
            {
                long offset = dataStream.Position;
                file.Value.CopyTo(dataStream);

                long newOffset = dataStream.Position;
                int shift = 0;

                if (newOffset % 16 != 0)
                {
                    shift = (int)(16 - newOffset % 16);
                    dataWriter.WriteAlignment(16);
                }

                fileOffset.Add(file.Key, ((int)offset, shift));
                bytesWritten += newOffset - offset;

                if (totalBytes > 0)
                {
                    progress?.Report((int)((double)bytesWritten / totalBytes * 40));
                }
            }

            progress?.Report(45);

            using var crc32 = new Crc32();
            var fileEntries = Directory.Files
                .Select(file => new { file.Key, Crc32 = CalculateCrc32(crc32, ShiftJisEncoding.GetBytes(file.Key)) })
                .OrderBy(file => file.Crc32)
                .Select(file =>
                {
                    var content = Directory.Files[file.Key];
                    uint size = content.ByteContent == null ? (uint)content.Size : (uint)content.ByteContent.Length;
                    var offsets = fileOffset[file.Key];
                    uint shiftedOffset = (uint)offsets.Offset >> 2;
                    int fileSize = (int)size + offsets.Shift;

                    return new XPCKSupport.FileEntry
                    {
                        Crc32 = file.Crc32,
                        NameOffset = (ushort)nameOffsets[file.Key],
                        tmp = (ushort)(shiftedOffset & 0xFFFF),
                        tmp2 = (ushort)(fileSize & 0xFFFF),
                        tmpZ = (byte)(shiftedOffset >> 16),
                        tmp2Z = (byte)(fileSize >> 16)
                    };
                })
                .ToList();

            progress?.Report(50);

            const long fileInfoOffset = 0x14;
            writer.Seek((uint)fileInfoOffset);
            byte[] fileInfo = SerializeData(fileEntries.ToArray());
            writer.Write(fileInfo);
            writer.WriteAlignment(4);

            progress?.Report(60);

            long fileNameTableOffset = stream.Position;
            byte[] tableNameRaw = ConcatenateByteArrays(tableName);
            byte[] tableNameData = new NoCompression().Compress(tableNameRaw);
            int paddingSize = 4 - tableNameData.Length % 4;

            if (paddingSize != 4)
            {
                byte[] paddedData = new byte[tableNameData.Length + paddingSize];
                Array.Copy(tableNameData, paddedData, tableNameData.Length);
                tableNameData = paddedData;
            }

            int fileNameTableSize = tableNameData.Length;
            writer.Write(tableNameData);
            writer.WriteAlignment(16);

            progress?.Report(70);

            long dataOffset = stream.Position;
            int dataSize = (int)dataStream.Length;
            dataStream.Seek(0, SeekOrigin.Begin);
            dataStream.CopyTo(stream);

            progress?.Report(90);

            var header = Header;
            (int highByte, int lowByte) = XPCKSupport.FileCountToHex(Directory.Files.Count);
            header.Magic = MAGIC;
            header.fc1 = (byte)lowByte;
            header.fc2 = (byte)highByte;
            header.tmp1 = (ushort)(fileInfoOffset >> 2);
            header.tmp2 = (ushort)(fileNameTableOffset >> 2);
            header.tmp3 = (ushort)(dataOffset >> 2);
            header.tmp4 = (ushort)(fileInfo.Length >> 2);
            header.tmp5 = (ushort)(fileNameTableSize >> 2);
            header.tmp6 = (uint)(dataSize >> 2);
            writer.Seek(0);
            writer.WriteStruct(header);

            progress?.Report(100);
        }

        private static byte[] SerializeData<T>(T[] data)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryDataWriter(stream))
            {
                writer.WriteMultipleStruct(data);
            }

            return stream.ToArray();
        }

        private static uint CalculateCrc32(Crc32 crc32, byte[] data)
        {
            var hash = crc32.ComputeHash(data);
            return BitConverter.ToUInt32(hash.Reverse().ToArray(), 0);
        }

        private static byte[] ConcatenateByteArrays(List<byte[]> arrays)
        {
            int totalLength = arrays.Sum(array => array.Length);
            var result = new byte[totalLength];
            int offset = 0;

            foreach (var array in arrays)
            {
                Buffer.BlockCopy(array, 0, result, offset, array.Length);
                offset += array.Length;
            }

            return result;
        }

        public void Close()
        {
            BaseStream?.Dispose();
            BaseStream = null;
            Directory = null!;
        }

        public void Dispose()
        {
            Close();
        }
    }
}
