using System.Collections;
using System.Collections.Generic;
using Bodycam.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OriginalEntity.Interaction
{
    /// <summary>
    /// Persistent singleton that fades to charcoal (#101315), loads the connected floor scene,
    /// places the Player at the matching FloorSpawnPoint, and enforces a brief cooldown to prevent bounce triggers.
    /// </summary>
    public sealed class FloorTransitionManager : MonoBehaviour
    {
        private sealed class PersistedItemRecord
        {
            public string Id;
            public string DisplayName;
            public string Description;
            public ItemCategory Category;
            public int AuthorizationLevel;
            public float Weight;
            public bool CanUse;
            public bool Stackable;
            public int MaxStack;
            public int Quantity;
            public ItemDefinition AssetRef;
        }

        private static FloorTransitionManager _instance;

        private bool _isTransitioning;
        private float _cooldownUntil;
        private float _fadeAlpha;
        private Texture2D _fadeTex;
        private readonly List<PersistedItemRecord> _carriedItems = new List<PersistedItemRecord>();
        private readonly List<ItemDefinition> _runtimeCarriedDefs = new List<ItemDefinition>();

        public static bool IsBlocked => _instance != null && (_instance._isTransitioning || Time.unscaledTime < _instance._cooldownUntil);

        public static void TransitionTo(string sceneName, string targetSpawnId)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
                return;

            EnsureInstance();
            if (_instance._isTransitioning || Time.unscaledTime < _instance._cooldownUntil)
                return;

            _instance.StartCoroutine(_instance.ExecuteTransition(sceneName, targetSpawnId));
        }

        private static void EnsureInstance()
        {
            if (_instance != null)
                return;

            var go = new GameObject("FloorTransitionManager");
            _instance = go.AddComponent<FloorTransitionManager>();
            DontDestroyOnLoad(go);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private IEnumerator ExecuteTransition(string sceneName, string targetSpawnId)
        {
            _isTransitioning = true;
            CapturePlayerInventory();

            yield return FadeRoutine(0f, 1f, 0.40f);

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                Debug.LogError($"[FloorTransition] Failed to load scene '{sceneName}'. Ensure it is added to Build Settings.");
                yield return FadeRoutine(1f, 0f, 0.30f);
                _isTransitioning = false;
                yield break;
            }

            while (!op.isDone)
                yield return null;

            yield return null;

            RestorePlayerInventory();
            ApplySpawn(targetSpawnId);

            // Prevent immediate re-trigger on arrival
            _cooldownUntil = Time.unscaledTime + 1.8f;

            yield return FadeRoutine(1f, 0f, 0.50f);
            _isTransitioning = false;
        }

        private void CapturePlayerInventory()
        {
            _carriedItems.Clear();
            Inventory inv = PlayerContext.Instance != null
                ? PlayerContext.Instance.Inventory
                : Object.FindFirstObjectByType<Inventory>();
            if (inv == null)
                return;

            IReadOnlyList<ItemInstance> items = inv.Items;
            for (int i = 0; i < items.Count; i++)
            {
                ItemInstance inst = items[i];
                if (inst == null || inst.Definition == null)
                    continue;

                ItemDefinition def = inst.Definition;
                // Keep direct reference if it is a persistent project asset (e.g. flashlight.asset)
                bool isPersistent = !string.IsNullOrEmpty(def.ItemId) && def.CanUse && def.EquippedPrefab != null;
                _carriedItems.Add(new PersistedItemRecord
                {
                    Id = def.ItemId,
                    DisplayName = def.DisplayName,
                    Description = def.Description,
                    Category = def.Category,
                    AuthorizationLevel = def.AuthorizationLevel,
                    Weight = def.Weight,
                    CanUse = def.CanUse,
                    Stackable = def.Stackable,
                    MaxStack = def.MaxStack,
                    Quantity = inst.Quantity,
                    AssetRef = isPersistent ? def : null
                });
            }
        }

        private void RestorePlayerInventory()
        {
            if (_carriedItems.Count == 0)
                return;

            Inventory inv = PlayerContext.Instance != null
                ? PlayerContext.Instance.Inventory
                : Object.FindFirstObjectByType<Inventory>();
            if (inv == null)
                return;

            // Index any existing pickups in the newly loaded scene so we can reuse their icons/definitions
            var sceneDefs = new Dictionary<string, ItemDefinition>(System.StringComparer.OrdinalIgnoreCase);
            var pickups = Object.FindObjectsByType<ItemPickup>(FindObjectsSortMode.None);
            for (int i = 0; i < pickups.Length; i++)
            {
                if (pickups[i] != null && pickups[i].Definition != null && !string.IsNullOrEmpty(pickups[i].Definition.ItemId))
                    sceneDefs[pickups[i].Definition.ItemId] = pickups[i].Definition;
            }

            for (int i = 0; i < _carriedItems.Count; i++)
            {
                PersistedItemRecord rec = _carriedItems[i];
                if (string.IsNullOrEmpty(rec.Id) || inv.Has(rec.Id))
                    continue;

                ItemDefinition def = rec.AssetRef;
                if (def == null && !sceneDefs.TryGetValue(rec.Id, out def))
                {
                    def = ScriptableObject.CreateInstance<ItemDefinition>();
                    def.name = rec.Id;
                    def.Configure(rec.Id, rec.DisplayName, rec.Description, rec.Category,
                        rec.AuthorizationLevel, null, rec.Weight, rec.CanUse, null);
                    DontDestroyOnLoad(def);
                    _runtimeCarriedDefs.Add(def);
                }

                inv.TryAdd(def, Mathf.Max(1, rec.Quantity), silent: true);
            }
        }

        private static void ApplySpawn(string targetSpawnId)
        {
            FloorSpawnPoint target = null;
            if (!string.IsNullOrWhiteSpace(targetSpawnId))
            {
                var points = Object.FindObjectsByType<FloorSpawnPoint>(FindObjectsSortMode.None);
                foreach (var p in points)
                {
                    if (p != null && string.Equals(p.SpawnId, targetSpawnId, System.StringComparison.Ordinal))
                    {
                        target = p;
                        break;
                    }
                }
            }

            if (target == null)
                return;

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
                player = GameObject.Find("Player");

            if (player != null)
            {
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;

                player.transform.SetPositionAndRotation(target.transform.position, target.transform.rotation);

                if (cc != null) cc.enabled = true;
            }

            if (!string.IsNullOrWhiteSpace(target.UnlockDoorOnArrival))
            {
                var doors = Object.FindObjectsByType<InteractableDoor>(FindObjectsSortMode.None);
                foreach (var door in doors)
                {
                    if (door != null && string.Equals(door.name, target.UnlockDoorOnArrival, System.StringComparison.Ordinal))
                    {
                        door.SetLocked(false);
                        door.Unlock();
                        break;
                    }
                }
            }
        }

        private IEnumerator FadeRoutine(float from, float to, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                _fadeAlpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            _fadeAlpha = to;
        }

        private void OnGUI()
        {
            if (_fadeAlpha <= 0.005f)
                return;

            if (_fadeTex == null)
            {
                _fadeTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                // Art Direction #101315 (never pure #000000)
                _fadeTex.SetPixel(0, 0, new Color(0.063f, 0.075f, 0.082f, 1f));
                _fadeTex.Apply();
            }

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _fadeAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _fadeTex);
            GUI.color = prev;
        }
    }
}
