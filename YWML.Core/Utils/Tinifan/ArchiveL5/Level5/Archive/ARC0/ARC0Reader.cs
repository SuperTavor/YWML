using System;
using System.IO;
using System.Text;
using YWML.Src.Utils.Tinifan.ArchiveL5.Tools;
using YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Compression;

namespace YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Archive.ARC0
{
    public class ARC0Reader
    {
        private static readonly Encoding ShiftJisEncoding = Encoding.GetEncoding("Shift-JIS");
        private readonly Stream _baseStream;

        public ARC0Reader(Stream stream)
        {
            _baseStream = stream;
        }

        public (VirtualDirectory directory, ARC0Support.Header header) Read()
        {
            VirtualDirectory root = new VirtualDirectory("");

            BinaryDataReader data = new BinaryDataReader(_baseStream);
            var header = data.ReadStruct<ARC0Support.Header>();

            data.Seek((uint)header.DirectoryEntriesOffset);
            byte[] directoryEntriesComp = data.GetSection(header.DirectoryHashOffset - header.DirectoryEntriesOffset);
            var directoryEntries = DecompressBlockTo<ARC0Support.DirectoryEntry>(directoryEntriesComp, header.DirectoryEntriesCount);

            data.Seek((uint)header.FileEntriesOffset);
            var fileEntriesComp = data.GetSection(header.NameOffset - header.FileEntriesOffset);
            var fileEntries = DecompressBlockTo<ARC0Support.FileEntry>(fileEntriesComp, header.FileEntriesCount);

            data.Seek((uint)header.NameOffset);
            byte[] fileNamesComp = Compressor.Decompress(data.GetSection(header.DataOffset - header.NameOffset));
            ReadOnlySpan<byte> fileNamesSpan = fileNamesComp;

            foreach (var directory in directoryEntries)
            {
                string directoryName = ReadNullTerminatedString(fileNamesSpan, directory.DirectoryNameStartOffset);
                VirtualDirectory targetFolder = root;

                if (directoryName.Length > 0)
                {
                    var parts = directoryName.Split('/', StringSplitOptions.RemoveEmptyEntries);
                    for (int p = 0; p < parts.Length; p++)
                    {
                        var segment = parts[p];
                        var next = targetFolder.GetFolder(segment);
                        if (next == null)
                        {
                            next = new VirtualDirectory(segment);
                            targetFolder.AddFolder(next);
                        }

                        targetFolder = next;
                    }
                }

                if (directory.FileCount > 0)
                {
                    targetFolder.Files.EnsureCapacity(targetFolder.Files.Count + directory.FileCount);
                    int firstIndex = directory.FirstFileIndex;
                    for (int i = 0; i < directory.FileCount; i++)
                    {
                        var file = fileEntries[firstIndex + i];
                        string fileName = ReadNullTerminatedString(fileNamesSpan, directory.FileNameStartOffset + (int)file.NameOffsetInFolder);
                        targetFolder.Files[fileName] = new SubMemoryStream(_baseStream, (long)header.DataOffset + file.FileOffset, file.FileSize);
                    }
                }
            }

            return (root, header);
        }

        private static string ReadNullTerminatedString(ReadOnlySpan<byte> table, int offset)
        {
            ReadOnlySpan<byte> slice = table.Slice(offset);
            int zeroIndex = slice.IndexOf((byte)0);
            if (zeroIndex >= 0)
            {
                slice = slice.Slice(0, zeroIndex);
            }

            return slice.Length == 0 ? string.Empty : ShiftJisEncoding.GetString(slice);
        }

        private static T[] DecompressBlockTo<T>(byte[] data, int count) where T : unmanaged
        {
            byte[] decompressed = Compressor.Decompress(data);
            using var tableDecomp = new BinaryDataReader(decompressed);
            return tableDecomp.ReadMultipleStruct<T>(count);
        }
    }
}
