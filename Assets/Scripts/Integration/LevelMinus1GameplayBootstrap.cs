using System.Collections.Generic;
using Bodycam.Gameplay;
using Bodycam.Player;
using OriginalEntity.Interaction;
using UnityEngine;

/// <summary>
/// Connects Level -1 (Sector B: Laboratories & Bio-Research) props to the unified
/// gameplay framework: InteractionScanner ('E'), Inventory, EquipmentController
/// (starting flashlight), GameplayHUD, PlayerHiding + HidingSpot on HidingCloset_Cap2,
/// Security Command / SecAirlock card readers unlocked by Keycard_CentralLab, and
/// Sector B SCADA ComputerTerminals.
/// </summary>
[DisallowMultipleComponent]
public sealed class LevelMinus1GameplayBootstrap : MonoBehaviour
{
    private const string SectorBCardId = "CARD_SECTOR_B_SECURITY";
    private const float ReaderUseDistance = 1.25f;
    private const float ReaderAimRadius = 0.4f;

    [Header("Items")]
    [SerializeField] private ItemDefinition flashlightItem;
    [SerializeField] private Texture2D securityCardFace;
    [SerializeField] private GameObject cardPickupPrefab;

    [Header("Audio")]
    [SerializeField] private AudioClip accessBeep;
    [SerializeField] private AudioClip accessDeniedClip;
    [SerializeField] private AudioClip doorOpenClip;
    [SerializeField] private AudioClip doorCloseClip;
    [SerializeField] private AudioClip doorLockedClip;
    [SerializeField] private AudioClip doorUnlockClip;

    private readonly List<Object> _runtimeAssets = new List<Object>();
    private Sprite _cardIcon;

    private void Awake()
    {
        EnsurePlayerSystems();

        if (GetComponent<PlayerInteractor>() is PlayerInteractor legacyInteractor)
            legacyInteractor.enabled = false; // InteractionScanner ('E') owns interaction.

        GameplayHUD hud = FindFirstObjectByType<GameplayHUD>();
        if (hud == null)
            hud = new GameObject("LevelMinus1_GameplayHUD").AddComponent<GameplayHUD>();
        hud.SetVitalsVisible(false);

        ConfigureIconsAndFlashlight();
        SetupDoorsAndReaders();
        SetupSecurityKeycard();
        SetupHidingCloset();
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
        if (GetComponent<PlayerHealth>() == null)
            gameObject.AddComponent<PlayerHealth>();
        if (GetComponent<PlayerStamina>() == null)
            gameObject.AddComponent<PlayerStamina>();
        if (GetComponent<FearSystem>() == null)
            gameObject.AddComponent<FearSystem>();
        if (GetComponent<EquipmentController>() == null)
            gameObject.AddComponent<EquipmentController>();
        if (GetComponent<PlayerHiding>() == null)
            gameObject.AddComponent<PlayerHiding>();
        if (GetComponent<InteractionScanner>() == null)
            gameObject.AddComponent<InteractionScanner>();

        Inventory inventory = GetComponent<Inventory>();
        if (inventory != null)
            inventory.Configure(24, false, 100f);

        PlayerContext context = GetComponent<PlayerContext>();
        if (context != null)
            context.Resolve();
    }

    private void ConfigureIconsAndFlashlight()
    {
        if (securityCardFace != null)
        {
            _cardIcon = Sprite.Create(securityCardFace,
                new Rect(0f, 0f, securityCardFace.width, securityCardFace.height),
                new Vector2(0.5f, 0.5f), 100f);
            _runtimeAssets.Add(_cardIcon);
        }

        Inventory inventory = GetComponent<Inventory>();
        if (flashlightItem != null)
        {
            flashlightItem.Configure(flashlightItem.ItemId,
                "Linterna",
                "Linterna portátil con batería. Pulsa F para encender/apagar.",
                ItemCategory.Device, 0, null, 0.6f, true, flashlightItem.EquippedPrefab);

            if (inventory != null && !inventory.Has(flashlightItem.ItemId))
                inventory.TryAdd(flashlightItem, silent: true);
        }
    }

    private void SetupDoorsAndReaders()
    {
        InteractableDoor[] doors = FindObjectsByType<InteractableDoor>(FindObjectsSortMode.None);
        for (int i = 0; i < doors.Length; i++)
            doors[i].ConfigureAudio(doorOpenClip, doorCloseClip, doorLockedClip, doorUnlockClip);

        // Lock Security Command and Security Airlock behind Sector B Security Card (found in Central Lab)
        InteractableDoor secMain = FindDoor("Door_Security_Main");
        if (secMain != null)
            secMain.ConfigureReaderOnly("Comando de Seguridad", 2, SectorBCardId);

        InteractableDoor secAirlock = FindDoor("Door_SecAirlock_W");
        if (secAirlock != null)
            secAirlock.ConfigureReaderOnly("Esclusa de Seguridad", 2, SectorBCardId);

        // Wire all 3 Level -1 readers
        WireReader("Reader_SecurityCmd", "Lector — Comando de Seguridad", secMain, 2, SectorBCardId);
        WireReader("Reader_SecAirlock", "Lector — Esclusa de Seguridad", secAirlock, 2, SectorBCardId);

        // Decon Airlock door stays accessible (unlocked) so West Wing & Central Lab are immediately reachable
        InteractableDoor deconSouth = FindDoor("Door_Decon_South");
        if (deconSouth != null)
        {
            deconSouth.ConfigureFree("Esclusa de Descontaminación");
            WireReader("Reader_DeconAirlock", "Lector — Descontaminación", deconSouth, 0, string.Empty);
        }
    }

    private void WireReader(string readerName, string label, InteractableDoor targetDoor, int level, string cardId)
    {
        if (targetDoor == null) return;
        GameObject reader = GameObject.Find(readerName);
        if (reader == null) return;

        if (reader.GetComponent<Collider>() == null)
        {
            BoxCollider box = reader.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.08f, 0f);
            box.size = new Vector3(0.4f, 0.5f, 0.25f);
            box.isTrigger = false;
        }

        AccessReaderController controller = reader.GetComponent<AccessReaderController>();
        if (controller == null)
            controller = reader.AddComponent<AccessReaderController>();

        controller.Configure(label, level, targetDoor, null, accessBeep, accessDeniedClip);
        controller.ConfigureCardId(cardId);
        controller.ConfigureUseRange(ReaderUseDistance, ReaderAimRadius);
    }

    private void SetupSecurityKeycard()
    {
        ItemDefinition cardDef = ScriptableObject.CreateInstance<ItemDefinition>();
        cardDef.name = SectorBCardId;
        cardDef.Configure(SectorBCardId,
            "Tarjeta de Seguridad — Sector B",
            "Credencial electrónica del Dr. Mercer. Desbloquea Comando de Seguridad y Esclusa del Sector B.",
            ItemCategory.Card, 2, _cardIcon, 0.2f);
        _runtimeAssets.Add(cardDef);

        GameObject target = GameObject.Find("Keycard_CentralLab");
        if (target == null && cardPickupPrefab != null)
            target = Instantiate(cardPickupPrefab, new Vector3(19.4f, 0.855f, 15.65f), Quaternion.Euler(0f, 35f, 0f));

        if (target == null) return;

        UniqueId uid = target.GetComponent<UniqueId>() ?? target.AddComponent<UniqueId>();
        uid.SetId("levelminus1_pickup_" + SectorBCardId);

        if (target.GetComponent<Collider>() == null)
        {
            BoxCollider box = target.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.04f, 0f);
            box.size = new Vector3(0.36f, 0.14f, 0.28f);
        }

        ItemPickup pickup = target.GetComponent<ItemPickup>() ?? target.AddComponent<ItemPickup>();
        pickup.Configure(cardDef, 1);
    }

    private void SetupHidingCloset()
    {
        GameObject closet = GameObject.Find("HidingCloset_Cap2");
        if (closet == null) return;

        UniqueId uid = closet.GetComponent<UniqueId>() ?? closet.AddComponent<UniqueId>();
        uid.SetId("levelminus1_hiding_closet_cap2");

        // Ensure an interaction trigger collider on root without blocking hollow interior
        HidingSpot spot = closet.GetComponent<HidingSpot>();
        if (spot == null)
            spot = closet.AddComponent<HidingSpot>();

        Transform hidePoint = closet.transform.Find("HidePoint");
        if (hidePoint == null)
        {
            var go = new GameObject("HidePoint");
            go.transform.SetParent(closet.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0.0f);
            go.transform.localRotation = Quaternion.identity;
            hidePoint = go.transform;
        }

        Transform cameraAnchor = closet.transform.Find("CameraAnchor");
        if (cameraAnchor == null)
        {
            var go = new GameObject("CameraAnchor");
            go.transform.SetParent(closet.transform, false);
            go.transform.localPosition = new Vector3(0f, 1.56f, 0.08f);
            go.transform.localRotation = Quaternion.identity;
            cameraAnchor = go.transform;
        }

        Transform exitPoint = closet.transform.Find("ExitPoint");
        if (exitPoint == null)
        {
            var go = new GameObject("ExitPoint");
            go.transform.SetParent(closet.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0.95f);
            go.transform.localRotation = Quaternion.identity;
            exitPoint = go.transform;
        }

        spot.Configure("hiding_closet_cap2", "Armario de seguridad", hidePoint, cameraAnchor, exitPoint, 0f, true);
    }

    private void SetupComputers()
    {
        VirtualFileSystem files = CreateSectorBFiles();
        GameObject[] all = FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            GameObject candidate = all[i];
            if (candidate == null || !candidate.name.StartsWith("PC_"))
                continue;

            UniqueId uid = candidate.GetComponent<UniqueId>() ?? candidate.AddComponent<UniqueId>();
            uid.SetId("levelminus1_terminal_" + candidate.name);

            if (candidate.GetComponent<Collider>() == null)
            {
                BoxCollider col = candidate.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.22f, 0f);
                col.size = new Vector3(0.9f, 0.55f, 0.64f);
            }

            ComputerTerminal terminal = candidate.GetComponent<ComputerTerminal>() ?? candidate.AddComponent<ComputerTerminal>();
            terminal.SetRequiresPower(false);
            terminal.ConfigureForLevel(candidate.name, files, false, null,
                candidate.name.Replace("PC_", "Terminal Sector B — "));
        }
    }

    private static VirtualFileSystem CreateSectorBFiles()
    {
        VirtualFileSystem files = new VirtualFileSystem();

        files.Add(new VirtualFile
        {
            id = "secb_entity01_log",
            name = "ENTITY_01_WATCHER.txt",
            title = "Expediente — ENTITY 01 (THE WATCHER)",
            category = "Bio-Investigación",
            date = "2026-11-04 03:12",
            path = "/",
            content = "A.R.C.H. SECTOR B // LABORATORIO CENTRAL\n" +
                      "Sujeto: ENTITY 01 — Respuesta neurocognitiva anómala a contacto visual directo.\n" +
                      "Nota del Dr. Daniel Mercer: 'Observa las cámaras antes de cruzar el corredor norte. No mires al fondo del pasillo.'"
        });
        files.Add(new VirtualFile
        {
            id = "secb_entity02_log",
            name = "ENTITY_02_CRAWLER.txt",
            title = "Expediente — ENTITY 02 (THE CRAWLER)",
            category = "Bio-Investigación",
            date = "2026-11-06 23:47",
            path = "/",
            content = "A.R.C.H. SECTOR B // CORREDOR DE LAVADO DE EMERGENCIA\n" +
                      "Brecha detectada en los ductos de ventilación superiores (zona 09B).\n" +
                      "Secreción viscosa registrada a lo largo de la rejilla. Evitar ruido cerca de ductos abiertos."
        });
        files.Add(new VirtualFile
        {
            id = "secb_security_lockdown",
            name = "SECTOR_C_LOCKDOWN.txt",
            title = "Estado de Compuerta Sub-Nivel -02 (Sector C)",
            category = "Seguridad",
            date = "2026-11-08 01:15",
            path = "/",
            content = "ESTADO: SELLADO POR PROTOCOLO DE CONTENCIÓN.\n" +
                      "Acceso a Comando de Seguridad y Esclusa Este requiere Tarjeta de Seguridad del Sector B.\n" +
                      "Último registro de tarjeta: Laboratorio Central de Pruebas (Mesa Norte)."
        });
        files.Add(new VirtualFile
        {
            id = "secb_coldroom_temp",
            name = "TELEMETRIA_CRIOGENICA.txt",
            title = "Telemetría Cámara Fría (-80.2 °C)",
            category = "Operaciones",
            date = "2026-11-08 02:04",
            path = "/",
            content = "CÁMARA 03F: -80.2 °C ESTABLE · TANQUES LN2: 74%.\n" +
                      "Suites BSL-3 Norte/Sur: presión negativa operativa. Ducha de descontaminación armada."
        });

        return files;
    }

    private static InteractableDoor FindDoor(string objectName)
    {
        GameObject target = GameObject.Find(objectName);
        return target != null ? target.GetComponent<InteractableDoor>() : null;
    }
}
