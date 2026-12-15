using System.Collections.Generic;
using Bodycam.Gameplay;
using Bodycam.Player;
using OriginalEntity.Interaction;
using UnityEngine;

/// <summary>
/// Connects the existing Level 0 props to the gameplay framework without moving
/// or replacing any authored scene objects. The component lives on the player
/// instance of Nivel0_Administracion only, so other scenes are untouched.
/// </summary>
[DisallowMultipleComponent]
public sealed class Level0GameplayBootstrap : MonoBehaviour
{
    private enum AccessMode
    {
        Free,
        Key,
        CardOnly,
        PermanentlyLocked
    }

    private sealed class CardDefinition
    {
        public string Id;
        public string Label;
        public string Description;
        public string ReaderName;
        public string ReaderLabel;
        public string DoorName;
        public string ExistingObjectName;
        public int Level;
        public Vector3 Position;
        public bool RepositionReader;
        public Vector3 ReaderPosition;
        public float ReaderRotationY;
    }

    private sealed class DoorDefinition
    {
        public string Name;
        public string Label;
        public AccessMode Mode;
        public CardDefinition Card;
        public Vector3 KeyPosition;
        public string ExistingKeyObject;
    }

    [Header("Testing")]
    [SerializeField] private bool unlockAllDoors = false;

    [Header("Items")]
    [SerializeField] private ItemDefinition flashlightItem;
    [SerializeField] private Texture2D securityCardFace;
    [SerializeField] private GameObject keyPickupPrefab;
    [SerializeField] private GameObject cardPickupPrefab;

    [Header("Audio")]
    [SerializeField] private AudioClip accessBeep;
    [SerializeField] private AudioClip accessDeniedClip;
    [SerializeField] private AudioClip doorOpenClip;
    [SerializeField] private AudioClip doorCloseClip;
    [SerializeField] private AudioClip doorLockedClip;
    [SerializeField] private AudioClip doorUnlockClip;
    [SerializeField] private AudioClip pickupClip;
    [SerializeField] private AudioClip concreteFootstep;
    [SerializeField] private AudioClip woodFootstep;
    [SerializeField] private AudioClip metalFootstep;
    [SerializeField] private AudioClip jumpClip;
    [SerializeField] private AudioClip alarmClip;
    [SerializeField] private AudioClip ambientClip;
    [SerializeField] private AudioClip sensorClip;
    [SerializeField] private AudioClip objectiveClip;

    // ------------------------------------------------------------------
    // Credential map. Each card is valid on exactly one reader and each key
    // is valid on exactly one door.
    // ------------------------------------------------------------------
    private static readonly CardDefinition CardUtility = new CardDefinition
    {
        Id = "CARD_UTILITY_HVAC",
        Label = "Tarjeta de sala técnica",
        Description = "Credencial electrónica. Solo válida en el lector de sala técnica.",
        ReaderName = "Reader_UtilityDoor",
        ReaderLabel = "Lector de sala técnica",
        DoorName = "Door_Utility_HVAC",
        ExistingObjectName = "Keycard_Reception",
        Level = 1,
        Position = new Vector3(11.88f, 1.155f, 9.95f)
    };

    private static readonly CardDefinition CardCentralStair = new CardDefinition
    {
        Id = "CARD_CENTRAL_STAIR",
        Label = "Tarjeta de escalera central",
        Description = "Credencial electrónica. Solo válida en el lector de escalera central.",
        ReaderName = "Reader_MainElevator",
        ReaderLabel = "Lector de escalera central",
        DoorName = "Door_CentralStair",
        Level = 2,
        Position = new Vector3(22.55f, 0.76f, 12.95f),
        RepositionReader = true,
        ReaderPosition = new Vector3(21.15f, 1.32f, 17.56f),
        ReaderRotationY = 0f
    };

    private static readonly CardDefinition CardItRoom = new CardDefinition
    {
        Id = "CARD_IT_SERVER",
        Label = "Tarjeta de servidores",
        Description = "Credencial electrónica. Solo válida en el lector de servidores.",
        ReaderName = "Reader_ITRoom",
        ReaderLabel = "Lector de servidores",
        DoorName = "Door_IT_ServerRoom",
        Level = 3,
        Position = new Vector3(24.22f, 0.76f, 12.12f)
    };

    private static readonly CardDefinition[] Cards =
    {
        CardUtility,
        CardCentralStair,
        CardItRoom
    };

    private static readonly DoorDefinition[] Doors =
    {
        // Main entrance is permanently sealed (exterior vestibule removed); south lobby door is free.
        new DoorDefinition { Name = "Door_Airlock_Entry", Label = "Puerta principal", Mode = AccessMode.PermanentlyLocked },
        new DoorDefinition { Name = "Door_Lobby_DoubleS", Label = "Puerta doble sur", Mode = AccessMode.Free },

        // Card-only doors. Must be opened from the reader, never directly.
        new DoorDefinition { Name = "Door_Utility_HVAC", Label = "Sala técnica", Mode = AccessMode.CardOnly, Card = CardUtility },
        new DoorDefinition { Name = "Door_CentralStair", Label = "Escalera central", Mode = AccessMode.CardOnly, Card = CardCentralStair },
        new DoorDefinition { Name = "Door_IT_ServerRoom", Label = "Sala de servidores", Mode = AccessMode.CardOnly, Card = CardItRoom },

        // One unique key per access-controlled door. Two are hidden in corridors;
        // the rest are hidden in rooms the player can already enter.
        new DoorDefinition { Name = "Door_Lobby_DoubleN", Label = "Puerta doble norte", Mode = AccessMode.Key, KeyPosition = new Vector3(3.20f, 0.02f, 13.40f) },
        new DoorDefinition { Name = "Door_Storage", Label = "Almacén", Mode = AccessMode.Key, KeyPosition = new Vector3(12.40f, 1.155f, 9.55f), ExistingKeyObject = "Key_Security" },
        new DoorDefinition { Name = "Door_Restroom_W", Label = "Baño oeste", Mode = AccessMode.Key, KeyPosition = new Vector3(27.74f, 0.76f, 12.19f) },
        new DoorDefinition { Name = "Door_Restroom_E", Label = "Baño este", Mode = AccessMode.Key, KeyPosition = new Vector3(26.26f, 0.76f, 14.81f) },
        new DoorDefinition { Name = "Door_Exec1", Label = "Oficina ejecutiva 1", Mode = AccessMode.Key, KeyPosition = new Vector3(30.94f, 0.76f, 12.19f) },
        new DoorDefinition { Name = "Door_Exec2_Mercer", Label = "Oficina de Mercer", Mode = AccessMode.Key, KeyPosition = new Vector3(27.74f, 0.76f, 16.09f) },
        new DoorDefinition { Name = "Door_Conference", Label = "Sala de conferencias", Mode = AccessMode.Key, KeyPosition = new Vector3(29.46f, 0.76f, 14.81f) },
        new DoorDefinition { Name = "Door_BreakRoom", Label = "Sala de descanso", Mode = AccessMode.Key, KeyPosition = new Vector3(23.06f, 0.76f, 10.91f) },
        new DoorDefinition { Name = "Door_Records_W", Label = "Archivo oeste", Mode = AccessMode.Key, KeyPosition = new Vector3(24.54f, 0.76f, 16.09f) },
        new DoorDefinition { Name = "Door_Records_E", Label = "Archivo este", Mode = AccessMode.Key, KeyPosition = new Vector3(21.30f, 0.02f, 18.40f) },

        // Bathroom stalls are intentionally excluded from the key system.
        new DoorDefinition { Name = "Door_Stall_Men", Label = "Cubículo de baño", Mode = AccessMode.Free },
        new DoorDefinition { Name = "Door_Stall_Women_1", Label = "Cubículo de baño", Mode = AccessMode.Free },
        new DoorDefinition { Name = "Door_Stall_Women_2", Label = "Cubículo de baño", Mode = AccessMode.Free }
    };

    private const float ReaderUseDistance = 1.25f;
    private const float ReaderAimRadius = 0.4f;

    private readonly List<Object> _runtimeAssets = new List<Object>();
    private readonly Dictionary<string, ItemDefinition> _accessItems = new Dictionary<string, ItemDefinition>();
    private Sprite _cardIcon;
    private Sprite _keyIcon;
    private Transform _accessItemsRoot;
    private ComputerTerminal _storyTerminal;
    private SectionPowerController _sectionPowerController;
    private float _storyShutdownAt;
    private bool _storyShutdownQueued;
    private bool _storyOutageStarted;

    private const float StoryOutageDelay = 12f;

    private void Awake()
    {
        SetupAudio();
        EnsurePlayerSystems();

        if (GetComponent<PlayerInteractor>() is PlayerInteractor legacyInteractor)
            legacyInteractor.enabled = false; // InteractionScanner owns interaction now.

        if (FindFirstObjectByType<GameplayHUD>() == null)
            new GameObject("Level0_GameplayHUD").AddComponent<GameplayHUD>();

        ConfigureItemDefinitions();
        AddStartingFlashlight();
        SetupDoors();
        SetupReaders();
        SetupAccessItems();
        SetupComputers();
        _sectionPowerController = FindFirstObjectByType<SectionPowerController>();
    }

    private void Update()
    {
        if (_storyOutageStarted)
            return;

        if (_sectionPowerController != null && !_sectionPowerController.IsPowered)
        {
            _storyOutageStarted = true;
            return;
        }

        if (_storyTerminal == null)
            return;

        if (!_storyShutdownQueued && _storyTerminal.IsSessionOpen)
        {
            _storyShutdownQueued = true;
            _storyShutdownAt = Time.time + StoryOutageDelay;
            GameplayEvents.Message("El registro advierte de una falla inminente en el generador principal.");
        }

        if (_storyShutdownQueued && Time.time >= _storyShutdownAt)
        {
            GameplayEvents.Message("CORTE DE ENERGÍA. Busca el generador de la sala técnica y reinícialo.");
            bool started = _sectionPowerController != null &&
                           _sectionPowerController.TriggerControlledShutdown();
            _storyOutageStarted = true;
            if (!started)
                Debug.LogError("Level0GameplayBootstrap: no se pudo iniciar el apagón narrativo; revisa el generador de administración.");
        }
    }

    private void SetupAudio()
    {
        AudioManager manager = FindFirstObjectByType<AudioManager>();
        if (manager == null)
            manager = new GameObject("GameplayAudioManager").AddComponent<AudioManager>();
        manager.ConfigureAmbient(ambientClip);

        AudioEventRelay relay = manager.GetComponent<AudioEventRelay>();
        if (relay == null)
            relay = manager.gameObject.AddComponent<AudioEventRelay>();
        relay.Configure(pickupClip, pickupClip, doorOpenClip, doorCloseClip,
            null, sensorClip, alarmClip, objectiveClip);

        FootstepSystem footsteps = GetComponent<FootstepSystem>();
        if (footsteps != null)
            footsteps.ConfigureDefaultClips(concreteFootstep, woodFootstep, metalFootstep);
        PlayerJump jump = GetComponent<PlayerJump>();
        if (jump != null)
            jump.ConfigureAudio(jumpClip);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _runtimeAssets.Count; i++)
        {
            if (_runtimeAssets[i] != null)
                Destroy(_runtimeAssets[i]);
        }
    }

    private void EnsurePlayerSystems()
    {
        if (GetComponent<UniqueId>() == null)
            gameObject.AddComponent<UniqueId>();

        if (GetComponent<Inventory>() == null)
            gameObject.AddComponent<Inventory>();

        if (GetComponent<PlayerContext>() == null)
            gameObject.AddComponent<PlayerContext>();

        if (GetComponent<EquipmentController>() == null)
            gameObject.AddComponent<EquipmentController>();

        if (GetComponent<InteractionScanner>() == null)
            gameObject.AddComponent<InteractionScanner>();

        // Keys and cards are individual (non-stackable) items, so the default
        // 12-slot inventory is not enough to carry all level credentials.
        Inventory inventory = GetComponent<Inventory>();
        if (inventory != null)
            inventory.Configure(24, false, 100f);

        // PlayerContext resolved its references in its own Awake, before the
        // remaining components existed, so refresh once the player is complete.
        PlayerContext context = GetComponent<PlayerContext>();
        if (context != null)
            context.Resolve();
    }

    private void ConfigureItemDefinitions()
    {
        _cardIcon = securityCardFace != null ? CreateSprite(securityCardFace) : CreateCardIcon();
        _keyIcon = CreateKeyIcon();

        if (flashlightItem != null)
        {
            flashlightItem.Configure(flashlightItem.ItemId,
                "Linterna",
                "Linterna portátil con batería. Abre/cierra el haz con el uso.",
                ItemCategory.Device, 0, null, 0.6f, true, flashlightItem.EquippedPrefab);
        }
    }

    private void AddStartingFlashlight()
    {
        Inventory inventory = GetComponent<Inventory>();
        if (inventory == null || flashlightItem == null)
            return;
        if (!inventory.Has(flashlightItem.ItemId))
            inventory.TryAdd(flashlightItem, silent: true);
    }

    private void SetupAccessItems()
    {
        if (_accessItemsRoot == null)
        {
            GameObject root = new GameObject("Level0_AccessItems");
            root.transform.SetParent(transform.parent, false);
            _accessItemsRoot = root.transform;
        }

        for (int i = 0; i < Doors.Length; i++)
        {
            DoorDefinition door = Doors[i];
            if (door.Mode != AccessMode.Key)
                continue;

            string keyId = KeyIdFor(door.Name);
            ItemDefinition definition = CreateAccessItem(keyId,
                "Llave de " + door.Label,
                "Llave física. Solo abre " + door.Label + ".",
                ItemCategory.Key, 0, _keyIcon, 0.2f);
            _accessItems[keyId] = definition;

            SpawnOrReusePickup("Key_" + door.Name, door.ExistingKeyObject, door.KeyPosition,
                definition, keyPickupPrefab, true, new Vector3(0.42f, 0.18f, 0.28f));
        }

        for (int i = 0; i < Cards.Length; i++)
        {
            CardDefinition card = Cards[i];
            ItemDefinition definition = CreateAccessItem(card.Id, card.Label, card.Description,
                ItemCategory.Card, card.Level, _cardIcon, 0.2f);
            _accessItems[card.Id] = definition;

            SpawnOrReusePickup("Card_" + card.ReaderName, card.ExistingObjectName, card.Position,
                definition, cardPickupPrefab, false, new Vector3(0.4f, 0.16f, 0.3f));
        }
    }

    private ItemDefinition CreateAccessItem(string id, string label, string description,
        ItemCategory category, int authorizationLevel, Sprite icon, float weight)
    {
        ItemDefinition definition = ScriptableObject.CreateInstance<ItemDefinition>();
        definition.name = id;
        definition.Configure(id, label, description, category, authorizationLevel, icon, weight);
        _runtimeAssets.Add(definition);
        return definition;
    }

    private void SpawnOrReusePickup(string objectName, string existingObjectName, Vector3 position,
        ItemDefinition definition, GameObject prefab, bool isKey, Vector3 colliderSize)
    {
        GameObject target = null;
        if (!string.IsNullOrWhiteSpace(existingObjectName))
            target = GameObject.Find(existingObjectName);

        if (target == null && prefab != null)
            target = Instantiate(prefab, position, Quaternion.identity, _accessItemsRoot);

        if (target == null)
            target = CreateFallbackPickup(isKey);

        if (target.transform.parent != _accessItemsRoot)
            target.transform.SetParent(_accessItemsRoot, true);

        target.name = objectName;
        target.SetActive(true);
        target.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 25f, 0f));
        target.transform.localScale = Vector3.one * (isKey ? 1.0f : 1.08f);

        ConfigurePickup(target, definition, colliderSize);
    }

    private void ConfigurePickup(GameObject target, ItemDefinition definition, Vector3 colliderSize)
    {
        UniqueId uniqueId = target.GetComponent<UniqueId>();
        if (uniqueId == null)
            uniqueId = target.AddComponent<UniqueId>();
        uniqueId.SetId("level0_pickup_" + definition.ItemId);

        Collider collider = target.GetComponent<Collider>();
        if (collider == null)
        {
            BoxCollider box = target.AddComponent<BoxCollider>();
            box.size = colliderSize;
            box.isTrigger = false;
        }
        else if (collider is BoxCollider box && box.size.sqrMagnitude < 0.0001f)
        {
            box.size = colliderSize;
            box.isTrigger = false;
        }

        ItemPickup pickup = target.GetComponent<ItemPickup>();
        if (pickup == null)
            pickup = target.AddComponent<ItemPickup>();
        AddIdentificationGlow(target, definition.Category == ItemCategory.Key);
        pickup.Configure(definition, 1);
    }

    private static void AddIdentificationGlow(GameObject target, bool isKey)
    {
        Transform existing = target.transform.Find("IdentificationGlow");
        GameObject glow = existing != null ? existing.gameObject : new GameObject("IdentificationGlow");
        if (existing == null)
            glow.transform.SetParent(target.transform, false);
        glow.transform.localPosition = new Vector3(0f, 0.16f, 0f);
        glow.transform.localRotation = Quaternion.identity;
        glow.transform.localScale = Vector3.one;

        Light point = glow.GetComponent<Light>();
        if (point == null)
            point = glow.AddComponent<Light>();
        point.type = LightType.Point;
        point.color = isKey ? new Color(1f, 0.78f, 0.48f) : new Color(0.58f, 0.82f, 1f);
        point.intensity = 0.28f;
        point.range = 1.8f;
        point.shadows = LightShadows.None;
        point.renderMode = LightRenderMode.Auto;
    }

    private GameObject CreateFallbackPickup(bool isKey)
    {
        GameObject root = new GameObject(isKey ? "KeyPickup" : "CardPickup");
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localScale = isKey
            ? new Vector3(0.14f, 0.03f, 0.03f)
            : new Vector3(0.12f, 0.07f, 0.01f);

        Collider visualCollider = visual.GetComponent<Collider>();
        if (visualCollider != null)
            Destroy(visualCollider);

        Renderer renderer = visual.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (renderer != null && shader != null)
        {
            Material material = new Material(shader)
            {
                name = isKey ? "RuntimeKeyItem" : "RuntimeCardItem",
                color = isKey
                    ? new Color(0.78f, 0.58f, 0.18f, 1f)
                    : new Color(0.2f, 0.5f, 0.72f, 1f)
            };
            renderer.sharedMaterial = material;
            _runtimeAssets.Add(material);
        }

        return root;
    }

    private void SetupDoors()
    {
        for (int i = 0; i < Doors.Length; i++)
        {
            DoorDefinition definition = Doors[i];
            InteractableDoor door = FindDoor(definition.Name);
            if (door == null)
                continue;

            if (definition.Mode == AccessMode.PermanentlyLocked)
            {
                door.ConfigurePermanentlyLocked(definition.Label, "Puerta sellada");
                continue;
            }

            if (unlockAllDoors)
            {
                door.ConfigureFree(definition.Label);
                continue;
            }

            switch (definition.Mode)
            {
                case AccessMode.Free:
                    door.ConfigureFree(definition.Label);
                    break;

                case AccessMode.Key:
                    door.ConfigureKey(definition.Label, KeyIdFor(definition.Name));
                    break;

                case AccessMode.CardOnly:
                    if (definition.Card != null)
                        door.ConfigureReaderOnly(definition.Label, definition.Card.Level, definition.Card.Id);
                    break;
            }
        }

        InteractableDoor[] doors = FindObjectsByType<InteractableDoor>(FindObjectsSortMode.None);
        for (int i = 0; i < doors.Length; i++)
            // AudioEventRelay plays the open/close events so these don't double
            // with a local AudioSource on every door. Keep lock feedback local.
            doors[i].ConfigureAudio(null, null, doorLockedClip, doorUnlockClip);
    }

    private void SetupReaders()
    {
        for (int i = 0; i < Cards.Length; i++)
        {
            CardDefinition card = Cards[i];
            GameObject reader = GameObject.Find(card.ReaderName);
            InteractableDoor door = FindDoor(card.DoorName);
            if (reader == null || door == null)
            {
                Debug.LogWarning("Level0GameplayBootstrap: lector o puerta no encontrados -> " +
                                 card.ReaderName + " / " + card.DoorName);
                continue;
            }

            // Some authored readers sit in an unrelated part of the level. Move
            // them next to the door they actually control so proximity is meaningful.
            if (card.RepositionReader)
            {
                reader.transform.SetPositionAndRotation(card.ReaderPosition, Quaternion.Euler(0f, card.ReaderRotationY, 0f));
            }

            if (reader.GetComponent<Collider>() == null)
            {
                BoxCollider collider = reader.AddComponent<BoxCollider>();
                collider.center = Vector3.zero;
                collider.size = new Vector3(0.4f, 0.5f, 0.2f);
                collider.isTrigger = false;
            }

            AccessReaderController controller = reader.GetComponent<AccessReaderController>();
            if (controller == null)
                controller = reader.AddComponent<AccessReaderController>();

            controller.Configure(card.ReaderLabel, card.Level, door, null,
                accessBeep, accessDeniedClip);
            controller.ConfigureCardId(card.Id);
            controller.ConfigureUseRange(ReaderUseDistance, ReaderAimRadius);
        }
    }

    private static string KeyIdFor(string doorName) => "KEY_" + doorName.ToUpperInvariant();

    private static InteractableDoor FindDoor(string objectName)
    {
        GameObject target = GameObject.Find(objectName);
        if (target == null)
        {
            Debug.LogWarning("Level0GameplayBootstrap: puerta no encontrada -> " + objectName);
            return null;
        }
        return target.GetComponent<InteractableDoor>();
    }

    private void SetupComputers()
    {
        VirtualFileSystem files = CreateProvisionalFiles();
        GameObject[] all = FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            GameObject candidate = all[i];
            if (candidate == null || !candidate.name.StartsWith("PC_"))
                continue;

            UniqueId uniqueId = candidate.GetComponent<UniqueId>();
            if (uniqueId == null)
                uniqueId = candidate.AddComponent<UniqueId>();
            uniqueId.SetId("level0_terminal_" + candidate.name);

            if (candidate.GetComponent<Collider>() == null)
            {
                BoxCollider collider = candidate.AddComponent<BoxCollider>();
                collider.center = new Vector3(0f, 0.22f, 0f);
                collider.size = new Vector3(0.9f, 0.55f, 0.64f);
            }

            ComputerTerminal terminal = candidate.GetComponent<ComputerTerminal>();
            if (terminal == null)
                terminal = candidate.AddComponent<ComputerTerminal>();

            // Terminals boot independently, then follow the section-level outage.
            terminal.SetCircuitId("Section0_Administracion");
            terminal.SetRequiresPower(false);
            terminal.ConfigureForLevel(candidate.name, files, false, null,
                candidate.name.Replace("PC_", "Terminal "));
            if (candidate.name == "PC_Reception")
                _storyTerminal = terminal;
        }
    }

    private static VirtualFileSystem CreateProvisionalFiles()
    {
        VirtualFileSystem files = new VirtualFileSystem();

        files.Add(new VirtualFile
        {
            id = "record_admin_001",
            name = "REGISTRO_ADMIN_001.txt",
            title = "Registro de incidencias administrativas",
            category = "Administración",
            date = "2026-04-12 09:20",
            path = "/",
            content = "AVISO DE MANTENIMIENTO\nSe registraron caídas breves de tensión en el circuito de iluminación. " +
                      "Si el generador principal se detiene, solicita acceso a la sala técnica y reinícialo manualmente. " +
                      "La tarjeta autorizada está asignada al puesto de recepción."
        });
        files.Add(new VirtualFile
        {
            id = "record_security_001",
            name = "PARTE_SEGURIDAD_001.txt",
            title = "Parte de seguridad del turno",
            category = "Seguridad",
            date = "2026-04-12 22:05",
            path = "/",
            content = "PARTE DE TURNO\nEl generador de Administración ha emitido dos avisos de sobrecarga. " +
                      "No se autorizó detenerlo mientras el edificio siguiera ocupado. " +
                      "Ante un apagón, el reinicio debe hacerse desde el panel local de la sala técnica."
        });
        files.Add(new VirtualFile
        {
            id = "log_access_001",
            name = "LOG_ACCESOS_001.txt",
            title = "Registro de accesos electrónicos",
            category = "Seguridad",
            date = "2026-04-13 01:44",
            path = "/",
            content = "01:02  Tarjeta de sala técnica  Lector sala técnica  OK\n" +
                      "01:17  Tarjeta de escalera      Lector escalera      OK\n" +
                      "01:40  Tarjeta de servidores    Lector servidores    OK"
        });
        files.Add(new VirtualFile
        {
            id = "document_protocol_001",
            name = "PROTOCOLO_EVACUACION.txt",
            title = "Protocolo de evacuación (provisional)",
            category = "Documentos internos",
            date = "2026-04-10",
            path = "/",
            content = "1. Mantener la calma.\n2. Usar las salidas señalizadas.\n" +
                      "3. No bloquear las puertas de esclusa.\nDocumento de prueba sin valor narrativo."
        });
        files.Add(new VirtualFile
        {
            id = "document_it_001",
            name = "NOTA_TECNICA_SERVIDORES.txt",
            title = "Nota técnica de la sala de servidores",
            category = "Documentos internos",
            date = "2026-04-11",
            path = "/",
            content = "El acceso a la sala de servidores requiere la tarjeta " +
                      "de servidores y su lector específico. El lector de nivel 3 está habilitado."
        });
        files.Add(new VirtualFile
        {
            id = "record_medical_001",
            name = "INFORME_MEDICO_001.txt",
            title = "Informe médico preliminar",
            category = "Informes",
            date = "2026-04-13",
            path = "/",
            content = "Informe pendiente de validación.",
            isAvailable = false
        });

        return files;
    }

    private Sprite CreateSprite(Texture2D texture)
    {
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f), 100f);
        _runtimeAssets.Add(sprite);
        return sprite;
    }

    private Sprite CreateCardIcon()
    {
        Texture2D texture = new Texture2D(64, 64, TextureFormat.RGBA32, false)
        {
            name = "RuntimeCardIcon",
            filterMode = FilterMode.Bilinear
        };
        Color dark = new Color(0.07f, 0.1f, 0.12f, 1f);
        Color light = new Color(0.72f, 0.82f, 0.86f, 1f);
        Color accent = new Color(0.35f, 0.88f, 0.72f, 1f);
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                bool border = x < 5 || x > 58 || y < 9 || y > 54;
                bool stripe = y >= 16 && y <= 22 && x > 9 && x < 55;
                texture.SetPixel(x, y, border ? light : stripe ? accent : dark);
            }
        }
        texture.Apply();
        _runtimeAssets.Add(texture);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 64f);
        _runtimeAssets.Add(sprite);
        return sprite;
    }

    private Sprite CreateKeyIcon()
    {
        Texture2D texture = new Texture2D(64, 64, TextureFormat.RGBA32, false)
        {
            name = "RuntimeKeyIcon",
            filterMode = FilterMode.Bilinear
        };
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color bronze = new Color(0.82f, 0.62f, 0.24f, 1f);
        Color shadow = new Color(0.34f, 0.22f, 0.08f, 1f);
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
                texture.SetPixel(x, y, clear);
        }

        DrawCircle(texture, 20, 32, 12, shadow);
        DrawCircle(texture, 20, 32, 9, bronze);
        DrawCircle(texture, 20, 32, 4, clear);
        FillRect(texture, 29, 29, 58, 35, bronze);
        FillRect(texture, 48, 23, 54, 29, bronze);
        FillRect(texture, 41, 23, 46, 27, bronze);
        texture.Apply();
        _runtimeAssets.Add(texture);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 64f);
        _runtimeAssets.Add(sprite);
        return sprite;
    }

    private static void DrawCircle(Texture2D texture, int cx, int cy, int radius, Color color)
    {
        int r2 = radius * radius;
        for (int y = cy - radius; y <= cy + radius; y++)
        {
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                int dx = x - cx;
                int dy = y - cy;
                if (dx * dx + dy * dy <= r2)
                    texture.SetPixel(x, y, color);
            }
        }
    }

    private static void FillRect(Texture2D texture, int x0, int y0, int x1, int y1, Color color)
    {
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
                texture.SetPixel(x, y, color);
        }
    }
}
