using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    [Serializable]
    public sealed class VirtualFile
    {
        [Tooltip("Stable identifier used by terminal commands and save data.")]
        public string id = string.Empty;
        public string name = "file.txt";
        public string title = string.Empty;
        public string category = "General";
        [Tooltip("Provisional in-world date/time label.")]
        public string date = string.Empty;
        [Tooltip("False when the record exists but cannot be consulted yet.")]
        public bool isAvailable = true;
        public string path = "/";
        [TextArea(3, 20)] public string content = string.Empty;
        public bool isFolder;
        public bool locked;
        [Range(0, 5)] public int requiredPermission;
        [Range(0, 5)] public int permission;

        public string DisplayTitle => string.IsNullOrWhiteSpace(title) ? name : title;

        public string FullPath => (string.IsNullOrEmpty(path) || path == "/")
            ? "/" + name
            : path.TrimEnd('/') + "/" + name;
    }

    /// <summary>
    /// In-memory virtual file system. Logic is independent from any UI so terminals,
    /// servers or save systems can query it without screen dependencies.
    /// </summary>
    [Serializable]
    public sealed class VirtualFileSystem
    {
        [SerializeField] private List<VirtualFile> files = new List<VirtualFile>();
        [SerializeField] private int accessLevel = 1;

        public IReadOnlyList<VirtualFile> Files => files;
        public int AccessLevel => accessLevel;

        public void SetAccessLevel(int level) => accessLevel = Mathf.Clamp(level, 0, 5);

        public bool Add(VirtualFile file)
        {
            if (file == null || string.IsNullOrWhiteSpace(file.name))
                return false;
            if (Find(file.name) != null)
                return false;
            files.Add(file);
            return true;
        }

        public bool Delete(string name)
        {
            VirtualFile file = Find(name);
            if (file == null || file.locked)
                return false;
            return files.Remove(file);
        }

        public VirtualFile Find(string nameOrPath)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath))
                return null;
            for (int i = 0; i < files.Count; i++)
            {
                if (files[i] == null)
                    continue;
                if (string.Equals(files[i].name, nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(files[i].id, nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(files[i].title, nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(files[i].FullPath, nameOrPath, StringComparison.OrdinalIgnoreCase))
                    return files[i];
            }
            return null;
        }

        public List<VirtualFile> List(string path = "/")
        {
            List<VirtualFile> result = new List<VirtualFile>();
            for (int i = 0; i < files.Count; i++)
            {
                if (files[i] != null && (string.IsNullOrEmpty(path) || files[i].path == path))
                    result.Add(files[i]);
            }
            return result;
        }

        public bool CanRead(VirtualFile file) =>
            file != null && (!file.locked || accessLevel >= file.requiredPermission);

        public bool TryRead(string name, out string content)
        {
            VirtualFile file = Find(name);
            content = null;
            if (file == null)
            {
                content = "Archivo no encontrado";
                return false;
            }
            if (!file.isAvailable)
            {
                content = "Registro no disponible";
                return false;
            }
            if (!CanRead(file))
            {
                content = "Acceso denegado";
                return false;
            }
            content = string.IsNullOrEmpty(file.content) ? "(vacío)" : file.content;
            return true;
        }

        public bool TryUnlock(string name, int permission)
        {
            VirtualFile file = Find(name);
            if (file == null)
                return false;
            if (permission < file.requiredPermission)
                return false;
            file.locked = false;
            return true;
        }

        public void Configure(List<VirtualFile> initialFiles, int level)
        {
            files = initialFiles ?? new List<VirtualFile>();
            accessLevel = Mathf.Clamp(level, 0, 5);
        }

        public string SerializeToJson() => JsonUtility.ToJson(new Wrapper { files = files, level = accessLevel });

        public void DeserializeFromJson(string json)
        {
            Wrapper wrapper = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<Wrapper>(json);
            if (wrapper == null)
                return;
            files = wrapper.files ?? new List<VirtualFile>();
            accessLevel = wrapper.level;
        }

        [Serializable]
        private sealed class Wrapper
        {
            public List<VirtualFile> files;
            public int level;
        }
    }

    [Serializable]
    public sealed class TerminalCustomCommand
    {
        public string name = "status";
        public string description = "Consulta el estado";
        public string output = "OK";
        public bool requiresUnlocked = true;
    }
}
