using System.Security.Cryptography;
using YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Archive.XPCK;
using YWML.Src.Utils.Tinifan.ArchiveL5.Tools;

namespace YWML.Src.Loader
{
    public static class CXpckMerger
    {
        private const int COMPARE_BUFFER_SIZE = 64 * 1024;
        private const int MAGIC_SIZE = 4;

        public static byte[] MergeFiles(IReadOnlyList<string> filePathsLeastToMostImportant)
        {
            if (filePathsLeastToMostImportant == null || filePathsLeastToMostImportant.Count == 0)
            {
                throw new ArgumentException("At least one file path is required.", nameof(filePathsLeastToMostImportant));
            }

            if (filePathsLeastToMostImportant.Count == 1)
            {
                return File.ReadAllBytes(filePathsLeastToMostImportant[0]);
            }

            string highestPath = filePathsLeastToMostImportant[^1];

            if (!TryReadXpckHeader(highestPath, out long highestLength))
            {
                return File.ReadAllBytes(highestPath);
            }

            var tailPaths = new List<string> { highestPath };
            var tailLengths = new List<long> { highestLength };

            for (int i = filePathsLeastToMostImportant.Count - 2; i >= 0; i--)
            {
                string path = filePathsLeastToMostImportant[i];

                if (!TryReadXpckHeader(path, out long length))
                {
                    break;
                }

                tailPaths.Add(path);
                tailLengths.Add(length);
            }

            List<string> uniquePaths = RemoveIdenticalFiles(tailPaths, tailLengths);

            if (uniquePaths.Count == 1)
            {
                return File.ReadAllBytes(uniquePaths[0]);
            }

            return MergeUniqueFiles(uniquePaths);
        }

        public static byte[] Merge(IReadOnlyList<byte[]> payloadsLeastToMostImportant)
        {
            if (payloadsLeastToMostImportant == null || payloadsLeastToMostImportant.Count == 0)
            {
                throw new ArgumentException("At least one payload is required.", nameof(payloadsLeastToMostImportant));
            }

            if (payloadsLeastToMostImportant.Count == 1)
            {
                return payloadsLeastToMostImportant[0];
            }

            byte[] highestPayload = payloadsLeastToMostImportant[^1];

            if (!XPCK.IsXpck(highestPayload))
            {
                return highestPayload;
            }

            var tailPayloads = new List<byte[]> { highestPayload };
            var tailLengths = new List<long> { highestPayload.Length };

            for (int i = payloadsLeastToMostImportant.Count - 2; i >= 0; i--)
            {
                byte[] payload = payloadsLeastToMostImportant[i];

                if (!XPCK.IsXpck(payload))
                {
                    break;
                }

                tailPayloads.Add(payload);
                tailLengths.Add(payload.Length);
            }

            List<byte[]> uniquePayloads = RemoveIdenticalPayloads(tailPayloads, tailLengths);

            if (uniquePayloads.Count == 1)
            {
                return uniquePayloads[0];
            }

            return MergeUniquePayloads(uniquePayloads);
        }

        private static bool TryReadXpckHeader(string path, out long length)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            length = stream.Length;

            if (length < XPCK.HEADER_SIZE)
            {
                return false;
            }

            Span<byte> magic = stackalloc byte[MAGIC_SIZE];
            int read = stream.ReadAtLeast(magic, magic.Length, throwOnEndOfStream: false);
            return read == magic.Length && XPCK.IsXpckMagic(magic);
        }

        private static List<string> RemoveIdenticalFiles(List<string> paths, List<long> lengths)
        {
            Dictionary<long, int> counts = CountLengths(lengths);
            var firstIndexByLength = new Dictionary<long, int>();
            var hashesByLength = new Dictionary<long, HashSet<string>>();
            var uniquePaths = new List<string>();

            for (int i = 0; i < paths.Count; i++)
            {
                long length = lengths[i];
                int count = counts[length];

                if (count == 1)
                {
                    uniquePaths.Add(paths[i]);
                    continue;
                }

                if (count == 2)
                {
                    if (!firstIndexByLength.TryGetValue(length, out int firstIndex))
                    {
                        firstIndexByLength[length] = i;
                        uniquePaths.Add(paths[i]);
                    }
                    else if (!FilesEqual(paths[firstIndex], paths[i]))
                    {
                        uniquePaths.Add(paths[i]);
                    }

                    continue;
                }

                if (!hashesByLength.TryGetValue(length, out HashSet<string>? hashes))
                {
                    hashes = new HashSet<string>(StringComparer.Ordinal);
                    hashesByLength[length] = hashes;
                }

                if (hashes.Add(ComputeFileHash(paths[i])))
                {
                    uniquePaths.Add(paths[i]);
                }
            }

            return uniquePaths;
        }

        private static List<byte[]> RemoveIdenticalPayloads(List<byte[]> payloads, List<long> lengths)
        {
            Dictionary<long, int> counts = CountLengths(lengths);
            var firstIndexByLength = new Dictionary<long, int>();
            var hashesByLength = new Dictionary<long, HashSet<string>>();
            var uniquePayloads = new List<byte[]>();

            for (int i = 0; i < payloads.Count; i++)
            {
                long length = lengths[i];
                int count = counts[length];

                if (count == 1)
                {
                    uniquePayloads.Add(payloads[i]);
                    continue;
                }

                if (count == 2)
                {
                    if (!firstIndexByLength.TryGetValue(length, out int firstIndex))
                    {
                        firstIndexByLength[length] = i;
                        uniquePayloads.Add(payloads[i]);
                    }
                    else if (!payloads[firstIndex].AsSpan().SequenceEqual(payloads[i]))
                    {
                        uniquePayloads.Add(payloads[i]);
                    }

                    continue;
                }

                if (!hashesByLength.TryGetValue(length, out HashSet<string>? hashes))
                {
                    hashes = new HashSet<string>(StringComparer.Ordinal);
                    hashesByLength[length] = hashes;
                }

                if (hashes.Add(Convert.ToHexString(SHA256.HashData(payloads[i]))))
                {
                    uniquePayloads.Add(payloads[i]);
                }
            }

            return uniquePayloads;
        }

        private static Dictionary<long, int> CountLengths(List<long> lengths)
        {
            var counts = new Dictionary<long, int>(lengths.Count);

            foreach (long length in lengths)
            {
                counts[length] = counts.TryGetValue(length, out int count) ? count + 1 : 1;
            }

            return counts;
        }

        private static bool FilesEqual(string firstPath, string secondPath)
        {
            using var first = new FileStream(firstPath, FileMode.Open, FileAccess.Read, FileShare.Read, COMPARE_BUFFER_SIZE);
            using var second = new FileStream(secondPath, FileMode.Open, FileAccess.Read, FileShare.Read, COMPARE_BUFFER_SIZE);

            byte[] firstBuffer = new byte[COMPARE_BUFFER_SIZE];
            byte[] secondBuffer = new byte[COMPARE_BUFFER_SIZE];

            while (true)
            {
                int firstRead = first.ReadAtLeast(firstBuffer, firstBuffer.Length, throwOnEndOfStream: false);
                int secondRead = second.ReadAtLeast(secondBuffer, secondBuffer.Length, throwOnEndOfStream: false);

                if (firstRead != secondRead)
                {
                    return false;
                }

                if (firstRead == 0)
                {
                    return true;
                }

                if (!firstBuffer.AsSpan(0, firstRead).SequenceEqual(secondBuffer.AsSpan(0, secondRead)))
                {
                    return false;
                }
            }
        }

        private static string ComputeFileHash(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, COMPARE_BUFFER_SIZE);
            return Convert.ToHexString(SHA256.HashData(stream));
        }

        private static byte[] MergeUniqueFiles(List<string> paths)
        {
            var archives = new List<XPCK>();

            try
            {
                XPCK highest;

                try
                {
                    highest = OpenXpck(paths[0]);
                }
                catch (Exception exception) when (IsMalformedXpck(exception))
                {
                    return File.ReadAllBytes(paths[0]);
                }

                archives.Add(highest);

                for (int i = 1; i < paths.Count; i++)
                {
                    XPCK archive;

                    try
                    {
                        archive = OpenXpck(paths[i]);
                    }
                    catch (Exception exception) when (IsMalformedXpck(exception))
                    {
                        break;
                    }

                    archives.Add(archive);
                }

                if (archives.Count == 1 || !ContributesNewFile(archives))
                {
                    return File.ReadAllBytes(paths[0]);
                }

                using var merged = new XPCK();

                for (int i = archives.Count - 1; i >= 0; i--)
                {
                    foreach (var file in archives[i].Directory.Files)
                    {
                        merged.Directory.AddFile(file.Key, file.Value);
                    }
                }

                return merged.Save();
            }
            finally
            {
                foreach (XPCK archive in archives)
                {
                    archive.Dispose();
                }
            }
        }

        private static byte[] MergeUniquePayloads(List<byte[]> payloads)
        {
            var archives = new List<XPCK>();

            try
            {
                XPCK highest;

                try
                {
                    highest = new XPCK(payloads[0]);
                }
                catch (Exception exception) when (IsMalformedXpck(exception))
                {
                    return payloads[0];
                }

                archives.Add(highest);

                for (int i = 1; i < payloads.Count; i++)
                {
                    XPCK archive;

                    try
                    {
                        archive = new XPCK(payloads[i]);
                    }
                    catch (Exception exception) when (IsMalformedXpck(exception))
                    {
                        break;
                    }

                    archives.Add(archive);
                }

                if (archives.Count == 1 || !ContributesNewFile(archives))
                {
                    return payloads[0];
                }

                using var merged = new XPCK();

                for (int i = archives.Count - 1; i >= 0; i--)
                {
                    foreach (var file in archives[i].Directory.Files)
                    {
                        merged.Directory.AddFile(file.Key, file.Value);
                    }
                }

                return merged.Save();
            }
            finally
            {
                foreach (XPCK archive in archives)
                {
                    archive.Dispose();
                }
            }
        }

        private static XPCK OpenXpck(string path)
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

            try
            {
                return new XPCK(stream);
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        }

        private static bool ContributesNewFile(List<XPCK> archives)
        {
            Dictionary<string, SubMemoryStream> highestFiles = archives[0].Directory.Files;

            for (int i = 1; i < archives.Count; i++)
            {
                foreach (string fileName in archives[i].Directory.Files.Keys)
                {
                    if (!highestFiles.ContainsKey(fileName))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsMalformedXpck(Exception exception)
        {
            return exception is InvalidDataException or NotSupportedException or EndOfStreamException;
        }
    }
}
