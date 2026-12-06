using global::Android.Content;
using global::Android.Provider;
using YWML.Src.Install;

namespace YWML.Android.Services
{
    public sealed class SafInstallDestination : IInstallDestination
    {
        private const int OUTPUT_BUFFER_SIZE = 128 * 1024;
        private static readonly string[] ChildProjection =
        {
            DocumentsContract.Document.ColumnDocumentId,
            DocumentsContract.Document.ColumnDisplayName,
            DocumentsContract.Document.ColumnMimeType
        };

        private readonly string _treeUri;
        private readonly string _baseRelativePath;
        private readonly Dictionary<string, Dictionary<string, (string DocumentId, string? MimeType)>> _childrenCache;
        private global::Android.Net.Uri? _parsedTreeUri;
        private string? _rootDocId;

        public SafInstallDestination(string treeUri, string baseRelativePath)
            : this(treeUri, baseRelativePath, new Dictionary<string, Dictionary<string, (string DocumentId, string? MimeType)>>(StringComparer.Ordinal))
        {
        }

        private SafInstallDestination(
            string treeUri,
            string baseRelativePath,
            Dictionary<string, Dictionary<string, (string DocumentId, string? MimeType)>> childrenCache)
        {
            _treeUri = treeUri;
            _baseRelativePath = baseRelativePath;
            _childrenCache = childrenCache;
        }

        public IInstallDestination Parent => new SafInstallDestination(_treeUri, GetParentRelativePath(_baseRelativePath), _childrenCache);

        private static string GetParentRelativePath(string baseRelativePath)
        {
            var normalized = baseRelativePath.Replace('\\', '/').Trim('/');
            var lastSlash = normalized.LastIndexOf('/');
            return lastSlash < 0 ? string.Empty : normalized[..lastSlash];
        }

        public Stream OpenWrite(string relativePath)
        {
            var context = global::Android.App.Application.Context!;
            var resolver = context.ContentResolver!;
            var treeUri = _parsedTreeUri ??= global::Android.Net.Uri.Parse(_treeUri)!;
            var parentDocId = _rootDocId ??= DocumentsContract.GetTreeDocumentId(treeUri)!;

            var combined = string.IsNullOrEmpty(_baseRelativePath)
                ? relativePath
                : $"{_baseRelativePath}/{relativePath}";
            var segments = combined.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

            for (var i = 0; i < segments.Length - 1; i++)
            {
                parentDocId = GetOrCreateDirectory(resolver, treeUri, parentDocId, segments[i]);
            }

            var fileUri = CreateFile(resolver, treeUri, parentDocId, segments[^1]);
            var rawStream = resolver.OpenOutputStream(fileUri)!;
            return new BufferedStream(rawStream, OUTPUT_BUFFER_SIZE);
        }

        public void DeleteDirectory(string relativePath)
        {
            var context = global::Android.App.Application.Context!;
            var resolver = context.ContentResolver!;
            var treeUri = _parsedTreeUri ??= global::Android.Net.Uri.Parse(_treeUri)!;
            var parentDocId = _rootDocId ??= DocumentsContract.GetTreeDocumentId(treeUri)!;

            var combined = string.IsNullOrEmpty(_baseRelativePath)
                ? relativePath
                : $"{_baseRelativePath}/{relativePath}";
            var segments = combined.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length == 0)
            {
                return;
            }

            for (var i = 0; i < segments.Length - 1; i++)
            {
                var children = GetChildren(resolver, treeUri, parentDocId);
                if (!children.TryGetValue(segments[i], out var existing) || existing.MimeType != DocumentsContract.Document.MimeTypeDir)
                {
                    return;
                }

                parentDocId = existing.DocumentId;
            }

            var parentChildren = GetChildren(resolver, treeUri, parentDocId);
            if (!parentChildren.TryGetValue(segments[^1], out var target) || target.MimeType != DocumentsContract.Document.MimeTypeDir)
            {
                return;
            }

            var targetUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, target.DocumentId)!;
            DocumentsContract.DeleteDocument(resolver, targetUri);
            parentChildren.Remove(segments[^1]);
            EvictCache(target.DocumentId);
        }

        private void EvictCache(string documentId)
        {
            var stale = new HashSet<string>(StringComparer.Ordinal);
            CollectCachedDocuments(documentId, stale);

            foreach (var cachedDocumentId in stale)
            {
                _childrenCache.Remove(cachedDocumentId);
            }
        }

        private void CollectCachedDocuments(string documentId, HashSet<string> collected)
        {
            if (!collected.Add(documentId))
            {
                return;
            }

            if (_childrenCache.TryGetValue(documentId, out var children))
            {
                foreach (var child in children.Values)
                {
                    CollectCachedDocuments(child.DocumentId, collected);
                }
            }
        }

        private string GetOrCreateDirectory(ContentResolver resolver, global::Android.Net.Uri treeUri, string parentDocId, string name)
        {
            var children = GetChildren(resolver, treeUri, parentDocId);
            if (children.TryGetValue(name, out var existing) && existing.MimeType == DocumentsContract.Document.MimeTypeDir)
            {
                return existing.DocumentId;
            }

            var parentUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, parentDocId);
            var created = DocumentsContract.CreateDocument(resolver, parentUri, DocumentsContract.Document.MimeTypeDir, name)!;
            var createdDocId = DocumentsContract.GetDocumentId(created)!;
            children[name] = (createdDocId, DocumentsContract.Document.MimeTypeDir);
            _childrenCache[createdDocId] = new Dictionary<string, (string DocumentId, string? MimeType)>(StringComparer.Ordinal);
            return createdDocId;
        }

        private global::Android.Net.Uri CreateFile(ContentResolver resolver, global::Android.Net.Uri treeUri, string parentDocId, string name)
        {
            var children = GetChildren(resolver, treeUri, parentDocId);
            if (children.TryGetValue(name, out var existing))
            {
                var existingUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, existing.DocumentId)!;
                DocumentsContract.DeleteDocument(resolver, existingUri);
                children.Remove(name);
            }

            var parentUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, parentDocId);
            var created = DocumentsContract.CreateDocument(resolver, parentUri, "application/octet-stream", name)!;
            var createdDocId = DocumentsContract.GetDocumentId(created)!;
            children[name] = (createdDocId, "application/octet-stream");
            return created;
        }

        private Dictionary<string, (string DocumentId, string? MimeType)> GetChildren(
            ContentResolver resolver,
            global::Android.Net.Uri treeUri,
            string parentDocId)
        {
            if (_childrenCache.TryGetValue(parentDocId, out var cached))
            {
                return cached;
            }

            var children = new Dictionary<string, (string DocumentId, string? MimeType)>(StringComparer.Ordinal);
            var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentDocId);

            using var cursor = resolver.Query(childrenUri, ChildProjection, null, null, null);
            if (cursor != null)
            {
                while (cursor.MoveToNext())
                {
                    var documentId = cursor.GetString(0);
                    var displayName = cursor.GetString(1);
                    var mime = cursor.GetString(2);
                    if (documentId != null && displayName != null)
                    {
                        children.TryAdd(displayName, (documentId, mime));
                    }
                }
            }

            _childrenCache[parentDocId] = children;
            return children;
        }
    }
}
