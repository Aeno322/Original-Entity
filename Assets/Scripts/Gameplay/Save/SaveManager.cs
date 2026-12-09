using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Versioned JSON persistence. Save data is keyed by stable component ids,
    /// never by scene object references. Writes are atomic (temp + replace) and a
    /// backup is kept so a damaged file can be recovered instead of crashing.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    [DisallowMultipleComponent]
    public sealed class SaveManager : MonoBehaviour
    {
        [Serializable]
        private sealed class SaveFile
        {
            public int version = CurrentVersion;
            public string scene;
            public string savedAtUtc;
            public List<Entry> entries = new List<Entry>();
        }

        [Serializable]
        private sealed class Entry
        {
            public string id;
            public string json;
        }

        private const int CurrentVersion = 1;
        private static readonly HashSet<ISaveable> Registry = new HashSet<ISaveable>();
        private static readonly List<ISaveable> Buffer = new List<ISaveable>(128);

        [Header("Automatic Behaviour")]
        [SerializeField] private bool loadOnStart;
        [SerializeField, Min(0)] private int autoLoadSlot = 0;
        [SerializeField] private bool dontDestroyOnLoad = true;

        public static SaveManager Instance { get; private set; }
        public static bool HasLoadedGame { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (dontDestroyOnLoad)
                DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            if (loadOnStart && HasSave(autoLoadSlot))
                Load(autoLoadSlot);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Registrations are re-established by each component's OnEnable.
        }

        public static void Register(ISaveable saveable)
        {
            if (saveable != null && !string.IsNullOrWhiteSpace(saveable.SaveId))
                Registry.Add(saveable);
        }

        public static void Unregister(ISaveable saveable)
        {
            if (saveable != null)
                Registry.Remove(saveable);
        }

        public static string GetPath(int slot) =>
            Path.Combine(Application.persistentDataPath, $"bodycam_save_{slot}.json");

        public static bool HasSave(int slot = 0) => File.Exists(GetPath(slot));

        public static bool Save(int slot = 0)
        {
            try
            {
                SaveFile file = new SaveFile
                {
                    scene = SceneManager.GetActiveScene().name,
                    savedAtUtc = DateTime.UtcNow.ToString("o")
                };

                CollectSaveables();
                for (int i = 0; i < Buffer.Count; i++)
                {
                    ISaveable saveable = Buffer[i];
                    if (saveable == null)
                        continue;

                    string id;
                    string json;
                    try
                    {
                        id = saveable.SaveId;
                        json = saveable.CaptureState();
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[SaveManager] Skipping '{saveable.GetType().Name}': {exception.Message}");
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(id))
                        continue;
                    file.entries.Add(new Entry { id = id, json = json });
                }

                string jsonFile = JsonUtility.ToJson(file, true);
                if (string.IsNullOrWhiteSpace(jsonFile) || jsonFile.Length < 16)
                    throw new InvalidDataException("Serialized save file is empty.");

                string path = GetPath(slot);
                string temp = path + ".tmp";
                string backup = path + ".bak";

                if (File.Exists(path))
                {
                    if (File.Exists(backup))
                        File.Delete(backup);
                    File.Move(path, backup);
                }

                File.WriteAllText(temp, jsonFile);
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(temp, path);

                HasLoadedGame = true;
                GameplayEvents.RaiseSaveCompleted(path);
                GameplayEvents.Message("Partida guardada");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("[SaveManager] Save failed: " + exception);
                GameplayEvents.RaiseSaveFailed(exception.Message);
                GameplayEvents.Message("Error al guardar");
                return false;
            }
        }

        public static bool Load(int slot = 0)
        {
            string path = GetPath(slot);
            if (!File.Exists(path))
            {
                GameplayEvents.RaiseSaveFailed("No existe la partida");
                return false;
            }

            SaveFile file = TryRead(path);
            if (file == null)
            {
                string backup = path + ".bak";
                if (File.Exists(backup))
                    file = TryRead(backup);

                if (file == null)
                {
                    GameplayEvents.RaiseSaveFailed("Archivo dañado");
                    GameplayEvents.Message("La partida está dañada");
                    return false;
                }
            }

            if (file.version > CurrentVersion)
            {
                GameplayEvents.RaiseSaveFailed("Versión no compatible");
                GameplayEvents.Message("Partida de una versión más reciente");
                return false;
            }

            try
            {
                Dictionary<string, string> entries = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int i = 0; i < file.entries.Count; i++)
                {
                    Entry entry = file.entries[i];
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.id))
                        entries[entry.id] = entry.json;
                }

                CollectSaveables();
                int restored = 0;
                for (int i = 0; i < Buffer.Count; i++)
                {
                    ISaveable saveable = Buffer[i];
                    if (saveable == null)
                        continue;
                    if (!entries.TryGetValue(saveable.SaveId, out string json))
                        continue;

                    try
                    {
                        saveable.RestoreState(json);
                        restored++;
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[SaveManager] Restore failed for '{saveable.SaveId}': {exception.Message}");
                    }
                }

                HasLoadedGame = true;
                GameplayEvents.RaiseGameLoaded();
                GameplayEvents.Message("Partida cargada");
                Debug.Log($"[SaveManager] Restored {restored} systems from slot {slot}.");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("[SaveManager] Load failed: " + exception);
                GameplayEvents.RaiseSaveFailed(exception.Message);
                return false;
            }
        }

        public static bool SaveCheckpoint(int slot = 99) => Save(slot);
        public static bool LoadCheckpoint(int slot = 99) => Load(slot);

        public static void DeleteSave(int slot = 0)
        {
            try
            {
                string path = GetPath(slot);
                if (File.Exists(path))
                    File.Delete(path);
                if (File.Exists(path + ".bak"))
                    File.Delete(path + ".bak");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[SaveManager] Delete failed: " + exception.Message);
            }
        }

        private static SaveFile TryRead(string path)
        {
            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                    return null;
                SaveFile file = JsonUtility.FromJson<SaveFile>(json);
                return file != null && file.entries != null ? file : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveManager] Could not read '{path}': {exception.Message}");
                return null;
            }
        }

        private static void CollectSaveables()
        {
            Buffer.Clear();
            Buffer.AddRange(Registry);

            // Include inactive objects: collected pickups and closed containers must
            // still persist their state.
            MonoScriptScan(Buffer);

            for (int i = Buffer.Count - 1; i >= 0; i--)
            {
                if (Buffer[i] == null)
                    Buffer.RemoveAt(i);
            }
        }

        private static void MonoScriptScan(List<ISaveable> output)
        {
            MonoBehaviour[] behaviours = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour != null && behaviour is ISaveable saveable && behaviour.gameObject.scene.IsValid())
                {
                    if (!output.Contains(saveable))
                        output.Add(saveable);
                }
            }
        }
    }
}
