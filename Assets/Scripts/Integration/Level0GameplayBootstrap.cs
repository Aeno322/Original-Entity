using System.Collections.Generic;
using Bodycam.Gameplay;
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
    [Header("Items")]
    [SerializeField] private ItemDefinition securityKey;
    [SerializeField] private ItemDefinition securityCard;
    [SerializeField] private ItemDefinition flashlightItem;
    [SerializeField] private Texture2D securityCardFace;

    [Header("Audio")]
    [SerializeField] private AudioClip accessBeep;
    [SerializeField] private AudioClip accessDeniedClip;
    [SerializeField] private AudioClip doorOpenClip;
    [SerializeField] private AudioClip doorCloseClip;
    [SerializeField] private AudioClip doorLockedClip;
    [SerializeField] private AudioClip doorUnlockClip;

    private readonly List<Object> _runtimeAssets = new List<Object>();
    private Sprite _cardIcon;
    private Sprite _keyIcon;

    private void Awake()
    {
        EnsurePlayerSystems();

        if (GetComponent<PlayerInteractor>() is PlayerInteractor legacyInteractor)
            legacyInteractor.enabled = false; // InteractionScanner owns interaction now.

        if (FindFirstObjectByType<GameplayHUD>() == null)
            new GameObject("Level0_GameplayHUD").AddComponent<GameplayHUD>();

        ConfigureItemDefinitions();
        AddStartingFlashlight();
        SetupPickups();
        SetupDoors();
        SetupReaders();
        SetupComputers();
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

        // PlayerContext resolved its references in its own Awake, before the
        // remaining components existed, so refresh once the player is complete.
        PlayerContext context = GetComponent<PlayerContext>();
        if (context != null)
            context.Resolve();
    }

    private void ConfigureItemDefinitions()
    {
        if (securityCard != null)
        {
            _cardIcon = securityCardFace != null ? CreateSprite(securityCardFace) : CreateCardIcon();
            securityCard.Configure(securityCard.ItemId,
                "Tarjeta de acceso",
                "Credencial electrónica provisional. Nivel 2: abre lectores de nivel 1 y 2.",
                ItemCategory.Card, 2, _cardIcon, 0.2f);
        }

        if (securityKey != null)
        {
            _keyIcon = CreateKeyIcon();
            securityKey.Configure(securityKey.ItemId,
                "Llave de seguridad",
                "Llave física. Solo abre la puerta configurada para esta llave.",
                ItemCategory.Key, 0, _keyIcon, 0.2f);
        }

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

    private void SetupPickups()
    {
        ConfigurePickup("Keycard_Reception", securityCard, new Vector3(0.4f, 0.16f, 0.3f));
        ConfigurePickup("Key_Security", securityKey, new Vector3(0.42f, 0.18f, 0.28f));
    }

    private static void ConfigurePickup(string objectName, ItemDefinition definition, Vector3 colliderSize)
    {
        GameObject target = GameObject.Find(objectName);
        if (target == null || definition == null)
        {
            Debug.LogWarning("Level0GameplayBootstrap: pickup no encontrado -> " + objectName);
            return;
        }

        UniqueId uniqueId = target.GetComponent<UniqueId>();
        if (uniqueId == null)
            uniqueId = target.AddComponent<UniqueId>();
        uniqueId.SetId("level0_pickup_" + objectName);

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
        pickup.Configure(definition, 1);
    }

    private void SetupDoors()
    {
        // The three doors closest to the spawn point stay free and keyless.
        ConfigureFreeDoor("Door_Airlock_Entry", "Puerta de esclusa");
        ConfigureFreeDoor("Door_Lobby_DoubleS", "Puerta doble sur");
        ConfigureFreeDoor("Door_Lobby_DoubleN", "Puerta doble norte");

        // Physical key door: only the security key opens it.
        InteractableDoor serverDoor = FindDoor("Door_IT_ServerRoom");
        if (serverDoor != null && securityKey != null)
            serverDoor.ConfigureKey("Sala de servidores", securityKey.ItemId);

        // Electronic card doors, configured by minimum authorization level.
        ConfigureCardDoor("Door_Utility_HVAC", "Sala técnica", 1);
        ConfigureCardDoor("Door_CentralStair", "Escalera central", 2);

        InteractableDoor[] doors = FindObjectsByType<InteractableDoor>(FindObjectsSortMode.None);
        for (int i = 0; i < doors.Length; i++)
            doors[i].ConfigureAudio(doorOpenClip, doorCloseClip, doorLockedClip, doorUnlockClip);
    }

    private static void ConfigureFreeDoor(string objectName, string label)
    {
        InteractableDoor door = FindDoor(objectName);
        if (door != null)
            door.ConfigureFree(label);
    }

    private static void ConfigureCardDoor(string objectName, string label, int level)
    {
        InteractableDoor door = FindDoor(objectName);
        if (door != null)
            door.ConfigureCard(label, level);
    }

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

    private void SetupReaders()
    {
        ConfigureReader("Reader_UtilityDoor", "Lector de sala técnica", 1,
            "Door_Utility_HVAC", null);
        ConfigureReader("Reader_MainElevator", "Lector de escalera central", 2,
            "Door_CentralStair", null);
        // This reader belongs to the key-only server room. It is functional but
        // deliberately refuses the level-2 card, leaving the physical key as the
        // authorized credential for that door.
        ConfigureReader("Reader_ITRoom", "Lector de servidores", 3,
            "Door_IT_ServerRoom", null);
    }

    private void ConfigureReader(string readerName, string label, int level,
        string doorName, string additionalItemId)
    {
        GameObject reader = GameObject.Find(readerName);
        InteractableDoor door = FindDoor(doorName);
        if (reader == null || door == null)
            return;

        if (reader.GetComponent<Collider>() == null)
        {
            BoxCollider collider = reader.AddComponent<BoxCollider>();
            collider.center = Vector3.zero;
            collider.size = new Vector3(0.34f, 0.44f, 0.14f);
        }

        AccessReaderController controller = reader.GetComponent<AccessReaderController>();
        if (controller == null)
            controller = reader.AddComponent<AccessReaderController>();
        controller.Configure(label, level, door, additionalItemId, accessBeep, accessDeniedClip);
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

            // The level has no PowerManager wired; each station is self-powered.
            terminal.SetRequiresPower(false);
            terminal.ConfigureForLevel(candidate.name, files, false, null,
                candidate.name.Replace("PC_", "Terminal "));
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
            content = "CONTENIDO PROVISIONAL.\nSe han detectado inconsistencias en los turnos de recepción. " +
                      "Este texto es un marcador de posición y no forma parte de la narrativa final."
        });
        files.Add(new VirtualFile
        {
            id = "record_security_001",
            name = "PARTE_SEGURIDAD_001.txt",
            title = "Parte de seguridad del turno",
            category = "Seguridad",
            date = "2026-04-12 22:05",
            path = "/",
            content = "CONTENIDO PROVISIONAL.\nSin incidencias relevantes. Accesos de tarjeta registrados " +
                      "en el lector principal. Texto de prueba."
        });
        files.Add(new VirtualFile
        {
            id = "log_access_001",
            name = "LOG_ACCESOS_001.txt",
            title = "Registro de accesos electrónicos",
            category = "Seguridad",
            date = "2026-04-13 01:44",
            path = "/",
            content = "CONTENIDO PROVISIONAL.\n01:02  Tarjeta nivel 1  Lector sala técnica  OK\n" +
                      "01:17  Tarjeta nivel 1  Lector escalera      OK\n" +
                      "01:40  Credencial desconocida  Servidores   DENEGADO"
        });
        files.Add(new VirtualFile
        {
            id = "document_protocol_001",
            name = "PROTOCOLO_EVACUACION.txt",
            title = "Protocolo de evacuación (provisional)",
            category = "Documentos internos",
            date = "2026-04-10",
            path = "/",
            content = "CONTENIDO PROVISIONAL.\n1. Mantener la calma.\n2. Usar las salidas señalizadas.\n" +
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
            content = "CONTENIDO PROVISIONAL.\nEl acceso físico requiere la llave de seguridad. " +
                      "Los lectores electrónicos de nivel 3 no están habilitados en este turno."
        });
        files.Add(new VirtualFile
        {
            id = "record_medical_001",
            name = "INFORME_MEDICO_001.txt",
            title = "Informe médico preliminar",
            category = "Informes",
            date = "2026-04-13",
            path = "/",
            content = "CONTENIDO PROVISIONAL.\nInforme pendiente de validación. Texto de ejemplo.",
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
