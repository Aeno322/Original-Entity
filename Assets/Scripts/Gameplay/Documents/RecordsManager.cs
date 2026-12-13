using System.Collections.Generic;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Read-only catalog of records backed by the virtual file system. Records and
    /// documents share the same data asset; this class only groups and filters them
    /// so the UI/terminal never hard-codes categories.
    /// </summary>
    public sealed class RecordsManager
    {
        private readonly VirtualFileSystem _fileSystem;

        public RecordsManager(VirtualFileSystem fileSystem) => _fileSystem = fileSystem;

        public IReadOnlyList<VirtualFile> All => _fileSystem != null ? _fileSystem.Files : Empty;
        public IReadOnlyList<VirtualFile> Records => Filter(file => !file.isFolder);
        public IReadOnlyList<VirtualFile> Documents => Filter(file =>
            !file.isFolder &&
            (string.Equals(file.category, "Documentos internos", System.StringComparison.OrdinalIgnoreCase) ||
             string.Equals(file.category, "Informes", System.StringComparison.OrdinalIgnoreCase)));

        public bool TryGet(string idOrName, out VirtualFile file)
        {
            file = _fileSystem != null ? _fileSystem.Find(idOrName) : null;
            return file != null;
        }

        public bool TryRead(string idOrName, out string content)
        {
            content = null;
            if (_fileSystem == null)
                return false;
            return _fileSystem.TryRead(idOrName, out content);
        }

        public string BuildCatalog()
        {
            IReadOnlyList<VirtualFile> files = All;
            if (files.Count == 0)
                return "(sin registros)";

            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            builder.AppendLine("REGISTROS DISPONIBLES");
            for (int i = 0; i < files.Count; i++)
            {
                VirtualFile file = files[i];
                if (file == null || file.isFolder)
                    continue;
                string status = !file.isAvailable ? " [NO DISPONIBLE]" : file.locked ? " [BLOQUEADO]" : string.Empty;
                string id = string.IsNullOrWhiteSpace(file.id) ? file.name : file.id;
                builder.AppendLine("• " + file.DisplayTitle + " | " + file.category + " | " + file.date +
                                   " | id: " + id + status);
            }
            return builder.ToString();
        }

        private static IReadOnlyList<VirtualFile> Empty { get; } = new List<VirtualFile>();

        private List<VirtualFile> Filter(System.Func<VirtualFile, bool> predicate)
        {
            List<VirtualFile> result = new List<VirtualFile>();
            if (_fileSystem == null)
                return result;
            for (int i = 0; i < _fileSystem.Files.Count; i++)
            {
                VirtualFile file = _fileSystem.Files[i];
                if (file != null && predicate(file))
                    result.Add(file);
            }
            return result;
        }
    }

    /// <summary>Convenience facade specialized in document reading.</summary>
    public sealed class DocumentManager
    {
        private readonly RecordsManager _records;

        public DocumentManager(VirtualFileSystem fileSystem) => _records = new RecordsManager(fileSystem);

        public IReadOnlyList<VirtualFile> Documents => _records.Documents;

        public bool TryRead(VirtualFile file, out string content)
        {
            content = null;
            if (file == null)
                return false;
            return _records.TryRead(file.name, out content);
        }

        public string ReadOrStatus(VirtualFile file)
        {
            if (file == null)
                return "Documento no encontrado";
            if (!file.isAvailable)
                return "Documento no disponible";
            return _records.TryRead(file.name, out string content) ? content : "Acceso denegado";
        }
    }
}
