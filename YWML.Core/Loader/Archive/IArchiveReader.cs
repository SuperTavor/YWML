using YWML.Src.Loader.Archive.DataClasses;

namespace YWML.Src.Loader.Archive
{
    public interface IArchiveReader : IDisposable
    {
        IReadOnlyList<CArchiveEntry> Entries { get; }

        Stream OpenEntry(CArchiveEntry entry);

        void ReadEntriesSequentially(Func<CArchiveEntry, bool> shouldRead, Action<CArchiveEntry, Stream?> onEntry)
        {
            foreach (var entry in Entries)
            {
                if (!shouldRead(entry))
                {
                    continue;
                }

                if (entry.IsDirectory)
                {
                    onEntry(entry, null);
                    continue;
                }

                using var stream = OpenEntry(entry);
                onEntry(entry, stream);
            }
        }
    }
}
