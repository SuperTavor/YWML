using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using YWML.Src.Utils.Tinifan.ArchiveL5.Tools;

namespace YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Archive.ARC0
{
    public class ARC0Writer
    {
        private const int COPY_BUFFER_SIZE = 256 * 1024;
        private static readonly Encoding ShiftJISEncoding = Encoding.GetEncoding("Shift-JIS");
        private static readonly Encoding UTF8Encoding = Encoding.UTF8;
        private static readonly byte[] ZeroPad = new byte[4];

        private readonly VirtualDirectory _directory;
        private readonly ARC0Support.Header _header;

        public ARC0Writer(VirtualDirectory directory, ARC0Support.Header header)
        {
            _directory = directory ?? throw new ArgumentNullException(nameof(directory));
            _header = header;
        }

        public void Save(string fileName, IProgress<int>? progress = null)
        {
            if (string.IsNullOrEmpty(fileName))
                throw new ArgumentException("File name cannot be empty", nameof(fileName));

            using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None, 128 * 1024);
            WriteToStream(stream, progress);
        }

        public void Save(Stream stream, IProgress<int>? progress = null)
        {
            if (stream == null)
                throw new ArgumentNullException(nameof(stream));

            WriteToStream(stream, progress);
        }

        public byte[] Save(IProgress<int>? progress = null)
        {
            using var memoryStream = new MemoryStream();
            WriteToStream(memoryStream, progress);
            return memoryStream.ToArray();
        }

        private void WriteToStream(Stream stream, IProgress<int>? progress = null)
        {
            progress?.Report(0);

            var folders = _directory.GetAllFoldersAsDictionnary();
            int totalFiles = 0;
            foreach (var folder in folders.Values)
                totalFiles += folder.Files.Count;

            var directoryEntries = new ARC0Support.DirectoryEntry[folders.Count];
            var fileEntries = new ARC0Support.FileEntry[totalFiles];
            var writeItems = new (int EntryIndex, SubMemoryStream Stream, uint FileSize, uint DestOffset)[totalFiles];

            using var nameTableStream = new MemoryStream(Math.Max(256, (folders.Count + totalFiles) * 20));
            int dirIdx = 0;
            int firstFileIndex = 0;

            foreach (var folder in folders)
            {
                string directoryName = folder.Key.Length > 1 ? folder.Key.Substring(1) : string.Empty;
                int dirNameOffset = (int)nameTableStream.Length;
                byte[] dirNameBytes = ShiftJISEncoding.GetBytes(directoryName);
                nameTableStream.Write(dirNameBytes);
                nameTableStream.WriteByte(0);

                uint dirCrc = Crc32.Compute(UTF8Encoding.GetBytes(directoryName));
                if (dirCrc == 0)
                    dirCrc = 0xFFFFFFFF;

                int fileCount = folder.Value.Files.Count;
                directoryEntries[dirIdx++] = new ARC0Support.DirectoryEntry
                {
                    Crc32 = dirCrc,
                    DirectoryCount = (short)folder.Value.Folders.Count,
                    FirstFileIndex = (ushort)firstFileIndex,
                    FileCount = (short)fileCount,
                    DirectoryNameStartOffset = dirNameOffset,
                    FileNameStartOffset = dirNameOffset + dirNameBytes.Length + 1
                };

                if (fileCount == 0)
                    continue;

                var folderFiles = new List<(string Name, SubMemoryStream Stream)>(fileCount);
                foreach (var kvp in folder.Value.Files)
                    folderFiles.Add((kvp.Key, kvp.Value));
                folderFiles.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));

                var folderEntries = new List<(ARC0Support.FileEntry Entry, SubMemoryStream Stream)>(fileCount);
                int nameOffsetInFolder = 0;
                foreach (var file in folderFiles)
                {
                    byte[] nameBytes = ShiftJISEncoding.GetBytes(file.Name);
                    nameTableStream.Write(nameBytes);
                    nameTableStream.WriteByte(0);

                    uint fileSize = (uint)(file.Stream.ByteContent?.Length ?? file.Stream.Size);
                    folderEntries.Add((new ARC0Support.FileEntry
                    {
                        Crc32 = Crc32.Compute(nameBytes),
                        NameOffsetInFolder = (uint)nameOffsetInFolder,
                        FileSize = fileSize
                    }, file.Stream));

                    nameOffsetInFolder += nameBytes.Length + 1;
                }

                folderEntries.Sort(static (a, b) => a.Entry.Crc32.CompareTo(b.Entry.Crc32));

                for (int i = 0; i < folderEntries.Count; i++)
                {
                    int entryIndex = firstFileIndex + i;
                    fileEntries[entryIndex] = folderEntries[i].Entry;
                    writeItems[entryIndex] = (entryIndex, folderEntries[i].Stream, folderEntries[i].Entry.FileSize, 0);
                }

                firstFileIndex += fileCount;
            }

            progress?.Report(15);

            Array.Sort(directoryEntries, static (x, y) => x.Crc32.CompareTo(y.Crc32));
            var directoryHashes = new uint[directoryEntries.Length];
            int directoryIndex = 0;
            for (int i = 0; i < directoryEntries.Length; i++)
            {
                directoryEntries[i].FirstDirectoryIndex = (ushort)directoryIndex;
                directoryIndex += directoryEntries[i].DirectoryCount;
                directoryHashes[i] = directoryEntries[i].Crc32;
            }

            Array.Sort(writeItems, static (a, b) =>
            {
                bool aBase = a.Stream.BaseStream != null && a.Stream.FilePath == null;
                bool bBase = b.Stream.BaseStream != null && b.Stream.FilePath == null;
                if (aBase != bBase)
                    return aBase ? -1 : 1;
                if (aBase)
                {
                    int offsetCmp = a.Stream.Offset.CompareTo(b.Stream.Offset);
                    if (offsetCmp != 0)
                        return offsetCmp;
                }

                return a.EntryIndex.CompareTo(b.EntryIndex);
            });

            uint currentDataOffset = 0;
            long totalPayloadBytes = 0;
            for (int i = 0; i < writeItems.Length; i++)
            {
                writeItems[i].DestOffset = currentDataOffset;
                fileEntries[writeItems[i].EntryIndex].FileOffset = currentDataOffset;
                totalPayloadBytes += writeItems[i].FileSize;
                currentDataOffset = (uint)((currentDataOffset + writeItems[i].FileSize + 3) & ~3);
            }

            int nameTableLength = (int)nameTableStream.Length;
            ReadOnlySpan<byte> nameTableSpan = nameTableStream.TryGetBuffer(out ArraySegment<byte> nameSeg)
                ? nameSeg.AsSpan(0, nameTableLength)
                : nameTableStream.ToArray();

            const int directoryEntriesOffset = 0x48;
            int directoryHashOffset = directoryEntriesOffset + Align4(4 + directoryEntries.Length * Unsafe.SizeOf<ARC0Support.DirectoryEntry>());
            int fileEntriesOffset = directoryHashOffset + Align4(4 + directoryHashes.Length * sizeof(uint));
            int fileNameTableOffset = fileEntriesOffset + Align4(4 + fileEntries.Length * Unsafe.SizeOf<ARC0Support.FileEntry>());
            int dataOffset = fileNameTableOffset + Align4(4 + nameTableLength);

            var header = _header;
            header.Magic = 0x30435241;
            header.DirectoryEntriesOffset = directoryEntriesOffset;
            header.DirectoryHashOffset = directoryHashOffset;
            header.FileEntriesOffset = fileEntriesOffset;
            header.NameOffset = fileNameTableOffset;
            header.DataOffset = dataOffset;
            header.DirectoryEntriesCount = (short)directoryEntries.Length;
            header.DirectoryHashCount = (short)directoryHashes.Length;
            header.FileEntriesCount = fileEntries.Length;
            header.DirectoryCount = directoryEntries.Length;
            header.FileCount = fileEntries.Length;
            header.TableChunkSize = ((directoryEntries.Length * 20 +
                                      directoryHashes.Length * 4 +
                                      fileEntries.Length * 16 +
                                      nameTableLength + 0x20 + 3) & ~3);

            progress?.Report(30);
            stream.Write(MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref header, 1)));
            WriteUncompressedTable(stream, MemoryMarshal.AsBytes(directoryEntries.AsSpan()));
            WriteUncompressedTable(stream, MemoryMarshal.AsBytes(directoryHashes.AsSpan()));
            WriteUncompressedTable(stream, MemoryMarshal.AsBytes(fileEntries.AsSpan()));
            WriteUncompressedTable(stream, nameTableSpan);
            progress?.Report(50);

            byte[] copyBuffer = ArrayPool<byte>.Shared.Rent(COPY_BUFFER_SIZE);
            try
            {
                long currentDataPos = 0;
                long bytesWritten = 0;

                foreach (var item in writeItems)
                {
                    if (item.FileSize == 0)
                        continue;

                    int pad = (int)(item.DestOffset - currentDataPos);
                    if (pad > 0)
                    {
                        stream.Write(ZeroPad, 0, pad);
                        currentDataPos = item.DestOffset;
                    }

                    item.Stream.CopyTo(stream, copyBuffer);
                    currentDataPos += item.FileSize;
                    bytesWritten += item.FileSize;

                    if (progress != null && totalPayloadBytes > 0)
                        progress.Report(Math.Min(100, 50 + (int)(bytesWritten * 50 / totalPayloadBytes)));
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(copyBuffer);
            }

            progress?.Report(100);
        }

        private static void WriteUncompressedTable(Stream stream, ReadOnlySpan<byte> payload)
        {
            Span<byte> header = stackalloc byte[4];
            int length = payload.Length;
            header[0] = (byte)((length << 3) | 0);
            header[1] = (byte)(length >> 5);
            header[2] = (byte)(length >> 13);
            header[3] = (byte)(length >> 21);
            stream.Write(header);
            if (length > 0)
                stream.Write(payload);

            int pad = (4 - ((4 + length) & 3)) & 3;
            if (pad > 0)
                stream.Write(ZeroPad, 0, pad);
        }

        private static int Align4(int value) => (value + 3) & ~3;
    }
}
