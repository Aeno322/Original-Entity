using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Bodycam.Gameplay;
using Bodycam.Player;
using OriginalEntity.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Read-only QA audit & first-person screenshot capture tool for Original Entity (Phase 1).
/// Never modifies or saves scenes, prefabs, JSONs, or gameplay scripts.
/// Batchmode entry point: -executeMethod SwarmAuditTools.RunFullAudit
/// </summary>
public static class SwarmAuditTools
{
    private static string _capturesDir = "/Users/arielcortes/Original-Entity/Docs/Swarm_Capturas/antes";
    private static string _problemCapturesDir = "/Users/arielcortes/Original-Entity/Docs/Swarm_Capturas/antes/problemas";
    private static string _compareDoorsDir = "";
    private static string _rawReportPath = "/Users/arielcortes/.gemini/antigravity/brain/4cfd7b9c-fa36-4981-8b8a-1d42af020fae/scratch/audit_raw_data.txt";
    private static bool _isPhase5 = false;
    private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";

    private static readonly HashSet<string> Phase1ProblemDoors = new HashSet<string>
    {
        "Door_Airlock_Entry", "Door_CentralStair", "Door_IT_ServerRoom",
        "Door_Stall_Men", "Door_Stall_Women_1", "Door_Stall_Women_2",
        "Door_BSL3_Mid", "Door_BSL3_South", "Door_Centrifuge_N",
        "Door_Locker", "Door_SecAirlock_W", "Door_Synthesis_W",
        "Door_CentralLab_SW", "Door_CentralLab_SE", "Door_Security_Main",
        "LAB_Door_Archive", "LAB_Door_Plain"
    };

    private static readonly string[] TargetScenes =
    {
        "Assets/Scenes/Nivel0_Administracion.unity",
        "Assets/Scenes/Nivel-1_Laboratorios.unity",
        "Assets/Scenes/Gameplay_Test.unity",
        "Assets/Scenes/BodycamTest.unity"
    };

    // Player dimensions (loaded from Player.prefab with defaults matching prefab)
    private static float _playerRadius = 0.30f;
    private static float _playerSkin = 0.02f;
    private static float _playerEffectiveRadius = 0.32f;
    private static float _playerStandHeight = 1.80f;
    private static float _playerCrouchHeight = 1.15f;
    private static float _playerStandEyeY = 1.62f;
    private static float _playerCrouchEyeY = 0.96f;
    private static float _playerStepOffset = 0.30f;
    private static float _playerSlopeLimit = 45f;
    private static float _playerFov = 68f;

    private struct CameraShot
    {
        public string FileName;
        public Vector3 Pos;
        public Vector3 LookAt;
        public float Fov;

        public CameraShot(string fileName, Vector3 pos, Vector3 lookAt, float fov = 68f)
        {
            FileName = fileName;
            Pos = pos;
            LookAt = lookAt;
            Fov = fov;
        }
    }

    private sealed class DoorRuntimeInfo
    {
        public string SceneName;
        public string Name;
        public string DoorKind; // InteractableDoor, HingeDoor, SlidingDoor
        public Transform PivotTransform;
        public GameObject RootObject;
        public Collider[] DoorColliders;
        public Quaternion ClosedLocalRotation;
        public Vector3 ClosedLocalPosition;
        public float InitialAngle;
        public float OpenAngle;
        public float SwingDir;
        public bool IsLocked;
        public bool IsOpenInitially;
        public bool IsSliding;
        public Vector3 SlideAxisLocal;
        public float SlideDistance;
        public Transform MovingTransform;
        public Bounds ClosedWorldBounds;
        public Vector3 PivotWorldPos;
        public Vector3 LeafDirWorld;    // unit dir from pivot toward latch edge (closed)
        public Vector3 DoorNormalWorld; // unit normal perpendicular to closed leaf
        public float LeafWidth;
        public float LeafHeight;
        public float LeafThickness;
        public Vector3 OpeningCenterWorld;
        public Vector3 SwingSideNormal; // side the door swings INTO when opening
        public bool HasIssue;
        public List<string> Issues = new List<string>();
        public List<string> Notes = new List<string>();
    }

    [MenuItem("Tools/Original Entity/Run Swarm Phase 1 QA Audit")]
    public static void RunFullAudit()
    {
        _capturesDir = "/Users/arielcortes/Original-Entity/Docs/Swarm_Capturas/antes";
        _problemCapturesDir = "/Users/arielcortes/Original-Entity/Docs/Swarm_Capturas/antes/problemas";
        _compareDoorsDir = "";
        _rawReportPath = "/Users/arielcortes/.gemini/antigravity/brain/4cfd7b9c-fa36-4981-8b8a-1d42af020fae/scratch/audit_raw_data.txt";
        _isPhase5 = false;
        RunAuditInternal("PHASE 1 QA GEOMETRIC, PHYSICS & NAVIGATION AUDIT");
    }

    [MenuItem("Tools/Original Entity/Run Swarm Phase 5 QA Re-Validation")]
    public static void RunPhase5Audit()
    {
        _capturesDir = "/Users/arielcortes/Original-Entity/Docs/Swarm_Capturas/despues";
        _problemCapturesDir = "/Users/arielcortes/Original-Entity/Docs/Swarm_Capturas/despues/problemas";
        _compareDoorsDir = "/Users/arielcortes/Original-Entity/Docs/Swarm_Capturas/despues/comparativa_puertas";
        _rawReportPath = "/Users/arielcortes/.gemini/antigravity/brain/4cfd7b9c-fa36-4981-8b8a-1d42af020fae/scratch/audit_phase5_data.txt";
        _isPhase5 = true;
        RunAuditInternal("PHASE 5 QA INDEPENDENT RE-VALIDATION AUDIT (DESPUES)");
    }

    private static void RunAuditInternal(string headerTitle)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        Directory.CreateDirectory(_capturesDir);
        Directory.CreateDirectory(_problemCapturesDir);
        if (!string.IsNullOrEmpty(_compareDoorsDir))
            Directory.CreateDirectory(_compareDoorsDir);
        Directory.CreateDirectory(Path.GetDirectoryName(_rawReportPath));

        var sb = new StringBuilder(128 * 1024);
        sb.AppendLine("======================================================================");
        sb.AppendLine("ORIGINAL ENTITY — " + headerTitle);
        sb.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("======================================================================");

        LoadPlayerDimensions(sb);

        foreach (string scenePath in TargetScenes)
        {
            if (!File.Exists(scenePath))
            {
                sb.AppendLine($"\n[ERROR] Missing scene: {scenePath}");
                continue;
            }

            try
            {
                AuditScene(scenePath, sb);
            }
            catch (Exception ex)
            {
                sb.AppendLine($"\n[EXCEPTION] Auditing {scenePath}: {ex}");
                Debug.LogError($"[SwarmAudit] Exception in {scenePath}: {ex}");
            }
        }

        File.WriteAllText(_rawReportPath, sb.ToString());
        Debug.Log($"[SwarmAudit] Complete. Raw report written to {_rawReportPath}");
    }

    private static void LoadPlayerDimensions(StringBuilder sb)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        sb.AppendLine("\n--- PLAYER PREFAB DIMENSIONS ---");
        if (prefab == null)
        {
            sb.AppendLine("[WARN] Player.prefab not found, using fallback values.");
            return;
        }

        var cc = prefab.GetComponent<CharacterController>();
        if (cc != null)
        {
            _playerRadius = cc.radius;
            _playerSkin = cc.skinWidth;
            _playerEffectiveRadius = cc.radius + cc.skinWidth;
            _playerStandHeight = cc.height;
            _playerStepOffset = cc.stepOffset;
            _playerSlopeLimit = cc.slopeLimit;
        }

        var crouch = prefab.GetComponent<PlayerCrouch>();
        if (crouch != null)
        {
            var so = new SerializedObject(crouch);
            _playerStandHeight = GetFloat(so, "standHeight", _playerStandHeight);
            _playerCrouchHeight = GetFloat(so, "crouchHeight", _playerCrouchHeight);
            _playerStandEyeY = GetFloat(so, "standCameraHeight", _playerStandEyeY);
            _playerCrouchEyeY = GetFloat(so, "crouchCameraHeight", _playerCrouchEyeY);
        }

        var cam = prefab.GetComponentInChildren<Camera>(true);
        if (cam != null)
            _playerFov = cam.fieldOfView;

        sb.AppendLine($"Radius={_playerRadius:F3}m, SkinWidth={_playerSkin:F3}m, EffectiveRadius={_playerEffectiveRadius:F3}m (EffectiveDiameter={_playerEffectiveRadius * 2f:F3}m)");
        sb.AppendLine($"StandHeight={_playerStandHeight:F3}m (EyeY={_playerStandEyeY:F3}m), CrouchHeight={_playerCrouchHeight:F3}m (EyeY={_playerCrouchEyeY:F3}m)");
        sb.AppendLine($"StepOffset={_playerStepOffset:F3}m, SlopeLimit={_playerSlopeLimit:F1} deg, CameraFOV={_playerFov:F1} deg");
    }

    private static void AuditScene(string scenePath, StringBuilder sb)
    {
        string sceneName = Path.GetFileNameWithoutExtension(scenePath);
        sb.AppendLine("\n######################################################################");
        sb.AppendLine($"SCENE: {sceneName} ({scenePath})");
        sb.AppendLine("######################################################################");

        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();

        // 1. Player & interaction system check in scene
        GameObject playerObj = AuditPlayerInScene(sceneName, sb);
        DisablePlayerCollidersTemporarily(playerObj, out List<Collider> disabledPlayerCols);

        // 2. Capture planned first-person screenshots (in initial scene state!)
        CaptureSceneScreenshots(sceneName, sb);

        // 3. Collect and audit all doors
        List<DoorRuntimeInfo> doors = CollectDoors(sceneName);
        sb.AppendLine($"\n--- DOORS FOUND: {doors.Count} ---");
        foreach (var d in doors)
        {
            AuditSingleDoor(d, doors, sb);
        }

        // Capture close-ups of any problematic doors!
        CaptureProblemDoorScreenshots(sceneName, doors, sb);

        // 4. Readers, Access items, and Bootstrap positions
        AuditReadersAndInteractables(sceneName, doors, sb);

        // 5. FloorTransitionTriggers & FloorSpawnPoints
        AuditFloorTransitions(sceneName, sb);

        // 6. Stairwell vertical profiles (Level 0 & Level -1)
        if (sceneName == "Nivel0_Administracion")
        {
            AuditStairwellProfile(sb, "Level0 CentralStairwell (Down Flight X=19.45)", 19.45f, 17.2f, 10.6f, -0.25f, 0.0f);
            AuditStairwellProfile(sb, "Level0 CentralStairwell (Center X=19.80)", 19.80f, 17.2f, 10.6f, -0.25f, 0.0f);
            AuditStairwellProfile(sb, "Level0 CentralStairwell (Right X=20.20)", 20.20f, 17.2f, 10.6f, -0.25f, 0.0f);
            AuditLevel0SpecialPassages(sb);
        }
        else if (sceneName == "Nivel-1_Laboratorios")
        {
            AuditStairwellProfile(sb, "LevelMinus1 CentralStairwell (Up Flight X=22.10)", 22.10f, 18.6f, 23.6f, 0.25f, 0.0f);
        }

        // 7. Special obstacle checks (ramps, crouch gaps, steps)
        if (sceneName == "Gameplay_Test" || sceneName == "BodycamTest")
            AuditTestSceneObstacles(sceneName, sb);

        // 8. Prop Collider vs Visual Mesh Audit + Floating/Clipping Props
        AuditPropsAndColliders(sceneName, doors, sb);

        // 8b. Phase 5 extra checks: Corridors, HidingCloset, URP Volume & ReflectionProbes
        if (_isPhase5)
        {
            AuditCorridorsAndPhase5Extras(sceneName, sb);
        }

        // 9. Whole-map Walkability & Room Reachability BFS (with all doors opened)
        AuditMapWalkabilityAndBFS(sceneName, playerObj, doors, sb);

        // Restore player colliders (never saving scene anyway)
        foreach (var c in disabledPlayerCols)
            if (c != null) c.enabled = true;
    }

    private static GameObject AuditPlayerInScene(string sceneName, StringBuilder sb)
    {
        var cc = UnityEngine.Object.FindFirstObjectByType<CharacterController>();
        GameObject playerObj = cc != null ? cc.gameObject : GameObject.Find("Player");

        sb.AppendLine("\n--- PLAYER & INTERACTION CONFIG IN SCENE ---");
        if (playerObj == null)
        {
            sb.AppendLine("[CRITICAL] No Player object found in scene!");
            return null;
        }

        Vector3 pos = playerObj.transform.position;
        Vector3 rot = playerObj.transform.eulerAngles;
        sb.AppendLine($"Player='{playerObj.name}' Pos=({pos.x:F2}, {pos.y:F2}, {pos.z:F2}) RotY={rot.y:F1}");

        var interactor = playerObj.GetComponent<PlayerInteractor>();
        var scanner = playerObj.GetComponent<InteractionScanner>();
        var bootstrap = playerObj.GetComponent<Level0GameplayBootstrap>();
        var bootstrapL1 = playerObj.GetComponent<LevelMinus1GameplayBootstrap>();
        var inventory = playerObj.GetComponent<Inventory>();
        var equipment = playerObj.GetComponent<EquipmentController>();

        sb.AppendLine($"Components: PlayerInteractor={(interactor != null ? (interactor.enabled ? "ENABLED" : "disabled") : "NONE")}, " +
                      $"InteractionScanner={(scanner != null ? (scanner.enabled ? "ENABLED" : "disabled") : "NONE")}, " +
                      $"Level0GameplayBootstrap={(bootstrap != null ? "PRESENT" : "NONE")}, " +
                      $"LevelMinus1GameplayBootstrap={(bootstrapL1 != null ? "PRESENT" : "NONE")}, " +
                      $"Inventory={(inventory != null ? "PRESENT" : "NONE")}, " +
                      $"Equipment={(equipment != null ? "PRESENT" : "NONE")}");

        if (interactor != null)
        {
            var so = new SerializedObject(interactor);
            sb.AppendLine($"  PlayerInteractor.reachDistance = {GetFloat(so, "reachDistance", 2.65f):F2}m (hardcoded key: F)");
        }
        if (scanner != null)
        {
            var so = new SerializedObject(scanner);
            sb.AppendLine($"  InteractionScanner.maxDistance = {GetFloat(so, "maxDistance", 2.6f):F2}m (InputAction Interact: E)");
        }
        if (bootstrap != null)
        {
            var so = new SerializedObject(bootstrap);
            bool unlockAll = GetBool(so, "unlockAllDoors", false);
            sb.AppendLine($"  Level0GameplayBootstrap.unlockAllDoors = {unlockAll}");
            if (unlockAll)
                sb.AppendLine("  [ISSUE] Level0GameplayBootstrap.unlockAllDoors is TRUE -> bypasses all keys/cards/readers!");
        }

        // Check if Player spawn capsule is clear
        bool spawnClear = CheckCapsuleClear(pos, _playerEffectiveRadius, _playerStandHeight, out Collider[] spawnHits, playerObj.transform);
        bool groundBelow = Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out RaycastHit gHit, 3.0f, ~0, QueryTriggerInteraction.Ignore);
        sb.AppendLine($"  Spawn standing clear={spawnClear}, groundBelow={groundBelow} (groundY={(groundBelow ? gHit.point.y.ToString("F3") : "NONE")}, collider={(groundBelow ? gHit.collider.name : "NONE")})");
        if (!spawnClear)
            sb.AppendLine($"  [CRITICAL] Player spawns overlapping: {FormatColliders(spawnHits)}");

        return playerObj;
    }

    private static List<DoorRuntimeInfo> CollectDoors(string sceneName)
    {
        var list = new List<DoorRuntimeInfo>();

        var interactableDoors = UnityEngine.Object.FindObjectsByType<InteractableDoor>(FindObjectsSortMode.None)
            .OrderBy(d => d.name, StringComparer.Ordinal).ToArray();
        foreach (var d in interactableDoors)
        {
            var so = new SerializedObject(d);
            float openAngle = GetFloat(so, "openAngle", 92f);
            float swingDir = GetFloat(so, "swingDirection", 1f);
            float initialAngle = GetFloat(so, "initialAngle", 0f);
            bool isLocked = GetBool(so, "isLocked", false);
            bool isOpen = GetBool(so, "isOpen", false);

            var info = new DoorRuntimeInfo
            {
                SceneName = sceneName,
                Name = d.name,
                DoorKind = "InteractableDoor",
                PivotTransform = d.transform,
                RootObject = d.gameObject,
                DoorColliders = d.GetComponentsInChildren<Collider>(true),
                InitialAngle = initialAngle,
                OpenAngle = openAngle,
                SwingDir = swingDir >= 0f ? 1f : -1f,
                IsLocked = isLocked,
                IsOpenInitially = isOpen,
                IsSliding = false,
                MovingTransform = d.transform
            };

            // Recover exact closed local rotation (same formula as InteractableDoor.Awake)
            info.ClosedLocalRotation = d.transform.localRotation * Quaternion.Inverse(Quaternion.Euler(0f, initialAngle, 0f));
            info.ClosedLocalPosition = d.transform.localPosition;
            ComputeClosedGeometry(info);
            list.Add(info);
        }

        var hingeDoors = UnityEngine.Object.FindObjectsByType<HingeDoor>(FindObjectsSortMode.None)
            .OrderBy(d => d.name, StringComparer.Ordinal).ToArray();
        foreach (var h in hingeDoors)
        {
            var so = new SerializedObject(h);
            Transform pivot = GetObjRef<Transform>(so, "hingePivot") ?? h.transform;
            float openAngle = GetFloat(so, "openAngle", 92f);
            bool invert = GetBool(so, "invertDirection", false);
            bool startsOpen = GetBool(so, "startsOpen", false);
            bool startsLocked = GetBool(so, "startsLocked", false);
            bool partial = GetBool(so, "openPartially", false);
            float partialFrac = GetFloat(so, "partialOpenFraction", 0.45f);

            var info = new DoorRuntimeInfo
            {
                SceneName = sceneName,
                Name = h.name,
                DoorKind = "HingeDoor",
                PivotTransform = pivot,
                RootObject = h.gameObject,
                DoorColliders = h.GetComponentsInChildren<Collider>(true),
                InitialAngle = startsOpen ? openAngle * (invert ? -1f : 1f) : 0f,
                OpenAngle = openAngle * (partial ? partialFrac : 1f),
                SwingDir = invert ? -1f : 1f,
                IsLocked = startsLocked,
                IsOpenInitially = startsOpen,
                IsSliding = false,
                MovingTransform = pivot,
                ClosedLocalRotation = pivot.localRotation,
                ClosedLocalPosition = pivot.localPosition
            };
            ComputeClosedGeometry(info);
            list.Add(info);
        }

        var slidingDoors = UnityEngine.Object.FindObjectsByType<SlidingDoor>(FindObjectsSortMode.None)
            .OrderBy(d => d.name, StringComparer.Ordinal).ToArray();
        foreach (var s in slidingDoors)
        {
            var so = new SerializedObject(s);
            Transform part = GetObjRef<Transform>(so, "movingPart") ?? s.transform;
            Vector3 axis = GetVec3(so, "localAxis", Vector3.right);
            float dist = GetFloat(so, "slideDistance", 1.4f);
            bool invert = GetBool(so, "invertDirection", false);
            bool startsOpen = GetBool(so, "startsOpen", false);
            bool startsLocked = GetBool(so, "startsLocked", false);

            var info = new DoorRuntimeInfo
            {
                SceneName = sceneName,
                Name = s.name,
                DoorKind = "SlidingDoor",
                PivotTransform = s.transform,
                RootObject = s.gameObject,
                DoorColliders = s.GetComponentsInChildren<Collider>(true),
                InitialAngle = 0f,
                OpenAngle = 0f,
                SwingDir = invert ? -1f : 1f,
                IsLocked = startsLocked,
                IsOpenInitially = startsOpen,
                IsSliding = true,
                SlideAxisLocal = (axis.sqrMagnitude > 0.001f ? axis.normalized : Vector3.right) * (invert ? -1f : 1f),
                SlideDistance = dist,
                MovingTransform = part,
                ClosedLocalRotation = part.localRotation,
                ClosedLocalPosition = part.localPosition
            };
            ComputeClosedGeometry(info);
            list.Add(info);
        }

        return list;
    }

    private static void ComputeClosedGeometry(DoorRuntimeInfo d)
    {
        Quaternion origRot = d.MovingTransform.localRotation;
        Vector3 origPos = d.MovingTransform.localPosition;

        // Place at closed pose
        if (d.IsSliding)
            d.MovingTransform.localPosition = d.ClosedLocalPosition;
        else
            d.MovingTransform.localRotation = d.ClosedLocalRotation;
        Physics.SyncTransforms();

        d.PivotWorldPos = d.PivotTransform.position;

        // Compute world bounds of all renderers/colliders on door when closed
        Bounds wb = new Bounds(d.PivotWorldPos, Vector3.zero);
        bool init = false;
        foreach (var r in d.RootObject.GetComponentsInChildren<Renderer>(true))
        {
            if (!init) { wb = r.bounds; init = true; }
            else wb.Encapsulate(r.bounds);
        }
        if (!init)
        {
            foreach (var c in d.DoorColliders)
            {
                if (!init) { wb = c.bounds; init = true; }
                else wb.Encapsulate(c.bounds);
            }
        }
        d.ClosedWorldBounds = wb;

        // Determine leaf direction in XZ plane (pivot -> center of closed bounds)
        Vector3 toCenter = wb.center - d.PivotWorldPos;
        toCenter.y = 0f;
        if (toCenter.sqrMagnitude > 0.0001f)
            d.LeafDirWorld = toCenter.normalized;
        else
            d.LeafDirWorld = -d.PivotTransform.right;

        // Door normal perpendicular to leaf in XZ plane
        d.DoorNormalWorld = Vector3.Cross(Vector3.up, d.LeafDirWorld).normalized;

        // Compute leaf width, height, thickness in leaf local frame
        Vector3 leafAxis = d.LeafDirWorld;
        Vector3 normalAxis = d.DoorNormalWorld;
        // Project collider extents along leafAxis and normalAxis
        BoxCollider primaryBox = d.DoorColliders.OfType<BoxCollider>().FirstOrDefault();
        if (primaryBox != null)
        {
            Vector3 scaledSize = Vector3.Scale(primaryBox.size, primaryBox.transform.lossyScale);
            scaledSize = new Vector3(Mathf.Abs(scaledSize.x), Mathf.Abs(scaledSize.y), Mathf.Abs(scaledSize.z));
            // Align with local X/Z
            d.LeafWidth = Mathf.Max(scaledSize.x, scaledSize.z);
            d.LeafThickness = Mathf.Min(scaledSize.x, scaledSize.z);
            d.LeafHeight = scaledSize.y;
        }
        else
        {
            d.LeafWidth = Mathf.Max(wb.size.x, wb.size.z);
            d.LeafThickness = Mathf.Min(wb.size.x, wb.size.z);
            d.LeafHeight = wb.size.y;
        }

        d.OpeningCenterWorld = new Vector3(wb.center.x, d.PivotWorldPos.y, wb.center.z);

        // Compute actual SwingSideNormal by rotating LeafDirWorld by openAngle * swingDir around +Y!
        if (!d.IsSliding)
        {
            Vector3 openLeafDir = Quaternion.Euler(0f, 90f * d.SwingDir, 0f) * d.LeafDirWorld;
            openLeafDir.y = 0f;
            d.SwingSideNormal = openLeafDir.normalized;
        }
        else
        {
            d.SwingSideNormal = d.DoorNormalWorld;
        }

        // Restore original pose
        d.MovingTransform.localRotation = origRot;
        d.MovingTransform.localPosition = origPos;
        Physics.SyncTransforms();
    }

    private static void AuditSingleDoor(DoorRuntimeInfo d, List<DoorRuntimeInfo> allDoors, StringBuilder sb)
    {
        Quaternion origRot = d.MovingTransform.localRotation;
        Vector3 origPos = d.MovingTransform.localPosition;

        // --- A. Measure doorway frame clear width & lintel height (door colliders temporarily disabled) ---
        SetCollidersEnabled(d.DoorColliders, false);
        Physics.SyncTransforms();

        Vector3 probeCenter = d.OpeningCenterWorld + Vector3.up * 1.0f;
        float distNeg = RayDist(probeCenter, -d.LeafDirWorld, 2.5f, out string hitNegName);
        float distPos = RayDist(probeCenter, d.LeafDirWorld, 2.5f, out string hitPosName);
        float clearFrameWidth = distNeg + distPos;

        // Also check at low height (0.35m) and head height (1.75m)
        float lowNeg = RayDist(d.OpeningCenterWorld + Vector3.up * 0.35f, -d.LeafDirWorld, 2.5f, out string lowHitNeg);
        float lowPos = RayDist(d.OpeningCenterWorld + Vector3.up * 0.35f, d.LeafDirWorld, 2.5f, out string lowHitPos);
        float clearWidthLow = lowNeg + lowPos;

        float headNeg = RayDist(d.OpeningCenterWorld + Vector3.up * 1.75f, -d.LeafDirWorld, 2.5f, out string headHitNeg);
        float headPos = RayDist(d.OpeningCenterWorld + Vector3.up * 1.75f, d.LeafDirWorld, 2.5f, out string headHitPos);
        float clearWidthHead = headNeg + headPos;

        float lintelHeight = RayDist(d.OpeningCenterWorld + Vector3.up * 0.1f, Vector3.up, 4.0f, out string lintelHit) + 0.1f;
        bool hasFloorAtThreshold = Physics.Raycast(d.OpeningCenterWorld + Vector3.up * 0.5f, Vector3.down, out RaycastHit floorHit, 2.0f, ~0, QueryTriggerInteraction.Ignore);
        float thresholdFloorY = hasFloorAtThreshold ? floorHit.point.y : float.NaN;

        // Check pivot alignment with wall jamb (is hinge anchored to a wall jamb, or floating in mid-opening?!)
        // Cast from pivot slightly away from leaf (-LeafDirWorld) at y=1.0
        float hingeToJambDist = RayDist(d.PivotWorldPos + Vector3.up * 1.0f, -d.LeafDirWorld, 1.5f, out string jambHitName);
        // Also check perpendicular clearance on pivot
        float pivotToWallPerpPos = RayDist(d.PivotWorldPos + Vector3.up * 1.0f, d.SwingSideNormal, 1.5f, out _);
        float pivotToWallPerpNeg = RayDist(d.PivotWorldPos + Vector3.up * 1.0f, -d.SwingSideNormal, 1.5f, out _);

        SetCollidersEnabled(d.DoorColliders, true);
        Physics.SyncTransforms();

        // --- B. Test Swing Arc Collision (Configured direction AND Opposite direction) ---
        float maxFreeAngleCfg = d.OpenAngle;
        float firstHitAngleCfg = -1f;
        var hitObjectsCfg = new HashSet<string>();

        float maxFreeAngleOpp = d.OpenAngle;
        float firstHitAngleOpp = -1f;
        var hitObjectsOpp = new HashSet<string>();

        if (!d.IsSliding)
        {
            SweepHingeArc(d, d.SwingDir, out firstHitAngleCfg, out maxFreeAngleCfg, hitObjectsCfg);
            SweepHingeArc(d, -d.SwingDir, out firstHitAngleOpp, out maxFreeAngleOpp, hitObjectsOpp);
        }
        else
        {
            SweepSlidingDoor(d, out firstHitAngleCfg, hitObjectsCfg);
        }

        // --- C. Test Space on Swing Side vs Opposite Side (Corridor/Corner Trap Detection) ---
        int freeCellsSwingSide = SampleSideFreeSpace(d.OpeningCenterWorld, d.SwingSideNormal, d.LeafDirWorld, d.DoorColliders, out float freeDepthSwing);
        int freeCellsOppSide = SampleSideFreeSpace(d.OpeningCenterWorld, -d.SwingSideNormal, d.LeafDirWorld, d.DoorColliders, out float freeDepthOpp);

        // --- D. Test Player Passage with Door FULLY OPEN (Standing & Crouched) ---
        if (d.IsSliding)
            d.MovingTransform.localPosition = d.ClosedLocalPosition + d.SlideAxisLocal * d.SlideDistance;
        else
            d.MovingTransform.localRotation = d.ClosedLocalRotation * Quaternion.Euler(0f, d.OpenAngle * d.SwingDir, 0f);
        Physics.SyncTransforms();

        bool passThresholdStand = TestDoorPassageRange(d, _playerEffectiveRadius, _playerStandHeight, -0.55f, 0.55f, out string blockThreshStand, out float bestLatThresh);
        bool passStandOpen = TestDoorPassageRange(d, _playerEffectiveRadius, _playerStandHeight, -1.10f, 1.10f, out string blockStandOpen, out float bestLatOffsetStand);
        bool passCrouchOpen = TestDoorPassageRange(d, _playerEffectiveRadius, _playerCrouchHeight, -1.10f, 1.10f, out string blockCrouchOpen, out float bestLatOffsetCrouch);
        bool passRawStandOpen = TestDoorPassageRange(d, _playerRadius, _playerStandHeight, -1.10f, 1.10f, out _, out _);

        // Estimate remaining clear opening width while door is OPEN (between open leaf inner face and opposite jamb)
        float openClearWidth = EstimateOpenClearWidth(d);

        // Check if door blocks passage at its INITIAL pose (when ajar > 0)
        bool passInitial = false;
        if (Mathf.Abs(d.InitialAngle) > 1f && !d.IsSliding)
        {
            d.MovingTransform.localRotation = origRot;
            Physics.SyncTransforms();
            passInitial = TestDoorPassage(d, _playerEffectiveRadius, _playerStandHeight, out _, out _);
        }

        // --- E. Test Interaction Raycast from BOTH sides (Closed & Open) ---
        // Closed state raycast
        if (d.IsSliding)
            d.MovingTransform.localPosition = d.ClosedLocalPosition;
        else
            d.MovingTransform.localRotation = d.ClosedLocalRotation;
        Physics.SyncTransforms();

        bool rayClosedSwing = TestDoorRaycast(d, d.SwingSideNormal, 2.60f, out float rayDistClosedSwing, out string rayBlockClosedSwing);
        bool rayClosedOpp = TestDoorRaycast(d, -d.SwingSideNormal, 2.60f, out float rayDistClosedOpp, out string rayBlockClosedOpp);

        // Open state raycast (can player close the door from both sides?)
        if (d.IsSliding)
            d.MovingTransform.localPosition = d.ClosedLocalPosition + d.SlideAxisLocal * d.SlideDistance;
        else
            d.MovingTransform.localRotation = d.ClosedLocalRotation * Quaternion.Euler(0f, d.OpenAngle * d.SwingDir, 0f);
        Physics.SyncTransforms();

        bool rayOpenSwing = TestDoorRaycast(d, d.SwingSideNormal, 2.60f, out float rayDistOpenSwing, out string rayBlockOpenSwing);
        bool rayOpenOpp = TestDoorRaycast(d, -d.SwingSideNormal, 2.60f, out float rayDistOpenOpp, out string rayBlockOpenOpp);

        // Restore original pose
        d.MovingTransform.localRotation = origRot;
        d.MovingTransform.localPosition = origPos;
        Physics.SyncTransforms();

        // --- F. Classify issues ---
        if (!hasFloorAtThreshold)
            d.Issues.Add("NO_FLOOR_AT_THRESHOLD");
        else if (Mathf.Abs(thresholdFloorY - d.PivotWorldPos.y) > 0.30f && !d.Name.Contains("Stall"))
            d.Issues.Add($"FLOOR_HEIGHT_MISMATCH(pivotY={d.PivotWorldPos.y:F2}, floorY={thresholdFloorY:F2})");

        if (!d.IsSliding && hingeToJambDist > 0.25f)
            d.Issues.Add($"HINGE_NOT_ON_JAMB(distToWall={hingeToJambDist:F2}m hit={jambHitName})");

        if (clearFrameWidth < 0.72f)
            d.Issues.Add($"NARROW_FRAME(w={clearFrameWidth:F2}m)");
        if (Mathf.Min(clearWidthLow, clearWidthHead) < 0.68f)
            d.Issues.Add($"FRAME_CONSTRICTED(low={clearWidthLow:F2}m head={clearWidthHead:F2}m)");
        if (lintelHeight < _playerStandHeight + 0.05f)
            d.Issues.Add($"LOW_LINTEL(h={lintelHeight:F2}m vs player {_playerStandHeight:F2}m)");

        if (firstHitAngleCfg >= 0f)
            d.Issues.Add($"SWING_COLLIDES_AT_{firstHitAngleCfg:F0}deg(maxFree={maxFreeAngleCfg:F0}deg, hits=[{string.Join(", ", hitObjectsCfg)}])");

        if (!passStandOpen)
            d.Issues.Add($"BLOCKED_STANDING_WHEN_OPEN(blocker={blockStandOpen})");
        if (!passCrouchOpen)
            d.Issues.Add($"BLOCKED_CROUCHED_WHEN_OPEN(blocker={blockCrouchOpen})");
        if (openClearWidth < _playerEffectiveRadius * 2f + 0.06f)
            d.Issues.Add($"TIGHT_OPEN_PASSAGE(openClearW={openClearWidth:F2}m vs playerDiam={_playerEffectiveRadius * 2f:F2}m)");

        if (!rayClosedSwing)
            d.Issues.Add($"RAYCAST_CLOSED_FAIL_SWING_SIDE(blockedBy={rayBlockClosedSwing})");
        if (!rayClosedOpp)
            d.Issues.Add($"RAYCAST_CLOSED_FAIL_OPP_SIDE(blockedBy={rayBlockClosedOpp})");

        // Space asymmetry warning (opens into tight/cramped space when opposite side is much more open)
        if (!d.IsSliding && freeDepthSwing < 1.15f && freeDepthOpp > freeDepthSwing + 0.5f)
            d.Notes.Add($"CRAMPED_SWING_SIDE(swingDepth={freeDepthSwing:F2}m freeCells={freeCellsSwingSide} vs oppDepth={freeDepthOpp:F2}m freeCells={freeCellsOppSide})");

        if (firstHitAngleCfg >= 0f && firstHitAngleOpp < 0f)
            d.Notes.Add($"FLIP_SWING_DIR_CLEAN(oppositeDir={-d.SwingDir:+0;-0} is collision-free up to {d.OpenAngle:F0}deg)");
        else if (firstHitAngleCfg >= 0f && maxFreeAngleOpp > maxFreeAngleCfg + 15f)
            d.Notes.Add($"OPPOSITE_DIR_BETTER(oppMaxFree={maxFreeAngleOpp:F0}deg vs cfgMaxFree={maxFreeAngleCfg:F0}deg)");

        if (d.Issues.Count > 0)
            d.HasIssue = true;

        // --- G. Print detailed record ---
        string dirStr = VecToCardinal(d.SwingSideNormal);
        string leafStr = VecToCardinal(d.LeafDirWorld);
        sb.AppendLine($"\n[DOOR] {d.Name} ({d.DoorKind}) | Status={(d.HasIssue ? "ISSUE" : "OK")}");
        sb.AppendLine($"  Pos=({d.PivotWorldPos.x:F2}, {d.PivotWorldPos.y:F2}, {d.PivotWorldPos.z:F2}) ClosedRotY={d.ClosedLocalRotation.eulerAngles.y:F1} LeafDir={leafStr} SwingInto={dirStr}");
        sb.AppendLine($"  LeafSize=({d.LeafWidth:F2}w x {d.LeafHeight:F2}h x {d.LeafThickness:F2}t) InitAngle={d.InitialAngle:F1} OpenAngle={d.OpenAngle:F1} SwingDir={d.SwingDir:+0;-0} Locked={d.IsLocked}");
        sb.AppendLine($"  Opening: FrameW={clearFrameWidth:F2}m (low={clearWidthLow:F2}m, head={clearWidthHead:F2}m) LintelH={lintelHeight:F2}m FloorY={thresholdFloorY:F2}m HingeToJamb={hingeToJambDist:F2}m({jambHitName})");
        sb.AppendLine($"  SwingSweep(cfg {d.SwingDir:+0;-0}): firstHit={(firstHitAngleCfg < 0 ? "NONE" : firstHitAngleCfg.ToString("F0") + "deg")} maxFree={maxFreeAngleCfg:F0}deg hits=[{string.Join(", ", hitObjectsCfg)}]");
        if (!d.IsSliding)
            sb.AppendLine($"  SwingSweep(opp {-d.SwingDir:+0;-0}): firstHit={(firstHitAngleOpp < 0 ? "NONE" : firstHitAngleOpp.ToString("F0") + "deg")} maxFree={maxFreeAngleOpp:F0}deg hits=[{string.Join(", ", hitObjectsOpp)}]");
        sb.AppendLine($"  OpenSpace: SwingSide({dirStr}) depth={freeDepthSwing:F2}m cells={freeCellsSwingSide}/16 | OppSide({VecToCardinal(-d.SwingSideNormal)}) depth={freeDepthOpp:F2}m cells={freeCellsOppSide}/16");
        sb.AppendLine($"  Passage(OPEN): Threshold(+-0.55m)={passThresholdStand}(blk={blockThreshStand}) | Full(+-1.1m) Stand={passStandOpen}(rawR={passRawStandOpen}, latOff={bestLatOffsetStand:F2}m, blk={blockStandOpen}) Crouch={passCrouchOpen}(blk={blockCrouchOpen}) OpenClearW={openClearWidth:F2}m PassInitAjar={passInitial}");
        sb.AppendLine($"  Raycast(2.6m): Closed[Swing={rayClosedSwing}({rayDistClosedSwing:F2}m,{rayBlockClosedSwing}), Opp={rayClosedOpp}({rayDistClosedOpp:F2}m,{rayBlockClosedOpp})] Open[Swing={rayOpenSwing}, Opp={rayOpenOpp}]");
        if (d.Issues.Count > 0)
            sb.AppendLine($"  >>> ISSUES: {string.Join(" | ", d.Issues)}");
        if (d.Notes.Count > 0)
            sb.AppendLine($"  >>> NOTES:  {string.Join(" | ", d.Notes)}");
    }

    private static void SweepHingeArc(DoorRuntimeInfo d, float dir, out float firstHitAngle, out float maxFreeAngle, HashSet<string> hitNames)
    {
        firstHitAngle = -1f;
        maxFreeAngle = d.OpenAngle;

        BoxCollider primaryBox = d.DoorColliders.OfType<BoxCollider>().FirstOrDefault();
        if (primaryBox == null) return;

        // Shrink box slightly near hinge & bottom/top so hinge jamb & floor contact aren't false positives!
        // Specifically: trim 0.14m from hinge end along leaf axis, 0.04m from bottom/top, 0.015m from thickness
        Vector3 localSize = primaryBox.size;
        Vector3 localCenter = primaryBox.center;
        Transform boxTr = primaryBox.transform;
        Vector3 lossy = boxTr.lossyScale;

        // World half-extents of door leaf box
        float wx = Mathf.Abs(localSize.x * lossy.x);
        float wy = Mathf.Abs(localSize.y * lossy.y);
        float wz = Mathf.Abs(localSize.z * lossy.z);

        bool leafAlongX = wx >= wz;
        float trimHinge = 0.15f; // ignore 15cm closest to hinge jamb
        float trimTip = 0.02f;
        float trimY = 0.06f;

        Vector3 testSize = new Vector3(
            leafAlongX ? Mathf.Max(0.05f, wx - trimHinge - trimTip) : Mathf.Max(0.02f, wx - 0.03f),
            Mathf.Max(0.10f, wy - trimY * 2f),
            !leafAlongX ? Mathf.Max(0.05f, wz - trimHinge - trimTip) : Mathf.Max(0.02f, wz - 0.03f)
        );

        // Shift center away from hinge by (trimHinge - trimTip)/2
        float shiftSign = leafAlongX ? Mathf.Sign(localCenter.x == 0f ? -1f : localCenter.x) : Mathf.Sign(localCenter.z == 0f ? -1f : localCenter.z);
        Vector3 localOffset = Vector3.zero;
        if (leafAlongX)
            localOffset.x = shiftSign * ((trimHinge - trimTip) * 0.5f) / Mathf.Max(0.001f, Mathf.Abs(lossy.x));
        else
            localOffset.z = shiftSign * ((trimHinge - trimTip) * 0.5f) / Mathf.Max(0.001f, Mathf.Abs(lossy.z));

        for (float angle = 15f; angle <= d.OpenAngle + 0.1f; angle += 5f)
        {
            float a = Mathf.Min(angle, d.OpenAngle);
            d.MovingTransform.localRotation = d.ClosedLocalRotation * Quaternion.Euler(0f, a * dir, 0f);
            Physics.SyncTransforms();

            Vector3 worldCenter = boxTr.TransformPoint(localCenter + localOffset);
            Collider[] hits = Physics.OverlapBox(worldCenter, testSize * 0.5f, boxTr.rotation, ~0, QueryTriggerInteraction.Ignore);

            bool hitThisStep = false;
            foreach (var h in hits)
            {
                if (h == null || IsSelfOrChild(h.transform, d.RootObject.transform))
                    continue;
                hitThisStep = true;
                hitNames.Add(FormatHitName(h));
            }

            if (hitThisStep && firstHitAngle < 0f)
            {
                firstHitAngle = a;
                maxFreeAngle = Mathf.Max(0f, a - 5f);
            }
        }
    }

    private static void SweepSlidingDoor(DoorRuntimeInfo d, out float firstHitAngle, HashSet<string> hitNames)
    {
        firstHitAngle = -1f;
        BoxCollider primaryBox = d.DoorColliders.OfType<BoxCollider>().FirstOrDefault();
        if (primaryBox == null) return;

        Transform boxTr = primaryBox.transform;
        Vector3 lossy = boxTr.lossyScale;
        Vector3 testSize = new Vector3(
            Mathf.Max(0.05f, Mathf.Abs(primaryBox.size.x * lossy.x) - 0.04f),
            Mathf.Max(0.10f, Mathf.Abs(primaryBox.size.y * lossy.y) - 0.10f),
            Mathf.Max(0.02f, Mathf.Abs(primaryBox.size.z * lossy.z) - 0.02f)
        );

        for (float frac = 0.2f; frac <= 1.01f; frac += 0.2f)
        {
            float f = Mathf.Min(frac, 1f);
            d.MovingTransform.localPosition = d.ClosedLocalPosition + d.SlideAxisLocal * (d.SlideDistance * f);
            Physics.SyncTransforms();

            Vector3 worldCenter = boxTr.TransformPoint(primaryBox.center);
            Collider[] hits = Physics.OverlapBox(worldCenter, testSize * 0.5f, boxTr.rotation, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h == null || IsSelfOrChild(h.transform, d.RootObject.transform))
                    continue;
                if (firstHitAngle < 0f) firstHitAngle = f * 100f;
                hitNames.Add(FormatHitName(h));
            }
        }
    }

    private static int SampleSideFreeSpace(Vector3 openingCenter, Vector3 sideNormal, Vector3 leafDir, Collider[] doorCols, out float maxClearDepth)
    {
        SetCollidersEnabled(doorCols, false);
        Physics.SyncTransforms();

        int freeCount = 0;
        maxClearDepth = 0f;

        // 4x4 grid on the given side: depth 0.55m..1.90m, lateral -0.45m..+0.45m
        float[] depths = { 0.55f, 1.00f, 1.45f, 1.90f };
        float[] lats = { -0.45f, -0.15f, 0.15f, 0.45f };

        foreach (float depth in depths)
        {
            bool anyClearAtDepth = false;
            foreach (float lat in lats)
            {
                Vector3 p = openingCenter + sideNormal * depth + leafDir * lat;
                // Find floor Y near p
                if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Vector3 footPos = new Vector3(p.x, hit.point.y, p.z);
                    if (CheckCapsuleClear(footPos, _playerEffectiveRadius, _playerStandHeight, out _, null))
                    {
                        freeCount++;
                        anyClearAtDepth = true;
                    }
                }
            }
            if (anyClearAtDepth)
                maxClearDepth = depth;
        }

        SetCollidersEnabled(doorCols, true);
        Physics.SyncTransforms();
        return freeCount;
    }

    private static bool TestDoorPassage(DoorRuntimeInfo d, float radius, float height, out string blockerName, out float bestLatOffset)
    {
        return TestDoorPassageRange(d, radius, height, -1.10f, 1.10f, out blockerName, out bestLatOffset);
    }

    private static bool TestDoorPassageRange(DoorRuntimeInfo d, float radius, float height, float minDist, float maxDist, out string blockerName, out float bestLatOffset)
    {
        blockerName = "none";
        bestLatOffset = 0f;

        // Try lateral offsets across doorway width so slightly off-center openings still register if passable
        float[] latOffsets = { 0f, 0.06f, -0.06f, 0.12f, -0.12f, 0.18f, -0.18f, 0.24f, -0.24f };
        string worstBlockerAtZero = "none";

        foreach (float lat in latOffsets)
        {
            bool pathClear = true;
            string firstBlock = "none";

            for (float dist = minDist; dist <= maxDist + 0.01f; dist += 0.10f)
            {
                Vector3 p = d.OpeningCenterWorld + d.SwingSideNormal * dist + d.LeafDirWorld * lat;
                float footY = d.PivotWorldPos.y;
                if (Physics.Raycast(p + Vector3.up * 1.0f, Vector3.down, out RaycastHit fh, 2.0f, ~0, QueryTriggerInteraction.Ignore))
                    footY = fh.point.y;

                Vector3 footPos = new Vector3(p.x, footY, p.z);
                if (!CheckCapsuleClear(footPos, radius, height, out Collider[] hits, null))
                {
                    pathClear = false;
                    firstBlock = FormatColliders(hits) + $"@d={dist:F2}";
                    break;
                }
            }

            if (Mathf.Approximately(lat, 0f))
                worstBlockerAtZero = firstBlock;

            if (pathClear)
            {
                bestLatOffset = lat;
                blockerName = "none";
                return true;
            }
        }

        blockerName = worstBlockerAtZero;
        return false;
    }

    private static float EstimateOpenClearWidth(DoorRuntimeInfo d)
    {
        // Measure how wide a horizontal span along LeafDirWorld at y=1.0m is completely free of colliders at doorway plane
        int maxRun = 0;
        int curRun = 0;
        const float step = 0.02f;
        for (float t = -d.LeafWidth * 0.7f; t <= d.LeafWidth * 0.7f; t += step)
        {
            Vector3 pt = d.OpeningCenterWorld + d.LeafDirWorld * t + Vector3.up * 1.0f;
            bool blocked = Physics.CheckSphere(pt, 0.015f, ~0, QueryTriggerInteraction.Ignore);
            if (!blocked)
            {
                curRun++;
                if (curRun > maxRun) maxRun = curRun;
            }
            else
            {
                curRun = 0;
            }
        }
        return maxRun * step;
    }

    private static bool TestDoorRaycast(DoorRuntimeInfo d, Vector3 sideNormal, float maxReach, out float hitDist, out string blocker)
    {
        hitDist = -1f;
        blocker = "miss";

        // Test standing eye positions at 0.75m, 1.1m, 1.5m from opening center on given side
        float[] dists = { 0.75f, 1.10f, 1.50f };
        // Aim at door leaf center at chest height (1.2m)
        Vector3 target = d.RootObject.GetComponentsInChildren<Renderer>(true).Length > 0
            ? d.RootObject.GetComponentsInChildren<Renderer>(true)[0].bounds.center
            : d.OpeningCenterWorld + Vector3.up * 1.1f;
        target.y = d.PivotWorldPos.y + 1.25f;

        foreach (float dist in dists)
        {
            Vector3 standPos = d.OpeningCenterWorld + sideNormal * dist;
            float floorY = d.PivotWorldPos.y;
            if (Physics.Raycast(standPos + Vector3.up * 1.0f, Vector3.down, out RaycastHit fh, 2.0f, ~0, QueryTriggerInteraction.Ignore))
                floorY = fh.point.y;
            Vector3 eye = new Vector3(standPos.x, floorY + _playerStandEyeY, standPos.z);

            Vector3 dir = target - eye;
            float len = dir.magnitude;
            if (len > maxReach) { blocker = $"tooFar({len:F2}m)"; continue; }

            if (Physics.Raycast(eye, dir.normalized, out RaycastHit hit, maxReach, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsSelfOrChild(hit.collider.transform, d.RootObject.transform))
                {
                    hitDist = hit.distance;
                    blocker = "ok";
                    return true;
                }
                blocker = FormatHitName(hit.collider) + $"@{hit.distance:F2}m";
            }
        }
        return false;
    }

    private static void AuditReadersAndInteractables(string sceneName, List<DoorRuntimeInfo> doors, StringBuilder sb)
    {
        sb.AppendLine("\n--- READERS, KEYCARDS & ACCESS ITEMS AUDIT ---");

        // Find all objects with Reader in name or AccessReaderController
        var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
        var readers = allTransforms
            .Where(t => t.name.IndexOf("Reader", StringComparison.OrdinalIgnoreCase) >= 0 || t.GetComponent<AccessReaderController>() != null)
            .OrderBy(t => t.name, StringComparer.Ordinal)
            .ToList();

        foreach (var r in readers)
        {
            Vector3 pos = r.position;
            bool hasCol = r.GetComponentInChildren<Collider>() != null;
            var ctrl = r.GetComponent<AccessReaderController>();

            // Find nearest door
            DoorRuntimeInfo nearestDoor = null;
            float nearestDist = float.MaxValue;
            foreach (var d in doors)
            {
                float dd = Vector3.Distance(pos, d.OpeningCenterWorld + Vector3.up * 1.2f);
                if (dd < nearestDist) { nearestDist = dd; nearestDoor = d; }
            }

            // Check if player can stand within 1.25m eye-to-reader distance (AccessReaderController.maxUseDistance = 1.25m)
            bool reachableWithin125 = CheckPointReachableByEye(pos, 1.25f, out float minEyeDist, out Vector3 bestStandPos);
            bool reachableWithin260 = CheckPointReachableByEye(pos, 2.60f, out _, out _);

            sb.AppendLine($"[READER] {r.name} Pos=({pos.x:F2}, {pos.y:F2}, {pos.z:F2}) RotY={r.eulerAngles.y:F1} HasColliderInEdit={hasCol} HasControllerInEdit={ctrl != null}");
            sb.AppendLine($"  NearestDoor={(nearestDoor != null ? nearestDoor.Name : "NONE")} (dist={nearestDist:F2}m) | MinEyeDistFromWalkable={minEyeDist:F2}m | Reachable@1.25m={reachableWithin125} | Reachable@2.60m={reachableWithin260}");
            if (!reachableWithin125)
                sb.AppendLine($"  >>> ISSUE: Reader cannot be reached within AccessReaderController.maxUseDistance=1.25m (minEyeDist={minEyeDist:F2}m)!");
            if (nearestDist > 2.5f)
                sb.AppendLine($"  >>> ISSUE: Reader is far from nearest door ({nearestDist:F2}m)!");
        }

        // In Level 0, also verify Level0GameplayBootstrap hardcoded key/card/repositioned reader coordinates!
        if (sceneName == "Nivel0_Administracion")
        {
            sb.AppendLine("\n--- LEVEL 0 BOOTSTRAP HARDCODED ACCESS POSITIONS CHECK ---");
            var bootstrapChecks = new (string label, Vector3 pos, bool isReader)[]
            {
                ("Reader_MainElevator(Repositioned)", new Vector3(21.15f, 1.32f, 17.56f), true),
                ("Card_Utility_HVAC", new Vector3(11.88f, 1.155f, 9.95f), false),
                ("Card_CentralStair", new Vector3(22.55f, 0.76f, 12.95f), false),
                ("Card_IT_Server", new Vector3(24.22f, 0.76f, 12.12f), false),
                ("Key_Lobby_DoubleN", new Vector3(3.20f, 0.02f, 13.40f), false),
                ("Key_Storage", new Vector3(11.88f, 1.155f, 9.25f), false),
                ("Key_Restroom_W", new Vector3(17.40f, 0.02f, 18.40f), false),
                ("Key_Restroom_E", new Vector3(21.30f, 0.02f, 18.40f), false),
                ("Key_Exec1", new Vector3(24.22f, 0.76f, 15.95f), false),
                ("Key_Exec2_Mercer", new Vector3(30.62f, 0.76f, 15.95f), false),
                ("Key_Conference", new Vector3(29.35f, 0.76f, 11.08f), false),
                ("Key_BreakRoom", new Vector3(31.18f, 0.76f, 12.05f), false),
                ("Key_Records_W", new Vector3(23.80f, 0.02f, 8.90f), false),
                ("Key_Records_E", new Vector3(32.00f, 0.02f, 8.90f), false),
            };

            foreach (var item in bootstrapChecks)
            {
                Collider[] overlaps = Physics.OverlapSphere(item.pos, 0.06f, ~0, QueryTriggerInteraction.Ignore);
                bool hasSupport = Physics.Raycast(item.pos + Vector3.up * 0.08f, Vector3.down, out RaycastHit supHit, 1.5f, ~0, QueryTriggerInteraction.Ignore);
                float gapAboveSupport = hasSupport ? (item.pos.y - supHit.point.y) : 99f;
                float reachLim = item.isReader ? 1.25f : 2.60f;
                bool reachable = CheckPointReachableByEye(item.pos, reachLim, out float minEye, out _);

                sb.AppendLine($"  {item.label,-34} Pos=({item.pos.x:F2},{item.pos.y:F2},{item.pos.z:F2}) InsideCol=[{FormatColliders(overlaps)}] GapAboveSup={gapAboveSupport:F3}m({(hasSupport ? supHit.collider.name : "NONE")}) Reachable@{reachLim:F2}m={reachable}(minEye={minEye:F2}m)");
            }
        }
    }

    private static void AuditFloorTransitions(string sceneName, StringBuilder sb)
    {
        var triggers = UnityEngine.Object.FindObjectsByType<FloorTransitionTrigger>(FindObjectsSortMode.None);
        var spawns = UnityEngine.Object.FindObjectsByType<FloorSpawnPoint>(FindObjectsSortMode.None);

        if (triggers.Length == 0 && spawns.Length == 0) return;

        sb.AppendLine("\n--- FLOOR TRANSITIONS & SPAWN POINTS ---");
        foreach (var t in triggers)
        {
            var so = new SerializedObject(t);
            string targetScene = GetString(so, "targetSceneName");
            string targetSpawn = GetString(so, "targetSpawnId");
            var box = t.GetComponent<BoxCollider>();
            Vector3 p = t.transform.position;
            Vector3 sz = box != null ? Vector3.Scale(box.size, t.transform.lossyScale) : Vector3.zero;
            bool hasFloor = Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit fh, 3.0f, ~0, QueryTriggerInteraction.Ignore);
            bool capsuleClear = hasFloor && CheckCapsuleClear(new Vector3(p.x, fh.point.y, p.z), _playerEffectiveRadius, _playerStandHeight, out Collider[] hits, null);
            sb.AppendLine($"[TRANSITION] {t.name} -> scene='{targetScene}' spawn='{targetSpawn}' Pos=({p.x:F2},{p.y:F2},{p.z:F2}) Size=({sz.x:F2},{sz.y:F2},{sz.z:F2}) FloorY={(hasFloor ? fh.point.y.ToString("F2") : "NONE")} StandClear={capsuleClear}");
        }

        foreach (var sp in spawns)
        {
            Vector3 p = sp.transform.position;
            bool hasFloor = Physics.Raycast(p + Vector3.up * 0.8f, Vector3.down, out RaycastHit fh, 3.0f, ~0, QueryTriggerInteraction.Ignore);
            bool capsuleClear = CheckCapsuleClear(p, _playerEffectiveRadius, _playerStandHeight, out Collider[] hits, null);
            sb.AppendLine($"[SPAWNPOINT] {sp.name} id='{sp.SpawnId}' unlockDoor='{sp.UnlockDoorOnArrival}' Pos=({p.x:F2},{p.y:F2},{p.z:F2}) RotY={sp.transform.eulerAngles.y:F1} FloorY={(hasFloor ? fh.point.y.ToString("F2") : "NONE")} StandClear={capsuleClear} Hits=[{FormatColliders(hits)}]");
        }
    }

    private static void AuditStairwellProfile(StringBuilder sb, string label, float centerX, float startZ, float endZ, float stepZ, float startHintY)
    {
        sb.AppendLine($"\n--- STAIRWELL PROFILE: {label} (X={centerX:F2}, Z={startZ:F2} -> {endZ:F2}) ---");
        float prevY = startHintY;
        float maxRise = 0f;
        float minHeadroom = float.MaxValue;
        int blockedStand = 0;
        int blockedCrouch = 0;

        float z = startZ;
        int guard = 0;
        while (((stepZ > 0 && z <= endZ + 0.01f) || (stepZ < 0 && z >= endZ - 0.01f)) && guard++ < 100)
        {
            // Probe from just above previous floor height (avoids hitting the roof slab above the ceiling!)
            float probeY = prevY + 0.90f;
            RaycastHit[] downHits = Physics.RaycastAll(new Vector3(centerX, probeY, z), Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => Vector3.Dot(h.normal, Vector3.up) > 0.65f)
                .OrderByDescending(h => h.point.y)
                .ToArray();

            RaycastHit? floorHit = downHits.Length > 0 ? downHits[0] : (RaycastHit?)null;

            if (floorHit.HasValue)
            {
                float fy = floorHit.Value.point.y;
                float slope = Vector3.Angle(floorHit.Value.normal, Vector3.up);
                float dy = guard == 1 ? 0f : Mathf.Abs(fy - prevY);
                if (dy > maxRise) maxRise = dy;
                prevY = fy;

                float headroom = RayDist(new Vector3(centerX, fy + 0.10f, z), Vector3.up, 5.0f, out string ceilName) + 0.10f;
                if (headroom < minHeadroom) minHeadroom = headroom;

                bool standOk = CheckCapsuleClear(new Vector3(centerX, fy + 0.03f, z), _playerEffectiveRadius, _playerStandHeight, out Collider[] hitsS, null);
                bool crouchOk = CheckCapsuleClear(new Vector3(centerX, fy + 0.03f, z), _playerEffectiveRadius, _playerCrouchHeight, out Collider[] hitsC, null);
                if (!standOk) blockedStand++;
                if (!crouchOk) blockedCrouch++;

                sb.AppendLine($"  Z={z:F2}: floorY={fy:F2} dy={dy:F2} slope={slope:F1}deg headroom={headroom:F2}m({ceilName}) standOk={standOk}({FormatColliders(hitsS)}) crouchOk={crouchOk}({FormatColliders(hitsC)})");
            }
            else
            {
                sb.AppendLine($"  Z={z:F2}: [NO FLOOR FOUND below probeY={probeY:F2}!]");
                blockedStand++;
                blockedCrouch++;
            }

            z += stepZ;
        }
        sb.AppendLine($"  SUMMARY {label}: maxStepRise={maxRise:F3}m (limit={_playerStepOffset:F2}m), minHeadroom={minHeadroom:F2}m (stand={_playerStandHeight:F2}m, crouch={_playerCrouchHeight:F2}m), blockedStand={blockedStand}, blockedCrouch={blockedCrouch}");
    }

    private static void AuditLevel0SpecialPassages(StringBuilder sb)
    {
        sb.AppendLine("\n--- LEVEL 0 SPECIAL PASSAGES (TURNSTILES, WAITING LOUNGE, RECEPTION DESK) ---");
        // Check turnstile lanes along X=3.5..6.0 across Z=11.0..14.6
        for (float z = 11.2f; z <= 14.41f; z += 0.25f)
        {
            bool laneClear = true;
            string blk = "none";
            for (float x = 3.0f; x <= 6.5f; x += 0.20f)
            {
                if (!CheckCapsuleClear(new Vector3(x, 0.02f, z), _playerEffectiveRadius, _playerStandHeight, out Collider[] hits, null))
                {
                    laneClear = false;
                    blk = FormatColliders(hits) + $"@x={x:F1}";
                    break;
                }
            }
            sb.AppendLine($"  Checkpoint Turnstile Lane Z={z:F2}: clear={laneClear} ({blk})");
        }

        // Check doorway to Waiting Lounge (between Reception z~7.6..8.2 and Waiting Lounge z~5.1)
        for (float x = 10.5f; x <= 15.5f; x += 0.35f)
        {
            bool passOk = true;
            string blk = "none";
            for (float z = 8.4f; z >= 6.8f; z -= 0.15f)
            {
                if (!CheckCapsuleClear(new Vector3(x, 0.02f, z), _playerEffectiveRadius, _playerStandHeight, out Collider[] hits, null))
                {
                    passOk = false;
                    blk = FormatColliders(hits) + $"@z={z:F2}";
                    break;
                }
            }
            if (passOk)
                sb.AppendLine($"  WaitingLounge Entry X={x:F2}: CLEAR!");
            else
                sb.AppendLine($"  WaitingLounge Entry X={x:F2}: blocked by {blk}");
        }

        // Check raycast to PC_Reception from player standing in front of desk (x=12.6, z=9.65) and behind desk (x=10.2, z=9.65)
        var pc = GameObject.Find("PC_Reception");
        if (pc != null)
        {
            Vector3 target = pc.transform.position + Vector3.up * 0.22f;
            foreach (var (side, origin) in new[] { ("FrontOfDesk(12.6,1.62,9.65)", new Vector3(12.6f, 1.62f, 9.65f)), ("BehindDesk(10.2,1.62,9.65)", new Vector3(10.2f, 1.62f, 9.65f)) })
            {
                Vector3 dir = target - origin;
                bool hit = Physics.Raycast(origin, dir.normalized, out RaycastHit rh, 2.6f, ~0, QueryTriggerInteraction.Ignore);
                sb.AppendLine($"  PC_Reception raycast from {side}: hit={(hit ? FormatHitName(rh.collider) + "@" + rh.distance.ToString("F2") + "m" : "MISS")}");
            }
        }
    }

    private static void AuditTestSceneObstacles(string sceneName, StringBuilder sb)
    {
        sb.AppendLine($"\n--- SPECIAL OBSTACLES AUDIT ({sceneName}) ---");
        if (sceneName == "Gameplay_Test")
        {
            // Check LAB_CrouchGap at (-12, 1.15, -4)
            var crouchGap = GameObject.Find("LAB_CrouchGap");
            if (crouchGap != null)
            {
                var b = crouchGap.GetComponent<Collider>().bounds;
                bool standPass = CheckCapsuleClear(new Vector3(b.center.x, 0.0f, b.center.z), _playerEffectiveRadius, _playerStandHeight, out Collider[] sh, null);
                bool crouchPass = CheckCapsuleClear(new Vector3(b.center.x, 0.0f, b.center.z), _playerEffectiveRadius, _playerCrouchHeight, out Collider[] ch, null);
                sb.AppendLine($"[CROUCH_GAP] LAB_CrouchGap bottomY={b.min.y:F3}m (player crouchH={_playerCrouchHeight:F2}m, standH={_playerStandHeight:F2}m) -> standPass={standPass}, crouchPass={crouchPass} (hits={FormatColliders(ch)})");
            }

            // Check LAB_Ramp -> LAB_Platform transition
            var ramp = GameObject.Find("LAB_Ramp");
            var plat = GameObject.Find("LAB_Platform");
            if (ramp != null && plat != null)
            {
                var rb = ramp.GetComponent<Collider>().bounds;
                var pb = plat.GetComponent<Collider>().bounds;
                sb.AppendLine($"[RAMP_TO_PLATFORM] Ramp bounds X:[{rb.min.x:F2},{rb.max.x:F2}] Y:[{rb.min.y:F2},{rb.max.y:F2}] Z:[{rb.min.z:F2},{rb.max.z:F2}] rotX={ramp.transform.eulerAngles.x:F1}");
                sb.AppendLine($"                   Platform bounds X:[{pb.min.x:F2},{pb.max.x:F2}] Y:[{pb.min.y:F2},{pb.max.y:F2}] Z:[{pb.min.z:F2},{pb.max.z:F2}]");
                float xOverlap = Mathf.Min(rb.max.x, pb.max.x) - Mathf.Max(rb.min.x, pb.min.x);
                sb.AppendLine($"                   X-overlap between Ramp and Platform = {xOverlap:F2}m (player diameter={_playerEffectiveRadius * 2f:F2}m)");
            }

            // Check LAB_HidingCabinet
            var cab = GameObject.Find("LAB_HidingCabinet");
            if (cab != null)
            {
                var cb = cab.GetComponent<Collider>().bounds;
                Transform exitPt = cab.transform.Find("ExitPoint");
                if (exitPt != null)
                {
                    bool exitClear = CheckCapsuleClear(new Vector3(exitPt.position.x, 0f, exitPt.position.z), _playerEffectiveRadius, _playerStandHeight, out Collider[] eh, null);
                    sb.AppendLine($"[HIDING_CABINET] ExitPoint worldPos={exitPt.position} (y={exitPt.position.y:F2}m) standClear={exitClear} hits=[{FormatColliders(eh)}]");
                }
            }
        }
        else if (sceneName == "BodycamTest")
        {
            var lowCeil = GameObject.Find("TEST_LowCeiling");
            if (lowCeil != null)
            {
                var b = lowCeil.GetComponent<Collider>().bounds;
                bool standPass = CheckCapsuleClear(new Vector3(b.center.x, 0.0f, b.center.z), _playerEffectiveRadius, _playerStandHeight, out _, null);
                bool crouchPass = CheckCapsuleClear(new Vector3(b.center.x, 0.0f, b.center.z), _playerEffectiveRadius, _playerCrouchHeight, out Collider[] ch, null);
                sb.AppendLine($"[LOW_CEILING] TEST_LowCeiling bottomY={b.min.y:F3}m -> standPass={standPass}, crouchPass={crouchPass} (hits={FormatColliders(ch)})");
            }

            var ramp = GameObject.Find("TEST_Ramp");
            var step3 = GameObject.Find("TEST_Step3");
            if (ramp != null && step3 != null)
            {
                var rb = ramp.GetComponent<Collider>().bounds;
                var sb3 = step3.GetComponent<Collider>().bounds;
                bool intersects = rb.Intersects(sb3);
                sb.AppendLine($"[RAMP_VS_STEPS] TEST_Ramp bounds={rb.min}..{rb.max} vs TEST_Step3 bounds={sb3.min}..{sb3.max} Intersects={intersects}");
            }

            // Check floor boundaries for unguarded edges
            var floor = GameObject.Find("TEST_Floor");
            if (floor != null)
            {
                var fb = floor.GetComponent<Collider>().bounds;
                sb.AppendLine($"[ARENA_BOUNDS] TEST_Floor X:[{fb.min.x:F2},{fb.max.x:F2}] Z:[{fb.min.z:F2},{fb.max.z:F2}] (check south Z={fb.min.z:F2} for wall)");
                bool southWall = Physics.Raycast(new Vector3(0f, 1.0f, 0f), Vector3.back, out RaycastHit swHit, 15f, ~0, QueryTriggerInteraction.Ignore);
                sb.AppendLine($"               South wall from spawn (0,1,0): found={southWall} ({(southWall ? swHit.collider.name : "OPEN VOID DROP-OFF!")})");
            }
        }
    }

    private static void AuditPropsAndColliders(string sceneName, List<DoorRuntimeInfo> doors, StringBuilder sb)
    {
        sb.AppendLine("\n--- PROPS COLLIDER & PLACEMENT ANOMALIES ---");
        GameObject propsGroup = GameObject.Find("Props");
        if (propsGroup == null)
        {
            sb.AppendLine("  (No 'Props' group in this scene)");
            return;
        }

        int totalProps = 0;
        int anomalies = 0;
        foreach (Transform child in propsGroup.transform)
        {
            totalProps++;
            var box = child.GetComponent<BoxCollider>();
            var renderers = child.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) continue;

            Bounds visB = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) visB.Encapsulate(renderers[i].bounds);

            // Check BoxCollider vs Renderer bounds mismatch
            if (box != null)
            {
                Bounds colB = box.bounds;
                float centerDiff = Vector3.Distance(colB.center, visB.center);
                float sizeDiff = (colB.size - visB.size).magnitude;
                if (centerDiff > 0.12f || sizeDiff > 0.20f)
                {
                    sb.AppendLine($"  [COLLIDER_MISMATCH] {child.name}: colCenter={colB.center} visCenter={visB.center} (diff={centerDiff:F2}m) colSize={colB.size} visSize={visB.size}");
                    anomalies++;
                }
            }

            // Check floating props (skip wall-mounted things: Clock, CCTV, Reader, Mirror, Urinal, Sink, Sign)
            bool wallMounted = child.name.StartsWith("CCTV_") || child.name.StartsWith("Clock_") ||
                               child.name.StartsWith("Reader_") || child.name.StartsWith("Mirror_") ||
                               child.name.StartsWith("Urinal_") || child.name.StartsWith("Sink_") ||
                               child.name.StartsWith("DeconShower");
            if (!wallMounted)
            {
                // Disable self collider temporarily to raycast support below visB.min.y
                if (box != null) box.enabled = false;
                Physics.SyncTransforms();

                Vector3 rayOrigin = new Vector3(visB.center.x, visB.min.y + 0.08f, visB.center.z);
                bool hasSup = Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 2.0f, ~0, QueryTriggerInteraction.Ignore);
                float gap = hasSup ? (visB.min.y - hit.point.y) : 99f;

                if (box != null) box.enabled = true;
                Physics.SyncTransforms();

                if (!hasSup || gap > 0.05f || gap < -0.10f)
                {
                    sb.AppendLine($"  [PROP_ELEVATION] {child.name} Pos=({child.position.x:F2},{child.position.y:F2},{child.position.z:F2}) visMinY={visB.min.y:F3} supportY={(hasSup ? hit.point.y.ToString("F3") : "NONE")} gap={gap:F3}m sup={(hasSup ? hit.collider.name : "NONE")}");
                    anomalies++;
                }
            }
        }
        sb.AppendLine($"  Total props audited={totalProps}, elevation/collider anomalies={anomalies}");
    }

    private static void AuditMapWalkabilityAndBFS(string sceneName, GameObject playerObj, List<DoorRuntimeInfo> doors, StringBuilder sb)
    {
        sb.AppendLine("\n--- MAP WALKABILITY & ROOM REACHABILITY BFS (ALL DOORS OPEN) ---");
        if (playerObj == null) return;

        // Open all doors temporarily for connectivity BFS
        var savedRots = new Dictionary<DoorRuntimeInfo, Quaternion>();
        var savedPositions = new Dictionary<DoorRuntimeInfo, Vector3>();
        foreach (var d in doors)
        {
            savedRots[d] = d.MovingTransform.localRotation;
            savedPositions[d] = d.MovingTransform.localPosition;
            if (d.IsSliding)
                d.MovingTransform.localPosition = d.ClosedLocalPosition + d.SlideAxisLocal * d.SlideDistance;
            else
                d.MovingTransform.localRotation = d.ClosedLocalRotation * Quaternion.Euler(0f, d.OpenAngle * d.SwingDir, 0f);
        }
        Physics.SyncTransforms();

        // Determine scene horizontal bounds from all renderers
        Bounds worldB = new Bounds(playerObj.transform.position, Vector3.one * 2f);
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            worldB.Encapsulate(r.bounds);

        float cellSize = 0.16f;
        float minX = Mathf.Floor(worldB.min.x);
        float maxX = Mathf.Ceil(worldB.max.x);
        float minZ = Mathf.Floor(worldB.min.z);
        float maxZ = Mathf.Ceil(worldB.max.z);
        int nx = Mathf.Clamp(Mathf.CeilToInt((maxX - minX) / cellSize) + 1, 1, 320);
        int nz = Mathf.Clamp(Mathf.CeilToInt((maxZ - minZ) / cellSize) + 1, 1, 320);

        var floorY = new float[nx, nz];
        var standOk = new bool[nx, nz];
        var crouchOk = new bool[nx, nz];
        var hasFloor = new bool[nx, nz];
        int floorCells = 0, standCells = 0, crouchOnlyCells = 0;

        for (int ix = 0; ix < nx; ix++)
        {
            float x = minX + ix * cellSize;
            for (int iz = 0; iz < nz; iz++)
            {
                float z = minZ + iz * cellSize;
                // Find floor near y=0 (main floor) via multi-hit raycast from y=2.6 down
                RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 2.7f, z), Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => Vector3.Dot(h.normal, Vector3.up) > 0.7f && h.point.y < 2.5f)
                    .OrderByDescending(h => h.point.y)
                    .ToArray();

                // Prefer main floor surface (y between -1.5 and 2.4, ideally nearest 0 or platform)
                if (hits.Length > 0)
                {
                    // Take lowest walkable floor above -1.5m (avoids picking desk tops as floor!)
                    float bestY = hits[hits.Length - 1].point.y;
                    foreach (var h in hits)
                    {
                        if (h.point.y <= 0.15f && h.point.y >= -1.5f)
                        {
                            bestY = h.point.y;
                            break;
                        }
                    }
                    hasFloor[ix, iz] = true;
                    floorY[ix, iz] = bestY;
                    floorCells++;

                    Vector3 foot = new Vector3(x, bestY + 0.03f, z);
                    bool sOk = CheckCapsuleClear(foot, _playerEffectiveRadius, _playerStandHeight, out _, null);
                    standOk[ix, iz] = sOk;
                    if (sOk)
                    {
                        standCells++;
                        crouchOk[ix, iz] = true;
                    }
                    else
                    {
                        bool cOk = CheckCapsuleClear(foot, _playerEffectiveRadius, _playerCrouchHeight, out _, null);
                        crouchOk[ix, iz] = cOk;
                        if (cOk) crouchOnlyCells++;
                    }
                }
            }
        }

        // BFS from player spawn
        Vector3 sp = playerObj.transform.position;
        int sx = Mathf.Clamp(Mathf.RoundToInt((sp.x - minX) / cellSize), 0, nx - 1);
        int sz = Mathf.Clamp(Mathf.RoundToInt((sp.z - minZ) / cellSize), 0, nz - 1);

        // Snap to nearest walkable cell within 2 cells if needed
        if (!standOk[sx, sz])
        {
            for (int r = 1; r <= 3 && !standOk[sx, sz]; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dz = -r; dz <= r; dz++)
                    {
                        int tx = sx + dx, tz = sz + dz;
                        if (tx >= 0 && tx < nx && tz >= 0 && tz < nz && standOk[tx, tz])
                        { sx = tx; sz = tz; break; }
                    }
        }

        var visitedStand = RunBfs(nx, nz, sx, sz, standOk, floorY, _playerStepOffset);
        var visitedCrouch = RunBfs(nx, nz, sx, sz, crouchOk, floorY, _playerStepOffset);

        int reachStandCount = CountTrue(visitedStand);
        int reachCrouchCount = CountTrue(visitedCrouch);

        sb.AppendLine($"  Grid={nx}x{nz} (cell={cellSize:F2}m) | FloorCells={floorCells} | StandClear={standCells} | CrouchOnly={crouchOnlyCells}");
        sb.AppendLine($"  ReachableFromSpawn: Standing={reachStandCount}/{standCells} ({(standCells > 0 ? 100f * reachStandCount / standCells : 0f):F1}%), WithCrouch={reachCrouchCount}/{standCells + crouchOnlyCells}");

        // Check reachability of EVERY Light (proxy for every room!), Trigger, and Door!
        sb.AppendLine("  ROOM / ZONE REACHABILITY (via ceiling Lights):");
        var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
            .Where(l => l.type == LightType.Point || l.type == LightType.Spot)
            .OrderBy(l => l.name, StringComparer.Ordinal)
            .ToArray();

        foreach (var l in lights)
        {
            bool rStand = IsWorldPointNearVisited(l.transform.position, minX, minZ, cellSize, nx, nz, visitedStand, 1.5f);
            bool rCrouch = IsWorldPointNearVisited(l.transform.position, minX, minZ, cellSize, nx, nz, visitedCrouch, 1.5f);
            if (!rStand)
                sb.AppendLine($"    [UNREACHABLE ROOM/ZONE] {l.name} ({l.transform.position.x:F1}, {l.transform.position.z:F1}) stand={rStand} crouch={rCrouch}");
            else
                sb.AppendLine($"    [OK] {l.name} ({l.transform.position.x:F1}, {l.transform.position.z:F1})");
        }

        // Check reachability of EVERY Door (both sides of doorway!)
        sb.AppendLine("  DOOR BOTH-SIDES REACHABILITY (BFS):");
        foreach (var d in doors)
        {
            Vector3 pA = d.OpeningCenterWorld + d.SwingSideNormal * 0.85f;
            Vector3 pB = d.OpeningCenterWorld - d.SwingSideNormal * 0.85f;
            bool rA = IsWorldPointNearVisited(pA, minX, minZ, cellSize, nx, nz, visitedStand, 0.7f);
            bool rB = IsWorldPointNearVisited(pB, minX, minZ, cellSize, nx, nz, visitedStand, 0.7f);
            if (!rA || !rB)
                sb.AppendLine($"    [DOOR_SIDE_UNREACHABLE] {d.Name}: SwingSide={rA} OppSide={rB}");
        }

        // Check reachability of narrative/floor triggers
        var trigs = UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None)
            .Where(c => c.isTrigger)
            .OrderBy(c => c.name, StringComparer.Ordinal)
            .ToArray();
        sb.AppendLine("  TRIGGER REACHABILITY (BFS):");
        foreach (var t in trigs)
        {
            bool rStand = IsWorldPointNearVisited(t.transform.position, minX, minZ, cellSize, nx, nz, visitedStand, 1.2f);
            sb.AppendLine($"    {(rStand ? "[OK]" : "[UNREACHABLE]")} {t.name} ({t.transform.position.x:F1}, {t.transform.position.y:F1}, {t.transform.position.z:F1})");
        }

        // Restore all doors
        foreach (var d in doors)
        {
            d.MovingTransform.localRotation = savedRots[d];
            d.MovingTransform.localPosition = savedPositions[d];
        }
        Physics.SyncTransforms();
    }

    private static bool[,] RunBfs(int nx, int nz, int sx, int sz, bool[,] walkable, float[,] floorY, float maxStep)
    {
        var vis = new bool[nx, nz];
        if (!walkable[sx, sz]) return vis;
        var q = new Queue<(int x, int z)>();
        vis[sx, sz] = true;
        q.Enqueue((sx, sz));
        int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

        while (q.Count > 0)
        {
            var (x, z) = q.Dequeue();
            for (int k = 0; k < 8; k++)
            {
                int nx2 = x + dx[k], nz2 = z + dz[k];
                if (nx2 < 0 || nx2 >= nx || nz2 < 0 || nz2 >= nz) continue;
                if (vis[nx2, nz2] || !walkable[nx2, nz2]) continue;
                if (Mathf.Abs(floorY[nx2, nz2] - floorY[x, z]) > maxStep) continue;
                vis[nx2, nz2] = true;
                q.Enqueue((nx2, nz2));
            }
        }
        return vis;
    }

    private static bool IsWorldPointNearVisited(Vector3 wp, float minX, float minZ, float cellSize, int nx, int nz, bool[,] visited, float radius)
    {
        int cx = Mathf.RoundToInt((wp.x - minX) / cellSize);
        int cz = Mathf.RoundToInt((wp.z - minZ) / cellSize);
        int cr = Mathf.CeilToInt(radius / cellSize);
        for (int dx = -cr; dx <= cr; dx++)
            for (int dz = -cr; dz <= cr; dz++)
            {
                int ix = cx + dx, iz = cz + dz;
                if (ix >= 0 && ix < nx && iz >= 0 && iz < nz && visited[ix, iz])
                    return true;
            }
        return false;
    }

    private static int CountTrue(bool[,] arr)
    {
        int c = 0;
        for (int i = 0; i < arr.GetLength(0); i++)
            for (int j = 0; j < arr.GetLength(1); j++)
                if (arr[i, j]) c++;
        return c;
    }

    // ------------------------- SCREENSHOT CAPTURE -------------------------
    private static void CaptureSceneScreenshots(string sceneName, StringBuilder sb)
    {
        sb.AppendLine("\n--- FIRST-PERSON SCREENSHOTS ---");
        List<CameraShot> shots = GetPlannedShots(sceneName);
        foreach (var shot in shots)
        {
            string outPath = Path.Combine(_capturesDir, shot.FileName);
            float lum = RenderFirstPersonShot(shot.Pos, shot.LookAt, shot.Fov, outPath, out bool insideCol);
            sb.AppendLine($"  [SHOT] {shot.FileName,-42} avgLum={lum:F3} insideCollider={insideCol} pos=({shot.Pos.x:F1},{shot.Pos.y:F2},{shot.Pos.z:F1})");
        }
    }

    private static void CaptureProblemDoorScreenshots(string sceneName, List<DoorRuntimeInfo> doors, StringBuilder sb)
    {
        sb.AppendLine("\n--- PROBLEM / COMPARISON DOOR CLOSE-UP CAPTURES ---");
        int probCount = 0;
        int cmpCount = 0;
        foreach (var d in doors)
        {
            bool captureProb = d.HasIssue;
            bool captureCmp = _isPhase5 && !string.IsNullOrEmpty(_compareDoorsDir) && Phase1ProblemDoors.Contains(d.Name);
            if (!captureProb && !captureCmp) continue;

            // Capture door in OPEN pose so swing intersections / narrow frames / hinge bugs are clearly visible!
            Quaternion origRot = d.MovingTransform.localRotation;
            Vector3 origPos = d.MovingTransform.localPosition;

            if (d.IsSliding)
                d.MovingTransform.localPosition = d.ClosedLocalPosition + d.SlideAxisLocal * d.SlideDistance;
            else
                d.MovingTransform.localRotation = d.ClosedLocalRotation * Quaternion.Euler(0f, d.OpenAngle * d.SwingDir, 0f);
            Physics.SyncTransforms();

            // Pick side with better depth for camera placement
            Vector3 camDir = -d.SwingSideNormal;
            Vector3 camPos = d.OpeningCenterWorld + camDir * 2.0f + Vector3.up * _playerStandEyeY;
            if (Physics.Raycast(d.OpeningCenterWorld + Vector3.up * 1.4f, camDir, out RaycastHit hit, 2.2f, ~0, QueryTriggerInteraction.Ignore))
                camPos = d.OpeningCenterWorld + camDir * Mathf.Max(0.7f, hit.distance - 0.35f) + Vector3.up * _playerStandEyeY;

            // If opposite side is blocked too close, try swing side
            if (Vector3.Distance(camPos, d.OpeningCenterWorld + Vector3.up * _playerStandEyeY) < 1.0f)
            {
                camDir = d.SwingSideNormal;
                camPos = d.OpeningCenterWorld + camDir * 1.8f + Vector3.up * _playerStandEyeY;
                if (Physics.Raycast(d.OpeningCenterWorld + Vector3.up * 1.4f, camDir, out RaycastHit hit2, 2.0f, ~0, QueryTriggerInteraction.Ignore))
                    camPos = d.OpeningCenterWorld + camDir * Mathf.Max(0.7f, hit2.distance - 0.35f) + Vector3.up * _playerStandEyeY;
            }

            Vector3 lookAt = d.OpeningCenterWorld + Vector3.up * 1.15f;
            if (captureProb)
            {
                string fname = $"{sceneName}_PROB_{d.Name}.png";
                string outPath = Path.Combine(_problemCapturesDir, fname);
                float lum = RenderFirstPersonShot(camPos, lookAt, 72f, outPath, out bool insideCol);
                sb.AppendLine($"  [PROB_SHOT] {fname,-48} avgLum={lum:F3} insideCol={insideCol} issues={d.Issues.Count}");
                probCount++;
            }
            if (captureCmp)
            {
                string fname = $"{sceneName}_AFTER_{d.Name}.png";
                string outPath = Path.Combine(_compareDoorsDir, fname);
                float lum = RenderFirstPersonShot(camPos, lookAt, 72f, outPath, out bool insideCol);
                sb.AppendLine($"  [CMP_SHOT]  {fname,-48} avgLum={lum:F3} insideCol={insideCol} status={(d.HasIssue ? "ISSUE" : "OK")}");
                cmpCount++;
            }

            d.MovingTransform.localRotation = origRot;
            d.MovingTransform.localPosition = origPos;
            Physics.SyncTransforms();
        }
        sb.AppendLine($"  Total problem door close-ups: {probCount} | Comparison close-ups: {cmpCount}");
    }

    private static List<CameraShot> GetPlannedShots(string sceneName)
    {
        float eye = _playerStandEyeY; // 1.62m
        var list = new List<CameraShot>();

        if (sceneName == "Nivel0_Administracion")
        {
            list.Add(new CameraShot("Nivel0_01_Zone01_Checkpoint_Spawn.png", new Vector3(1.8f, eye, 12.8f), new Vector3(9.5f, 1.4f, 12.8f)));
            list.Add(new CameraShot("Nivel0_02_Zone01_DoubleDoors_Utility.png", new Vector3(6.8f, eye, 12.6f), new Vector3(9.8f, 1.35f, 14.5f)));
            list.Add(new CameraShot("Nivel0_03_Zone02_UtilityHVAC.png", new Vector3(8.5f, eye, 16.4f), new Vector3(6.8f, 1.2f, 19.8f)));
            list.Add(new CameraShot("Nivel0_04_Zone03_ReceptionLobby.png", new Vector3(13.8f, eye, 14.8f), new Vector3(11.3f, 1.2f, 9.6f)));
            list.Add(new CameraShot("Nivel0_05_Zone03_WaitingLounge.png", new Vector3(14.5f, eye, 7.2f), new Vector3(11.5f, 1.1f, 3.2f)));
            list.Add(new CameraShot("Nivel0_06_Zone04_CorridorNorth_StairDoor.png", new Vector3(18.0f, eye, 18.4f), new Vector3(20.4f, 1.3f, 17.4f)));
            list.Add(new CameraShot("Nivel0_07_Zone04_CentralStairwell.png", new Vector3(19.8f, eye, 16.5f), new Vector3(19.8f, 0.2f, 11.2f)));
            list.Add(new CameraShot("Nivel0_08_Zone04_Restroom_Men.png", new Vector3(17.4f, eye, 20.1f), new Vector3(17.5f, 1.15f, 23.0f)));
            list.Add(new CameraShot("Nivel0_09_Zone04_Restroom_Women.png", new Vector3(20.6f, eye, 20.1f), new Vector3(20.5f, 1.15f, 23.0f)));
            list.Add(new CameraShot("Nivel0_10_Zone04_Storage.png", new Vector3(18.8f, eye, 6.8f), new Vector3(18.9f, 1.1f, 3.0f)));
            list.Add(new CameraShot("Nivel0_11_Zone05_Workstations_Bullpen.png", new Vector3(22.6f, eye, 13.5f), new Vector3(31.5f, 1.2f, 13.5f)));
            list.Add(new CameraShot("Nivel0_12_Zone06_Exec2_Mercer.png", new Vector3(28.5f, eye, 20.0f), new Vector3(30.2f, 1.15f, 22.3f)));
            list.Add(new CameraShot("Nivel0_13_Zone06_IT_ServerRoom.png", new Vector3(34.2f, eye, 20.2f), new Vector3(37.5f, 1.3f, 22.0f)));
            list.Add(new CameraShot("Nivel0_14_Zone07_ConferenceRoom.png", new Vector3(34.8f, eye, 15.2f), new Vector3(37.5f, 1.2f, 12.2f)));
            list.Add(new CameraShot("Nivel0_15_Zone08_BreakRoom.png", new Vector3(34.6f, eye, 8.2f), new Vector3(37.5f, 1.15f, 5.2f)));
            list.Add(new CameraShot("Nivel0_16_Zone09_RecordsArchives.png", new Vector3(24.0f, eye, 6.8f), new Vector3(30.0f, 1.2f, 3.8f)));
            if (_isPhase5)
                list.Add(new CameraShot("Nivel0_17_Exterior_AirlockVestibule.png", new Vector3(-2.6f, eye, 12.8f), new Vector3(1.5f, 1.3f, 12.8f)));
        }
        else if (sceneName == "Nivel-1_Laboratorios")
        {
            list.Add(new CameraShot("Nivel-1_01_Zone01_ElevatorStairCore.png", new Vector3(19.2f, eye, 19.2f), new Vector3(21.5f, 1.35f, 17.0f)));
            list.Add(new CameraShot("Nivel-1_02_Zone01_StairsToLevel0.png", new Vector3(22.1f, eye, 18.6f), new Vector3(22.1f, 2.8f, 23.3f)));
            list.Add(new CameraShot("Nivel-1_03_Zone02_DeconAirlock.png", new Vector3(16.8f, eye, 19.6f), new Vector3(15.2f, 1.3f, 21.3f)));
            list.Add(new CameraShot("Nivel-1_04_Zone02_UtilityShaft.png", new Vector3(9.6f, eye, 19.6f), new Vector3(12.2f, 1.3f, 21.0f)));
            list.Add(new CameraShot("Nivel-1_05_Zone03_BSL3_North.png", new Vector3(5.6f, eye, 15.6f), new Vector3(1.5f, 1.25f, 17.0f)));
            list.Add(new CameraShot("Nivel-1_06_Zone03_BSL3_South.png", new Vector3(5.6f, eye, 11.6f), new Vector3(1.8f, 1.1f, 12.6f)));
            list.Add(new CameraShot("Nivel-1_07_Zone03_ColdRoom_Cryo.png", new Vector3(5.8f, eye, 6.4f), new Vector3(1.2f, 1.25f, 6.4f)));
            list.Add(new CameraShot("Nivel-1_08_Zone04_SynthesisLab.png", new Vector3(14.0f, eye, 15.8f), new Vector3(11.8f, 1.2f, 10.2f)));
            list.Add(new CameraShot("Nivel-1_09_Zone04_HazmatStorage.png", new Vector3(12.2f, eye, 4.8f), new Vector3(15.5f, 1.0f, 3.0f)));
            list.Add(new CameraShot("Nivel-1_10_Zone05_CentralTestingLab.png", new Vector3(20.6f, eye, 16.0f), new Vector3(20.6f, 1.15f, 9.0f)));
            list.Add(new CameraShot("Nivel-1_11_Zone05_CentralLab_DoubleDoor.png", new Vector3(20.6f, eye, 9.6f), new Vector3(20.6f, 1.15f, 7.2f)));
            list.Add(new CameraShot("Nivel-1_12_Zone06_ChemSynth.png", new Vector3(25.6f, eye, 19.4f), new Vector3(27.5f, 1.25f, 21.5f)));
            list.Add(new CameraShot("Nivel-1_13_Zone07_CentrifugeArray.png", new Vector3(25.2f, eye, 14.5f), new Vector3(28.5f, 1.1f, 8.8f)));
            list.Add(new CameraShot("Nivel-1_14_Zone08_SecurityCommand.png", new Vector3(35.4f, eye, 18.2f), new Vector3(39.2f, 1.2f, 21.0f)));
            list.Add(new CameraShot("Nivel-1_15_Zone09_EmergencyWashCorridor.png", new Vector3(23.5f, eye, 4.2f), new Vector3(31.0f, 1.2f, 3.8f)));
            if (_isPhase5)
            {
                list.Add(new CameraShot("Nivel-1_16_Zone08_SecAirlock_SectorC.png", new Vector3(35.5f, eye, 3.8f), new Vector3(40.5f, 1.3f, 3.8f)));
                list.Add(new CameraShot("Nivel-1_17_Zone09_HidingCloset.png", new Vector3(19.6f, eye, 4.7f), new Vector3(18.6f, 1.2f, 2.5f)));
            }
        }
        else if (sceneName == "Gameplay_Test")
        {
            list.Add(new CameraShot("GameplayTest_01_MainHall_Spawn.png", new Vector3(0f, eye, -12f), new Vector3(0f, 1.3f, 5f)));
            list.Add(new CameraShot("GameplayTest_02_ArchiveDoor_Room.png", new Vector3(-9.4f, eye, 2.2f), new Vector3(-11.2f, 1.2f, 9.5f)));
            list.Add(new CameraShot("GameplayTest_03_Ramp_Platform_SlidingDoor.png", new Vector3(7.5f, eye, 0.5f), new Vector3(11.0f, 1.5f, 9.0f)));
            list.Add(new CameraShot("GameplayTest_04_CrouchGap_LowBeam.png", new Vector3(-12f, eye, -8.5f), new Vector3(-12f, 0.9f, -3.5f)));
        }
        else if (sceneName == "BodycamTest")
        {
            list.Add(new CameraShot("BodycamTest_01_Spawn_Overview.png", new Vector3(0f, eye, -1.5f), new Vector3(0f, 1.2f, 8.0f)));
            list.Add(new CameraShot("BodycamTest_02_Ramp_And_Steps.png", new Vector3(2.5f, eye, 0.5f), new Vector3(6.5f, 0.8f, 4.5f)));
        }

        return list;
    }

    private static float RenderFirstPersonShot(Vector3 pos, Vector3 lookAt, float fov, string outPath, out bool insideCollider)
    {
        insideCollider = Physics.CheckSphere(pos, 0.12f, ~0, QueryTriggerInteraction.Ignore);

        var camGo = new GameObject("_SwarmAuditCam");
        var cam = camGo.AddComponent<Camera>();
        cam.transform.position = pos;
        cam.transform.LookAt(lookAt, Vector3.up);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 150f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.063f, 0.075f, 0.082f, 1f);
        cam.allowHDR = true;
        cam.allowMSAA = true;

        var urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
        if (urpData != null)
            urpData.renderPostProcessing = true;

        // Add subtle player-mounted inspection fill light ONLY if scene ambient is dark?
        // NO! Keep lighting 100% authentic so @disenador-nivel sees the TRUE scene lighting!
        const int width = 1280;
        const int height = 720;
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.Create();

        var prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();

        RenderTexture.active = prevActive;
        cam.targetTexture = null;

        Color32[] pixels = tex.GetPixels32();
        double sum = 0;
        for (int i = 0; i < pixels.Length; i++)
            sum += (pixels[i].r + pixels[i].g + pixels[i].b) / (3.0 * 255.0);
        float avgLum = (float)(sum / pixels.Length);

        File.WriteAllBytes(outPath, tex.EncodeToPNG());

        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(camGo);

        return avgLum;
    }

    private static void AuditCorridorsAndPhase5Extras(string sceneName, StringBuilder sb)
    {
        sb.AppendLine("\n--- PHASE 5 EXTRA CHECKS (URP VOLUMES, PROBES, CORRIDORS, HIDING) ---");

        // 1. VolumeProfile & ReflectionProbes verification
        var vols = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
        foreach (var v in vols)
        {
            var prof = v.sharedProfile;
            int totalComp = prof != null ? prof.components.Count : 0;
            int nullComp = prof != null ? prof.components.Count(c => c == null) : -1;
            sb.AppendLine($"  [VOLUME] {v.name} profile={(prof != null ? prof.name : "NULL")} components={totalComp} nulls={nullComp}");
        }
        var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
        int bakedProbes = probes.Count(p => p.bakedTexture != null || p.customBakedTexture != null);
        sb.AppendLine($"  [PROBES] total={probes.Length} baked={bakedProbes}");

        // 2. Corridor sweep checks (standing capsule r=0.32m, h=1.80m every 0.35m)
        var corridors = new List<(string name, Vector3 a, Vector3 b)>();
        if (sceneName == "Nivel0_Administracion")
        {
            corridors.Add(("L0_Corridor_North", new Vector3(16.2f, 0f, 18.4f), new Vector3(33.2f, 0f, 18.4f)));
            corridors.Add(("L0_Corridor_South", new Vector3(16.2f, 0f, 8.7f), new Vector3(33.2f, 0f, 8.7f)));
            corridors.Add(("L0_Bullpen_CenterAisle", new Vector3(22.4f, 0f, 13.5f), new Vector3(33.2f, 0f, 13.5f)));
            corridors.Add(("L0_Exterior_AirlockVestibule", new Vector3(-2.6f, 0f, 12.8f), new Vector3(-0.6f, 0f, 12.8f)));
        }
        else if (sceneName == "Nivel-1_Laboratorios")
        {
            corridors.Add(("L1_Corridor_North", new Vector3(7.8f, 0f, 17.8f), new Vector3(33.4f, 0f, 17.8f)));
            corridors.Add(("L1_Corridor_South", new Vector3(7.8f, 0f, 6.4f), new Vector3(33.4f, 0f, 6.4f)));
            corridors.Add(("L1_Corridor_West", new Vector3(7.8f, 0f, 6.4f), new Vector3(7.8f, 0f, 17.8f)));
            corridors.Add(("L1_Corridor_East", new Vector3(33.4f, 0f, 6.4f), new Vector3(33.4f, 0f, 17.8f)));
            corridors.Add(("L1_EmergencyWash_Corridor", new Vector3(23.2f, 0f, 3.8f), new Vector3(33.4f, 0f, 3.8f)));
            corridors.Add(("L1_Centrifuge_07A_to_07C", new Vector3(25.2f, 0f, 12.5f), new Vector3(25.2f, 0f, 14.5f)));

            // Check Keycard_CentralLab & HidingCloset_Cap2
            var kc = GameObject.Find("Keycard_CentralLab");
            if (kc != null)
            {
                bool reach = CheckPointReachableByEye(kc.transform.position, 2.60f, out float minEye, out _);
                Collider[] ov = Physics.OverlapSphere(kc.transform.position, 0.05f, ~0, QueryTriggerInteraction.Ignore);
                sb.AppendLine($"  [KEYCARD_L1] Keycard_CentralLab pos={kc.transform.position} insideCol=[{FormatColliders(ov)}] reachable@2.6m={reach}(minEye={minEye:F2}m)");
            }
            var hc = GameObject.Find("HidingCloset_Cap2");
            if (hc != null)
            {
                Vector3 exitWorld = hc.transform.TransformPoint(new Vector3(0f, 0.05f, 0.95f));
                bool exitClear = CheckCapsuleClear(exitWorld, _playerEffectiveRadius, _playerStandHeight, out Collider[] eh, hc.transform);
                int colCount = hc.GetComponentsInChildren<Collider>(true).Length;
                sb.AppendLine($"  [HIDING_L1] HidingCloset_Cap2 pos={hc.transform.position} rotY={hc.transform.eulerAngles.y:F1} colliders={colCount} exitWorld={exitWorld} exitClear={exitClear} hits=[{FormatColliders(eh)}]");
            }
        }

        foreach (var c in corridors)
        {
            float dist = Vector3.Distance(c.a, c.b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / 0.35f));
            var blockers = new List<string>();
            for (int i = 0; i <= steps; i++)
            {
                Vector3 p = Vector3.Lerp(c.a, c.b, (float)i / steps);
                if (!CheckCapsuleClear(p + Vector3.up * 0.02f, _playerEffectiveRadius, _playerStandHeight, out Collider[] hits, null))
                {
                    blockers.Add($"({p.x:F1},{p.z:F1}):{FormatColliders(hits)}");
                }
            }
            sb.AppendLine($"  [CORRIDOR] {c.name,-30} clear={(blockers.Count == 0)} blockedPts={blockers.Count}/{(steps + 1)} {(blockers.Count > 0 ? "-> " + string.Join("; ", blockers.Take(4)) : "")}");
        }
    }

    // ------------------------- HELPERS -------------------------
    private static bool CheckCapsuleClear(Vector3 footPos, float radius, float height, out Collider[] hits, Transform ignoreRoot)
    {
        float margin = 0.02f;
        Vector3 p0 = footPos + Vector3.up * (radius + margin);
        Vector3 p1 = footPos + Vector3.up * Mathf.Max(radius + margin, height - radius - margin);
        Collider[] raw = Physics.OverlapCapsule(p0, p1, radius, ~0, QueryTriggerInteraction.Ignore);

        var filtered = new List<Collider>();
        foreach (var c in raw)
        {
            if (c == null) continue;
            if (ignoreRoot != null && IsSelfOrChild(c.transform, ignoreRoot)) continue;
            filtered.Add(c);
        }
        hits = filtered.ToArray();
        return hits.Length == 0;
    }

    private static bool CheckPointReachableByEye(Vector3 targetPos, float maxEyeDist, out float minEyeDist, out Vector3 bestStandPos)
    {
        minEyeDist = float.MaxValue;
        bestStandPos = Vector3.zero;

        // Sample ring of stand points around targetPos in XZ plane (0.35m .. maxEyeDist)
        for (float r = 0.35f; r <= 2.4f; r += 0.15f)
        {
            for (int deg = 0; deg < 360; deg += 20)
            {
                float rad = deg * Mathf.Deg2Rad;
                Vector3 candidate = new Vector3(targetPos.x + Mathf.Cos(rad) * r, targetPos.y + 0.6f, targetPos.z + Mathf.Sin(rad) * r);
                if (!Physics.Raycast(candidate, Vector3.down, out RaycastHit fh, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                Vector3 foot = new Vector3(candidate.x, fh.point.y, candidate.z);
                if (!CheckCapsuleClear(foot, _playerEffectiveRadius, _playerStandHeight, out _, null))
                    continue;

                Vector3 eye = foot + Vector3.up * _playerStandEyeY;
                float d = Vector3.Distance(eye, targetPos);
                if (d < minEyeDist)
                {
                    // Verify unobstructed line of sight from eye to targetPos
                    Vector3 toT = targetPos - eye;
                    bool blocked = Physics.Raycast(eye, toT.normalized, out RaycastHit losHit, Mathf.Max(0.01f, d - 0.12f), ~0, QueryTriggerInteraction.Ignore);
                    if (!blocked)
                    {
                        minEyeDist = d;
                        bestStandPos = foot;
                    }
                }
            }
        }
        return minEyeDist <= maxEyeDist;
    }

    private static float RayDist(Vector3 origin, Vector3 dir, float maxDist, out string hitName)
    {
        if (Physics.Raycast(origin, dir, out RaycastHit hit, maxDist, ~0, QueryTriggerInteraction.Ignore))
        {
            hitName = FormatHitName(hit.collider);
            return hit.distance;
        }
        hitName = "open";
        return maxDist;
    }

    private static void DisablePlayerCollidersTemporarily(GameObject playerObj, out List<Collider> disabled)
    {
        disabled = new List<Collider>();
        if (playerObj == null) return;
        foreach (var c in playerObj.GetComponentsInChildren<Collider>(true))
        {
            if (c.enabled)
            {
                c.enabled = false;
                disabled.Add(c);
            }
        }
        Physics.SyncTransforms();
    }

    private static void SetCollidersEnabled(Collider[] cols, bool enabled)
    {
        foreach (var c in cols)
            if (c != null) c.enabled = enabled;
    }

    private static bool IsSelfOrChild(Transform t, Transform root)
    {
        return t == root || t.IsChildOf(root);
    }

    private static string FormatHitName(Collider c)
    {
        if (c == null) return "null";
        if (c.transform.parent != null && (c.name == "DoorLeaf" || c.name == "default" || c.name == "Panel"))
            return c.transform.parent.name + "/" + c.name;
        return c.name;
    }

    private static string FormatColliders(Collider[] cols)
    {
        if (cols == null || cols.Length == 0) return "";
        return string.Join(", ", cols.Select(FormatHitName).Distinct());
    }

    private static string VecToCardinal(Vector3 v)
    {
        v.y = 0f;
        if (v.sqrMagnitude < 0.001f) return "?";
        v.Normalize();
        if (Mathf.Abs(v.x) > Mathf.Abs(v.z))
            return v.x > 0 ? "+X(East)" : "-X(West)";
        return v.z > 0 ? "+Z(North)" : "-Z(South)";
    }

    private static float GetFloat(SerializedObject so, string prop, float fallback)
    {
        var p = so.FindProperty(prop);
        return p != null ? p.floatValue : fallback;
    }

    private static bool GetBool(SerializedObject so, string prop, bool fallback)
    {
        var p = so.FindProperty(prop);
        return p != null ? p.boolValue : fallback;
    }

    private static string GetString(SerializedObject so, string prop)
    {
        var p = so.FindProperty(prop);
        return p != null ? p.stringValue : string.Empty;
    }

    private static Vector3 GetVec3(SerializedObject so, string prop, Vector3 fallback)
    {
        var p = so.FindProperty(prop);
        return p != null ? p.vector3Value : fallback;
    }

    private static T GetObjRef<T>(SerializedObject so, string prop) where T : UnityEngine.Object
    {
        var p = so.FindProperty(prop);
        return p != null ? p.objectReferenceValue as T : null;
    }
}
