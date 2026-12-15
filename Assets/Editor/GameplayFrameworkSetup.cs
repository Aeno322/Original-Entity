using System.Collections.Generic;
using System.IO;
using Bodycam.Gameplay;
using Bodycam.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bodycam.EditorTools
{
    /// <summary>
    /// Builds the technical Gameplay_Test laboratory: a functional, art-free scene
    /// with one of every framework element, all references wired, a runtime NavMesh
    /// and the player prefab extended with the gameplay modules.
    ///
    /// Menu: Tools/Bodycam/4. Create Gameplay Test Lab
    /// Batch: -executeMethod Bodycam.EditorTools.GameplayFrameworkSetup.BuildGameplayLab
    /// </summary>
    public static class GameplayFrameworkSetup
    {
        private const string ScenePath = "Assets/Scenes/Gameplay_Test.unity";
        private const string ItemsFolder = "Assets/Gameplay/Items";
        private const string ObjectivesFolder = "Assets/Gameplay/Objectives";
        private const string ProfilesFolder = "Assets/Gameplay/AI";
        private const string AudioFolder = "Assets/Gameplay/Audio";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string FlashlightPrefabPath = "Assets/Prefabs/Gameplay_Flashlight.prefab";
        private const string GeneratedTestRoot = "Assets/Generated/TestScenes";
        private const string TestMatFolder = GeneratedTestRoot + "/Materials";
        private const string TestMaskFolder = GeneratedTestRoot + "/Textures";
        private const string TestProbeFolder = GeneratedTestRoot + "/Probes";

        private static Material _matBase;
        private static Material _matInteract;
        private static Material _matHazard;
        private static Material _matPower;

        [MenuItem("Tools/Bodycam/4. Create Gameplay Test Lab")]
        public static void BuildMenu()
        {
            BuildGameplayLab();
        }

        public static void BuildGameplayLab()
        {
            EnsureFolder("Assets/Gameplay");
            EnsureFolder(ItemsFolder);
            EnsureFolder(ObjectivesFolder);
            EnsureFolder(ProfilesFolder);
            EnsureFolder(AudioFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder("Assets/Scenes");
            OriginalEntityGfxPipeline.ConfigureProjectTextures();
            EnsureDevGridMaterials();

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
                Debug.LogWarning("[Gameplay] Player prefab missing. Run Tools/Bodycam/1. Create Player Prefab first.");

            AudioClip beep = EnsureTone("test_beep", 660f, 0.6f);
            AudioClip alarm = EnsureTone("test_alarm", 220f, 1.2f);
            GameObject flashlightPrefab = EnsureFlashlightPrefab();
            ItemDefinition keycard = EnsureItem("keycard_security", "Tarjeta de seguridad", ItemCategory.Card,
                "Credencial de prueba para el laboratorio.");
            ItemDefinition fuse = EnsureItem("fuse_15a", "Fusible 15A", ItemCategory.Tool,
                "Fusible compatible con la caja del laboratorio.");
            ItemDefinition battery = EnsureItem("battery_cell", "Batería recargable", ItemCategory.Consumable,
                "Pila compatible con dispositivos portátiles.", stackable: true, maxStack: 4);
            ItemDefinition flashlight = EnsureItem("flashlight", "Linterna", ItemCategory.Device,
                "Dispositivo portátil con batería.", canUse: true, equipped: flashlightPrefab);
            ItemDefinition report = EnsureItem("doc_report", "Informe técnico", ItemCategory.Document,
                "Documento de prueba del laboratorio.");

            AIProfile guardProfile = EnsureGuardProfile();
            List<ObjectiveDefinition> objectives = EnsureObjectives();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = OriginalEntityGfxPipeline.Hex("#48555C");
            RenderSettings.ambientEquatorColor = OriginalEntityGfxPipeline.Hex("#3A464C");
            RenderSettings.ambientGroundColor = OriginalEntityGfxPipeline.Hex("#262E32");
            RenderSettings.fog = false;

            GameObject environment = new GameObject("LAB_Environment");
            BuildRoom(environment.transform);

            GameObject systems = new GameObject("LAB_Systems");
            BuildPower(systems.transform);
            BuildManagers(systems.transform, alarm);
            BuildObjectives(systems.transform, objectives);

            GameObject player = BuildPlayer();
            BuildItems(environment.transform, keycard, fuse, battery, flashlight, report);
            BuildDoorsAndLock(environment.transform);
            BuildContainersAndDocuments(environment.transform, report, beep);
            BuildTerminal(environment.transform);
            BuildCctv(environment.transform);
            BuildSensors(environment.transform, alarm);
            BuildPuzzles(environment.transform);
            BuildPhysicsProps(environment.transform);
            BuildAi(environment.transform, guardProfile);

            // Runtime NavMesh builder must exist once per scene.
            GameObject navmesh = new GameObject("LAB_NavMeshBuilder");
            RuntimeNavMeshBuilder builder = navmesh.AddComponent<RuntimeNavMeshBuilder>();
            Set(builder, "boundsCenter", new Vector3(0f, 5f, 0f));
            Set(builder, "boundsSize", new Vector3(80f, 30f, 80f));

            GameObject checkpoint = CreateCube("LAB_Checkpoint", environment.transform,
                new Vector3(-3.5f, 1f, -8f), new Vector3(1.2f, 2f, 0.3f));
            ApplyMat(checkpoint, _matInteract);
            checkpoint.AddComponent<Checkpoint>();
            checkpoint.AddComponent<UniqueId>();

            BuildVisualPolishAndProbes(environment.transform);

            // Some Unity import orders serialize added components without a valid
            // MonoScript reference. Repair every script reference explicitly before
            // saving so the scene never contains missing scripts.
            GameObject[] sceneRoots = scene.GetRootGameObjects();
            for (int i = 0; i < sceneRoots.Length; i++)
                FixScripts(sceneRoots[i]);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Gameplay] Gameplay_Test lab created at " + ScenePath +
                      ". Player: " + (player != null ? player.name : "missing") +
                      ". Elements: room, ramp, ladder, crouch gap, doors, lock, power, terminal, CCTV, sensors, AI, puzzles, UI.");
        }

        // ---------------------------------------------------------------- room

        private static void BuildRoom(Transform parent)
        {
            GameObject floor = CreateCube("LAB_Floor", parent, new Vector3(0f, -0.5f, 0f),
                new Vector3(36f, 1f, 30f));
            AddSurface(floor, SurfaceType.Concrete);
            ApplyMat(floor, _matBase);

            ApplyMat(CreateCube("LAB_Wall_N", parent, new Vector3(0f, 2.1f, 15f), new Vector3(36f, 4.2f, 0.5f)), _matBase);
            ApplyMat(CreateCube("LAB_Wall_S", parent, new Vector3(0f, 2.1f, -15f), new Vector3(36f, 4.2f, 0.5f)), _matBase);
            ApplyMat(CreateCube("LAB_Wall_E", parent, new Vector3(18f, 2.1f, 0f), new Vector3(0.5f, 4.2f, 30f)), _matBase);
            ApplyMat(CreateCube("LAB_Wall_W", parent, new Vector3(-18f, 2.1f, 0f), new Vector3(0.5f, 4.2f, 30f)), _matBase);

            // Ceiling keeps the lab enclosed; lights are placed below it.
            ApplyMat(CreateCube("LAB_Ceiling", parent, new Vector3(0f, 4.2f, 0f), new Vector3(36f, 0.3f, 30f)), _matBase);

            // Archive room (x -18..-6, z 6..15) with a doorway at z=6, full height 4.2m to meet ceiling.
            ApplyMat(CreateCube("LAB_Archive_East", parent, new Vector3(-6f, 2.1f, 10.5f), new Vector3(0.4f, 4.2f, 9f)), _matBase);
            ApplyMat(CreateCube("LAB_Archive_West", parent, new Vector3(-18f, 2.1f, 6.5f), new Vector3(0.4f, 4.2f, 7f)), _matBase);
            ApplyMat(CreateCube("LAB_Archive_South_A", parent, new Vector3(-14f, 2.1f, 6f), new Vector3(8f, 4.2f, 0.4f)), _matBase);
            ApplyMat(CreateCube("LAB_Archive_South_B", parent, new Vector3(-7.4f, 2.1f, 6f), new Vector3(2.8f, 4.2f, 0.4f)), _matBase);

            // Ramp up to the raised platform (aligned at X=7.3 for >= 1.3m overlap with LAB_Platform X=7..13).
            GameObject ramp = CreateCube("LAB_Ramp", parent, new Vector3(7.3f, 1.02f, 8.5f), new Vector3(2.6f, 0.3f, 6.4f),
                Quaternion.Euler(-23f, 0f, 0f));
            AddSurface(ramp, SurfaceType.Metal);
            ApplyMat(ramp, _matPower);
            ApplyMat(CreateCube("LAB_Platform", parent, new Vector3(10f, 2.2f, 11f), new Vector3(6f, 0.35f, 5f)), _matBase);
            ApplyMat(CreateCube("LAB_Platform_Support", parent, new Vector3(10f, 1.1f, 11f), new Vector3(1f, 2.2f, 1f)), _matBase);

            // Ladder to the platform (trigger volume + visual).
            GameObject ladder = CreateCube("LAB_Ladder", parent, new Vector3(10f, 1.6f, 8.1f),
                new Vector3(0.9f, 3.3f, 0.2f));
            ladder.GetComponent<BoxCollider>().isTrigger = true;
            Object.DestroyImmediate(ladder.GetComponent<MeshRenderer>());
            LadderVolume volume = ladder.AddComponent<LadderVolume>();
            Set(volume, "topExitOffset", new Vector3(0f, 0.35f, 0.8f));
            GameObject ladderVisual = CreateCube("LAB_LadderVisual", parent, new Vector3(10f, 1.6f, 8.25f),
                new Vector3(0.75f, 3.2f, 0.08f));
            ApplyMat(ladderVisual, _matPower);
            Object.DestroyImmediate(ladderVisual.GetComponent<Collider>());

            // Low beam for crouching (bottomY = 1.65 - 0.175 = 1.475m: blocks standing 1.80m, passes crouched 1.15m).
            ApplyMat(CreateCube("LAB_CrouchGap", parent, new Vector3(-12f, 1.65f, -4f), new Vector3(5f, 0.35f, 3f)), _matHazard);
            ApplyMat(CreateCube("LAB_CrouchPost_A", parent, new Vector3(-14.4f, 1.15f, -5.5f), new Vector3(0.3f, 2.3f, 0.3f)), _matBase);
            ApplyMat(CreateCube("LAB_CrouchPost_B", parent, new Vector3(-9.6f, 1.15f, -5.5f), new Vector3(0.3f, 2.3f, 0.3f)), _matBase);

            // Small prop table used by the terminal and documents.
            ApplyMat(CreateCube("LAB_Desk", parent, new Vector3(-12f, 0.45f, 10.5f), new Vector3(2.6f, 0.9f, 1.2f)), _matInteract);

            DirectionalLight(parent);
        }

        private static void DirectionalLight(Transform parent)
        {
            GameObject lightObject = new GameObject("LAB_DirectionalLight");
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.45f;
            light.color = OriginalEntityGfxPipeline.Hex("#D8DCD6");
            light.shadows = LightShadows.Soft;
        }

        // -------------------------------------------------------------- player

        private static GameObject BuildPlayer()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            GameObject player = prefab != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(prefab)
                : new GameObject("Player");
            player.name = "Player";
            player.transform.position = new Vector3(0f, 0.15f, -12f);
            player.transform.rotation = Quaternion.identity;

            PlayerInputHandler input = player.GetComponent<PlayerInputHandler>();
            PlayerMovement movement = player.GetComponent<PlayerMovement>();
            PlayerJump jump = player.GetComponent<PlayerJump>();
            PlayerCrouch crouch = player.GetComponent<PlayerCrouch>();
            PlayerPhysics physics = player.GetComponent<PlayerPhysics>();
            PlayerStamina stamina = player.GetComponent<PlayerStamina>();
            PlayerCamera playerCamera = player.GetComponentInChildren<PlayerCamera>(true);
            Camera camera = player.GetComponentInChildren<Camera>(true);
            Transform cameraPivot = camera != null ? camera.transform.parent : player.transform;

            PlayerContext context = player.GetComponent<PlayerContext>();
            if (context == null)
                context = player.AddComponent<PlayerContext>();
            Inventory inventory = player.GetComponent<Inventory>() ?? player.AddComponent<Inventory>();
            EquipmentController equipment = player.GetComponent<EquipmentController>() ?? player.AddComponent<EquipmentController>();
            PlayerHealth health = player.GetComponent<PlayerHealth>() ?? player.AddComponent<PlayerHealth>();
            PlayerHiding hiding = player.GetComponent<PlayerHiding>() ?? player.AddComponent<PlayerHiding>();
            InteractionScanner scanner = player.GetComponent<InteractionScanner>() ?? player.AddComponent<InteractionScanner>();
            player.AddComponent<ExaminationController>();
            GrabController grab = player.GetComponent<GrabController>() ?? player.AddComponent<GrabController>();
            player.AddComponent<PlayerPush>();
            player.AddComponent<PlayerLadder>();
            player.AddComponent<FearSystem>();
            player.AddComponent<SaveHotkeys>();
            player.AddComponent<PlayerStateSaver>();
            player.AddComponent<UniqueId>();

            if (stamina == null)
                stamina = player.AddComponent<PlayerStamina>();

            Set(context, "playerCamera", camera);
            Set(context, "input", input);
            Set(context, "inventory", inventory);
            Set(context, "equipment", equipment);
            Set(context, "health", health);
            Set(context, "stamina", stamina);
            Set(context, "hiding", hiding);
            Set(context, "playerCameraController", playerCamera);

            Set(equipment, "inventory", inventory);
            Set(equipment, "input", input);
            Set(equipment, "playerContext", context);
            Set(equipment, "handAnchor", camera != null ? camera.transform : player.transform);

            Set(hiding, "player", context);
            Set(hiding, "input", input);
            Set(hiding, "movement", movement);
            Set(hiding, "jump", jump);
            Set(hiding, "crouch", crouch);
            Set(hiding, "physics", physics);
            Set(hiding, "cameraPivot", cameraPivot);

            Set(scanner, "player", context);
            Set(scanner, "input", input);
            Set(scanner, "playerCamera", camera);
            Set(scanner, "maxDistance", 2.8f);

            Set(grab, "player", context);
            Set(grab, "input", input);

            PlayerPush push = player.GetComponent<PlayerPush>();
            Set(push, "player", context);
            Set(push, "input", input);
            Set(push, "view", camera != null ? camera.transform : player.transform);
            Set(push, "controller", player.GetComponent<CharacterController>());

            PlayerLadder ladder = player.GetComponent<PlayerLadder>();
            Set(ladder, "input", input);
            Set(ladder, "physics", physics);
            Set(ladder, "view", camera != null ? camera.transform : player.transform);

            FearSystem fear = player.GetComponent<FearSystem>();
            Set(fear, "player", context);

            inventory.Configure(12, false, 40f);
            health.Configure(100f, 100f);
            stamina.Configure(100f, 14f, 18f, 1.1f);
            return player;
        }

        // --------------------------------------------------------------- items

        private static void BuildItems(Transform parent, ItemDefinition keycard, ItemDefinition fuse,
            ItemDefinition battery, ItemDefinition flashlight, ItemDefinition report)
        {
            CreatePickup("LAB_Pickup_Keycard", parent, new Vector3(-4f, 0.45f, -6f), keycard,
                new Vector3(0.35f, 0.05f, 0.24f), PrimitiveType.Cube);
            CreatePickup("LAB_Pickup_Fuse", parent, new Vector3(12f, 0.35f, 7.5f), fuse,
                new Vector3(0.18f, 0.3f, 0.18f), PrimitiveType.Cylinder);
            CreatePickup("LAB_Pickup_Battery", parent, new Vector3(10.5f, 0.35f, 7.5f), battery,
                new Vector3(0.16f, 0.28f, 0.16f), PrimitiveType.Cylinder);
            CreatePickup("LAB_Pickup_Flashlight", parent, new Vector3(8.5f, 0.35f, 7.5f), flashlight,
                new Vector3(0.2f, 0.2f, 0.55f), PrimitiveType.Cube);

            GameObject reportPickup = CreatePickup("LAB_Pickup_Report", parent, new Vector3(-11f, 1f, 10.5f),
                report, new Vector3(0.4f, 0.05f, 0.3f), PrimitiveType.Cube);
            reportPickup.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
        }

        private static GameObject CreatePickup(string name, Transform parent, Vector3 position, ItemDefinition item,
            Vector3 scale, PrimitiveType type)
        {
            GameObject pickup = GameObject.CreatePrimitive(type);
            pickup.name = name;
            pickup.transform.SetParent(parent, false);
            pickup.transform.localPosition = position;
            pickup.transform.localScale = scale;
            ApplyMat(pickup, _matInteract);
            pickup.AddComponent<UniqueId>();
            ItemPickup component = pickup.AddComponent<ItemPickup>();
            component.Configure(item, 1);
            return pickup;
        }

        // --------------------------------------------------------------- doors

        private static void BuildDoorsAndLock(Transform parent)
        {
            // Card-locked archive door (pivot at Z=6.23 clears LAB_Archive_South_A Z=5.8..6.2 cleanly through 92°).
            GameObject cardDoor = new GameObject("LAB_Door_Archive");
            cardDoor.transform.SetParent(parent, false);
            cardDoor.transform.localPosition = new Vector3(-10f, 0f, 6.23f);
            GameObject hinge = new GameObject("Hinge");
            hinge.transform.SetParent(cardDoor.transform, false);
            ApplyMat(CreateCube("Panel", hinge.transform, new Vector3(0.6f, 1.05f, 0f),
                new Vector3(1.2f, 2.1f, 0.12f)), _matHazard);
            AccessLock cardLock = cardDoor.AddComponent<AccessLock>();
            cardLock.Configure("lock_card", AccessKind.Key, string.Empty, "keycard_security");
            HingeDoor hingeDoor = cardDoor.AddComponent<HingeDoor>();
            hingeDoor.Configure(hinge.transform, "door_card", 92f);
            Set(hingeDoor, "displayName", "Puerta del archivo");
            Set(hingeDoor, "accessLock", cardLock);
            Set(hingeDoor, "startsLocked", true);
            Set(hingeDoor, "invertDirection", true);
            cardDoor.AddComponent<UniqueId>();

            // Powered sliding door, controlled by the main circuit.
            GameObject poweredDoor = new GameObject("LAB_Door_Powered");
            poweredDoor.transform.SetParent(parent, false);
            poweredDoor.transform.localPosition = new Vector3(13f, 0f, 2f);
            GameObject moving = CreateCube("MovingPart", poweredDoor.transform, new Vector3(0.75f, 1.1f, 0f),
                new Vector3(1.5f, 2.2f, 0.14f));
            ApplyMat(moving, _matPower);
            SlidingDoor sliding = poweredDoor.AddComponent<SlidingDoor>();
            sliding.Configure(moving.transform, "door_powered", 1.5f, Vector3.right);
            Set(sliding, "displayName", "Puerta automática");
            Set(sliding, "requiresPower", true);
            Set(sliding, "circuitId", "main");
            Set(sliding, "startsLocked", false);
            poweredDoor.AddComponent<UniqueId>();

            // Non-powered hinge door for simple movement tests.
            GameObject plainDoor = new GameObject("LAB_Door_Plain");
            plainDoor.transform.SetParent(parent, false);
            plainDoor.transform.localPosition = new Vector3(-2f, 0f, 12f);
            GameObject plainHinge = new GameObject("Hinge");
            plainHinge.transform.SetParent(plainDoor.transform, false);
            ApplyMat(CreateCube("Panel", plainHinge.transform, new Vector3(0.55f, 1.05f, 0f),
                new Vector3(1.1f, 2.1f, 0.12f)), _matInteract);
            HingeDoor plain = plainDoor.AddComponent<HingeDoor>();
            plain.Configure(plainHinge.transform, "door_plain", 88f);
            Set(plain, "displayName", "Puerta de paso");
            Set(plain, "startsLocked", false);
            plainDoor.AddComponent<UniqueId>();
        }

        // ---------------------------------------------------------- containers

        private static void BuildContainersAndDocuments(Transform parent, ItemDefinition report, AudioClip beep)
        {
            // Drawer with stored items.
            GameObject drawer = CreateCube("LAB_Drawer", parent, new Vector3(-8f, 0.8f, -8f),
                new Vector3(1.4f, 0.9f, 0.9f));
            StorageContainer drawerStorage = drawer.AddComponent<StorageContainer>();
            drawerStorage.Configure("Cajón de herramientas", 4, new List<StoredItem>
            {
                new StoredItem { itemId = "battery_cell", quantity = 2 },
                new StoredItem { itemId = "fuse_15a", quantity = 1 }
            });
            Drawer drawerComponent = drawer.AddComponent<Drawer>();
            GameObject drawerFront = CreateCube("MovingFront", drawer.transform, new Vector3(0f, 0f, 0.46f),
                new Vector3(1.35f, 0.75f, 0.08f));
            Set(drawerComponent, "movingPart", drawerFront.transform);
            Set(drawerComponent, "storage", drawerStorage);
            Set(drawerComponent, "travel", 0.45f);
            drawer.AddComponent<UniqueId>();

            // Open crate container.
            GameObject crate = CreateCube("LAB_Crate", parent, new Vector3(4f, 0.5f, -9f),
                new Vector3(1.2f, 1f, 1.2f));
            StorageContainer crateStorage = crate.AddComponent<StorageContainer>();
            crateStorage.Configure("Caja de suministros", 6, new List<StoredItem>
            {
                new StoredItem { itemId = "battery_cell", quantity = 1 },
                new StoredItem { itemId = "keycard_security", quantity = 1 }
            });
            ContainerInteractable crateInteractable = crate.AddComponent<ContainerInteractable>();
            GameObject lid = CreateCube("Lid", crate.transform, new Vector3(0f, 0.55f, 0f),
                new Vector3(1.2f, 0.1f, 1.2f));
            Set(crateInteractable, "storage", crateStorage);
            Set(crateInteractable, "lid", lid.transform);
            crate.AddComponent<UniqueId>();

            // Hiding cabinet (interaction is the hiding spot; storage is separate).
            GameObject cabinet = CreateCube("LAB_HidingCabinet", parent, new Vector3(8f, 1f, -6f),
                new Vector3(1.4f, 2f, 0.9f));
            GameObject hidePoint = new GameObject("HidePoint");
            hidePoint.transform.SetParent(cabinet.transform, false);
            hidePoint.transform.localPosition = new Vector3(0f, 0f, 0f);
            GameObject exitPoint = new GameObject("ExitPoint");
            exitPoint.transform.SetParent(cabinet.transform, false);
            // Parent LAB_HidingCabinet has pos.y=1.0, scale.y=2.0 -> localPosition.y=-0.475 puts world Y at +0.05m!
            exitPoint.transform.localPosition = new Vector3(0f, -0.475f, -1.1f);
            HidingSpot spot = cabinet.AddComponent<HidingSpot>();
            Set(spot, "displayName", "Armario de pruebas");
            Set(spot, "hidePosition", hidePoint.transform);
            Set(spot, "cameraAnchor", hidePoint.transform);
            Set(spot, "exitPoint", exitPoint.transform);
            Set(spot, "visibilityFactor", 0f);
            Set(spot, "blockSound", true);
            cabinet.AddComponent<UniqueId>();

            StorageContainer cabinetStorage = cabinet.AddComponent<StorageContainer>();
            cabinetStorage.Configure("Armario", 3, new List<StoredItem>
            {
                new StoredItem { itemId = "battery_cell", quantity = 1 }
            });

            // Readable document on the archive desk.
            GameObject document = CreateCube("LAB_Document", parent, new Vector3(-12.6f, 1f, 10.6f),
                new Vector3(0.4f, 0.04f, 0.3f));
            ReadableDocument readable = document.AddComponent<ReadableDocument>();
            readable.Configure("doc_lab_report", "Informe del laboratorio", new List<string>
            {
                "Documento técnico de validación. Página 1: sistemas de energía, puertas y sensores.",
                "Página 2: la tarjeta de seguridad abre el archivo. El fusible restaura la iluminación.",
                "Página 3: el terminal acepta el comando 'login 4321' para la sesión de pruebas."
            }, report);
            document.AddComponent<UniqueId>();

            // Audio log on a small recorder.
            GameObject recorder = CreateCube("LAB_AudioLog", parent, new Vector3(-11.2f, 1f, 10.2f),
                new Vector3(0.25f, 0.12f, 0.4f));
            AudioSource source = recorder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            AudioLogPlayer log = recorder.AddComponent<AudioLogPlayer>();
            Set(log, "source", source);
            Set(log, "clip", beep);
            Set(log, "displayName", "Grabadora de pruebas");
            Set(log, "transcript", "[Registro de prueba] Sistema de audio del laboratorio.");
            recorder.AddComponent<UniqueId>();
        }

        // -------------------------------------------------------------- terminal

        private static void BuildTerminal(Transform parent)
        {
            GameObject terminal = CreateCube("LAB_Terminal", parent, new Vector3(-12f, 1.15f, 10.5f),
                new Vector3(0.85f, 0.55f, 0.15f));
            ComputerTerminal computer = terminal.AddComponent<ComputerTerminal>();
            VirtualFileSystem files = new VirtualFileSystem();
            files.Configure(new List<VirtualFile>
            {
                new VirtualFile
                {
                    name = "registro.txt", path = "/", locked = false, permission = 1,
                    content = "Registro de validación: energía, puertas, CCTV y objetivos operativos."
                },
                new VirtualFile
                {
                    name = "seguridad.txt", path = "/", locked = true, requiredPermission = 2, permission = 2,
                    content = "Código de prueba del panel: 1971. La tarjeta abre el archivo."
                },
                new VirtualFile
                {
                    name = "servidores", path = "/", isFolder = true, locked = false, permission = 1,
                    content = "Carpeta de servicios."
                }
            }, 2);
            computer.Configure(files, "terminal_lab", true, "4321");
            Set(computer, "displayName", "Terminal del laboratorio");
            Set(computer, "circuitId", "main");
            terminal.AddComponent<UniqueId>();

            // Server rack next to the terminal.
            GameObject server = CreateCube("LAB_Server", parent, new Vector3(-14f, 1.1f, 10.5f),
                new Vector3(0.7f, 1.8f, 0.6f));
            ServerRack rack = server.AddComponent<ServerRack>();
            Set(rack, "displayName", "Servidor de pruebas");
            Set(rack, "services", new List<string> { "cctv", "files", "access" });
            server.AddComponent<UniqueId>();
        }

        // ----------------------------------------------------------------- cctv

        private static void BuildCctv(Transform parent)
        {
            GameObject cameraRoot = new GameObject("LAB_CctvCamera");
            cameraRoot.transform.SetParent(parent, false);
            cameraRoot.transform.localPosition = new Vector3(-8f, 3.2f, 3f);
            cameraRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            GameObject pan = new GameObject("PanPivot");
            pan.transform.SetParent(cameraRoot.transform, false);
            GameObject tilt = new GameObject("TiltPivot");
            tilt.transform.SetParent(pan.transform, false);

            GameObject cameraObject = new GameObject("FeedCamera");
            cameraObject.transform.SetParent(tilt.transform, false);
            cameraObject.transform.localPosition = Vector3.zero;
            Camera feedCamera = cameraObject.AddComponent<Camera>();
            feedCamera.fieldOfView = 55f;
            feedCamera.nearClipPlane = 0.1f;
            feedCamera.farClipPlane = 80f;
            feedCamera.depth = -2f;
            feedCamera.clearFlags = CameraClearFlags.SolidColor;
            feedCamera.backgroundColor = new Color(0.02f, 0.03f, 0.04f);

            SecurityCamera securityCamera = cameraRoot.AddComponent<SecurityCamera>();
            Set(securityCamera, "displayName", "Cámara del laboratorio");
            Set(securityCamera, "circuitId", "cctv");
            Set(securityCamera, "renderCamera", feedCamera);
            Set(securityCamera, "panPivot", pan.transform);
            Set(securityCamera, "tiltPivot", tilt.transform);
            cameraRoot.AddComponent<UniqueId>();

            GameObject monitor = CreateCube("LAB_CctvMonitor", parent, new Vector3(3f, 1.1f, -3f),
                new Vector3(1.2f, 0.8f, 0.2f));
            CameraMonitor cameraMonitor = monitor.AddComponent<CameraMonitor>();
            Set(cameraMonitor, "displayName", "Monitor de vigilancia");
            Set(cameraMonitor, "circuitId", "cctv");
            Set(cameraMonitor, "cameras", new List<SecurityCamera> { securityCamera });
            monitor.AddComponent<UniqueId>();
        }

        // -------------------------------------------------------------- sensors

        private static void BuildSensors(Transform parent, AudioClip alarmClip)
        {
            GameObject sensorObject = CreateCube("LAB_MotionSensor", parent, new Vector3(0f, 3.4f, -2f),
                new Vector3(0.35f, 0.2f, 0.35f));
            sensorObject.GetComponent<BoxCollider>().enabled = false;
            MotionSensor sensor = sensorObject.AddComponent<MotionSensor>();
            Set(sensor, "sensorId", "motion_hall");
            Set(sensor, "displayName", "Sensor de movimiento del hall");
            Set(sensor, "circuitId", "security");
            Set(sensor, "range", 9f);
            Set(sensor, "ignoreCrouchedPlayer", true);
            sensorObject.AddComponent<UniqueId>();

            GameObject alarmObject = new GameObject("LAB_AlarmSystem");
            alarmObject.transform.SetParent(parent, false);
            alarmObject.transform.localPosition = new Vector3(0f, 2.5f, -2f);
            AudioSource siren = alarmObject.AddComponent<AudioSource>();
            siren.playOnAwake = false;
            siren.spatialBlend = 1f;
            GameObject strobe = new GameObject("Strobe");
            strobe.transform.SetParent(alarmObject.transform, false);
            Light strobeLight = strobe.AddComponent<Light>();
            strobeLight.type = LightType.Point;
            strobeLight.range = 6f;
            strobeLight.intensity = 0f;
            strobeLight.color = new Color(1f, 0.1f, 0.05f);

            AlarmSystem alarm = alarmObject.AddComponent<AlarmSystem>();
            Set(alarm, "alarmId", "alarm_lab");
            Set(alarm, "displayName", "Alarma del laboratorio");
            Set(alarm, "linkedSensorIds", new List<string> { "motion_hall" });
            Set(alarm, "sirenSource", siren);
            Set(alarm, "sirenClip", alarmClip);
            Set(alarm, "strobeLights", new List<Light> { strobeLight });
            alarmObject.AddComponent<UniqueId>();

            GameObject panel = CreateCube("LAB_AlarmPanel", parent, new Vector3(0f, 1.3f, -4.8f),
                new Vector3(0.4f, 0.5f, 0.15f));
            AlarmPanel alarmPanel = panel.AddComponent<AlarmPanel>();
            Set(alarmPanel, "alarm", alarm);
            Set(alarmPanel, "displayName", "Panel de alarma");

            // Manual camera event button (decorative collider already provided by the cube).
            CreateCube("LAB_CctvEventButton", parent, new Vector3(3f, 1.5f, -3f),
                new Vector3(0.25f, 0.25f, 0.25f));
        }

        // --------------------------------------------------------------- puzzles

        private static void BuildPuzzles(Transform parent)
        {
            GameObject puzzleObject = new GameObject("LAB_SequencePuzzle");
            puzzleObject.transform.SetParent(parent, false);
            SequencePuzzle sequence = puzzleObject.AddComponent<SequencePuzzle>();
            Set(sequence, "puzzleId", "sequence_01");
            Set(sequence, "displayName", "Secuencia de validación");
            Set(sequence, "sequence", new List<string> { "A", "B", "C" });
            Set(sequence, "resetOnWrong", true);
            Set(sequence, "objectiveId", "obj_system");
            puzzleObject.AddComponent<UniqueId>();

            Vector3[] positions =
            {
                new Vector3(-9f, 1.2f, 0f),
                new Vector3(-7.5f, 1.2f, 0f),
                new Vector3(-6f, 1.2f, 0f)
            };
            string[] labels = { "A", "B", "C" };
            for (int i = 0; i < labels.Length; i++)
            {
                GameObject button = CreateCube("LAB_PuzzleButton_" + labels[i], parent, positions[i],
                    new Vector3(0.3f, 0.3f, 0.3f));
                PuzzleButton puzzleButton = button.AddComponent<PuzzleButton>();
                puzzleButton.Configure(sequence, labels[i]);
            }

            GameObject keypad = CreateCube("LAB_CodePuzzle", parent, new Vector3(11.5f, 1.3f, 2f),
                new Vector3(0.35f, 0.5f, 0.15f));
            CodePuzzle codePuzzle = keypad.AddComponent<CodePuzzle>();
            codePuzzle.Configure("code_01", "1971");
            Set(codePuzzle, "displayName", "Teclado del laboratorio");
            Set(codePuzzle, "objectiveId", "obj_code");
            keypad.AddComponent<UniqueId>();

            // Lever that toggles the CCTV circuit (demonstrates actuators).
            GameObject lever = CreateCube("LAB_Lever", parent, new Vector3(-5f, 1.2f, 3f),
                new Vector3(0.2f, 0.8f, 0.2f));
            MechanismLever mechanism = lever.AddComponent<MechanismLever>();
            Set(mechanism, "displayName", "Palanca de CCTV");
            Set(mechanism, "puzzleId", "lever_cctv");
            PowerManager manager = Object.FindFirstObjectByType<PowerManager>();
            if (manager != null)
            {
                PowerCircuit cctv = manager.GetCircuit("cctv");
                mechanism.Configure(cctv, null, "lever_cctv");
            }
        }

        // ---------------------------------------------------------------- physics

        private static void BuildPhysicsProps(Transform parent)
        {
            // Light crate: can be grabbed/ dragged with the grab module.
            GameObject grabbable = CreateCube("LAB_Crate_Grabbable", parent,
                new Vector3(6f, 0.3f, -4f), new Vector3(0.6f, 0.6f, 0.6f));
            PhysicalObject grabPhysical = grabbable.AddComponent<PhysicalObject>();
            Set(grabPhysical, "mass", 5f);
            Set(grabPhysical, "isPushable", true);
            Set(grabPhysical, "isGrabbable", true);
            Set(grabPhysical, "maxGrabMass", 14f);
            GrabbableInteractable grabbableInteractable = grabbable.AddComponent<GrabbableInteractable>();
            Set(grabbableInteractable, "physical", grabPhysical);
            Set(grabbableInteractable, "displayName", "Caja ligera");
            grabbable.AddComponent<UniqueId>();

            // Heavy crate: too heavy to grab, pushed by walking against it.
            GameObject pushable = CreateCube("LAB_Crate_Pushable", parent,
                new Vector3(4f, 0.45f, -4f), new Vector3(0.9f, 0.9f, 0.9f));
            PhysicalObject pushPhysical = pushable.AddComponent<PhysicalObject>();
            Set(pushPhysical, "mass", 24f);
            Set(pushPhysical, "isPushable", true);
            Set(pushPhysical, "isGrabbable", false);
            Set(pushPhysical, "movementResistance", 0.6f);
            pushable.AddComponent<UniqueId>();

            // Small physics ball to demonstrate bouncing props.
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "LAB_PhysicsBall";
            ball.transform.SetParent(parent, false);
            ball.transform.localPosition = new Vector3(2f, 0.3f, -4f);
            ball.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
            ApplyMat(ball, _matPower);
            PhysicalObject ballPhysical = ball.AddComponent<PhysicalObject>();
            Set(ballPhysical, "mass", 1.5f);
            Set(ballPhysical, "bounciness", 0.6f);
            Set(ballPhysical, "isPushable", true);
            Set(ballPhysical, "isGrabbable", true);
            ball.AddComponent<UniqueId>();
        }

        // ------------------------------------------------------------------- AI

        private static void BuildAi(Transform parent, AIProfile profile)
        {
            GameObject guard = new GameObject("LAB_Guard");
            guard.transform.SetParent(parent, false);
            guard.transform.localPosition = new Vector3(14f, 0f, -12f);

            GameObject visual = CreateCube("Body", guard.transform, new Vector3(0f, 0.9f, 0f),
                new Vector3(0.6f, 1.8f, 0.6f));
            visual.GetComponent<BoxCollider>().isTrigger = true;
            GameObject eye = new GameObject("Eye");
            eye.transform.SetParent(guard.transform, false);
            eye.transform.localPosition = new Vector3(0f, 1.6f, 0.25f);

            NavMeshAgent agent = guard.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.speed = 1.4f;
            agent.angularSpeed = 220f;
            agent.acceleration = 12f;
            agent.stoppingDistance = 0.5f;
            agent.enabled = false; // RuntimeNavMeshBuilder enables it after baking.

            AIPerception perception = guard.AddComponent<AIPerception>();
            Set(perception, "eye", eye.transform);
            Set(perception, "profile", profile);

            AIController controller = guard.AddComponent<AIController>();
            Set(controller, "agent", agent);
            Set(controller, "perception", perception);
            Set(controller, "profile", profile);
            Set(controller, "eye", eye.transform);

            // With no authored route, the patrol state picks random destinations
            // across the runtime-baked NavMesh and explores the whole level.
            Set(controller, "patrolPoints", new List<Transform>());
        }

        private static GameObject CreateWaypoint(Transform parent, string name, Vector3 position)
        {
            GameObject waypoint = new GameObject(name);
            waypoint.transform.SetParent(parent, false);
            waypoint.transform.localPosition = position;
            return waypoint;
        }

        // ---------------------------------------------------------------- power

        private static void BuildPower(Transform parent)
        {
            GameObject managerObject = new GameObject("LAB_PowerManager");
            managerObject.transform.SetParent(parent, false);
            PowerManager manager = managerObject.AddComponent<PowerManager>();
            Set(manager, "recalculationInterval", 0.25f);

            GameObject mainsObject = new GameObject("LAB_MainsPower");
            mainsObject.transform.SetParent(managerObject.transform, false);
            MainsPower mains = mainsObject.AddComponent<MainsPower>();
            Set(mains, "sourceId", "mains");
            Set(mains, "capacityWatts", 5000f);
            Set(mains, "gridOnline", true);

            GameObject backupObject = new GameObject("LAB_BatteryBackup");
            backupObject.transform.SetParent(managerObject.transform, false);
            BatteryBackup backup = backupObject.AddComponent<BatteryBackup>();
            Set(backup, "sourceId", "backup");
            Set(backup, "capacityWatts", 600f);
            Set(backup, "startsCharged", true);

            PowerCircuit main = CreateCircuit(managerObject.transform, "circuit_main", "main", 300f, 10, true);
            PowerCircuit lighting = CreateCircuit(managerObject.transform, "circuit_lighting", "lighting", 400f, 6, false);
            PowerCircuit cctv = CreateCircuit(managerObject.transform, "circuit_cctv", "cctv", 150f, 5, true);
            PowerCircuit security = CreateCircuit(managerObject.transform, "circuit_security", "security", 100f, 4, true);

            GameObject generator = CreateCube("LAB_Generator", parent, new Vector3(14f, 0.7f, 11f),
                new Vector3(1.4f, 1.4f, 1.2f));
            Generator generatorComponent = generator.AddComponent<Generator>();
            Set(generatorComponent, "sourceId", "generator");
            Set(generatorComponent, "capacityWatts", 2500f);
            Set(generatorComponent, "running", false);
            Set(generatorComponent, "broken", false);
            generator.AddComponent<UniqueId>();

            GameObject fuseBox = CreateCube("LAB_FuseBox", parent, new Vector3(15.5f, 1.4f, 8.5f),
                new Vector3(0.5f, 0.7f, 0.2f));
            FuseBox fuse = fuseBox.AddComponent<FuseBox>();
            fuse.Configure(lighting, "fuse_15a", false);
            Set(fuse, "displayName", "Caja de fusibles del laboratorio");
            fuseBox.AddComponent<UniqueId>();

            // Ceiling lights on the lighting circuit (dark until the fuse is inserted).
            Vector3[] lightPositions =
            {
                new Vector3(-8f, 3.9f, -8f), new Vector3(0f, 3.9f, -8f), new Vector3(8f, 3.9f, -8f),
                new Vector3(-8f, 3.9f, 4f), new Vector3(0f, 3.9f, 4f), new Vector3(8f, 3.9f, 4f)
            };
            for (int i = 0; i < lightPositions.Length; i++)
                CreatePoweredLight(parent, "LAB_Light_" + i, lightPositions[i], lighting, i == 0);

            // Emergency light on the security circuit stays available while powered.
            CreatePoweredLight(parent, "LAB_EmergencyLight", new Vector3(-3f, 2.8f, 9f), security, false,
                new Color(1f, 0.35f, 0.2f), 1.2f);

            // Direct base lights so the test gym & Archive room are bright and legible before inserting the fuse.
            CreateDirectLight(parent, "LAB_EntryLight", new Vector3(0f, 3.8f, -10f), 8.5f, OriginalEntityGfxPipeline.Hex("#DCE5E3"), 18f, true);
            CreateDirectLight(parent, "LAB_CenterLight", new Vector3(0f, 3.8f, 2f), 8.0f, OriginalEntityGfxPipeline.Hex("#D8DCD6"), 20f, false);
            CreateDirectLight(parent, "LAB_EastHallLight", new Vector3(10f, 3.8f, 5f), 7.5f, OriginalEntityGfxPipeline.Hex("#D8DCD6"), 18f, false);
            CreateDirectLight(parent, "LAB_WestHallLight", new Vector3(-10f, 3.8f, -4f), 7.5f, OriginalEntityGfxPipeline.Hex("#D8DCD6"), 16f, false);
            CreateDirectLight(parent, "LAB_ArchiveLamp", new Vector3(-12f, 3.4f, 10.5f), 9.0f, OriginalEntityGfxPipeline.Hex("#D4E0DF"), 16f, true);

            GameObject switchObject = CreateCube("LAB_PowerSwitch", parent, new Vector3(16f, 1.3f, 4f),
                new Vector3(0.25f, 0.5f, 0.15f));
            PowerSwitch powerSwitch = switchObject.AddComponent<PowerSwitch>();
            switchObject.AddComponent<UniqueId>();
            PowerCircuit cctvCircuit = cctv;
            powerSwitch.Configure(cctvCircuit);
        }

        private static PowerCircuit CreateCircuit(Transform parent, string name, string id, float watts,
            int priority, bool active)
        {
            GameObject circuitObject = new GameObject(name);
            circuitObject.transform.SetParent(parent, false);
            PowerCircuit circuit = circuitObject.AddComponent<PowerCircuit>();
            circuit.Configure(id, watts, priority, active);
            Set(circuit, "displayName", "Circuito " + id);
            circuitObject.AddComponent<UniqueId>();
            return circuit;
        }

        private static void CreatePoweredLight(Transform parent, string name, Vector3 position,
            PowerCircuit circuit, bool flicker, Color? color = null, float intensity = 0f)
        {
            GameObject lightObject = new GameObject(name);
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.localPosition = position;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 10f;
            light.intensity = 0f;
            light.color = color ?? new Color(1f, 0.94f, 0.82f);
            light.shadows = LightShadows.Soft;
            PoweredLight poweredLight = lightObject.AddComponent<PoweredLight>();
            poweredLight.Configure(new[] { light }, null, circuit != null ? circuit.CircuitId : "lighting");
            Set(poweredLight, "enableFlicker", flicker);
            lightObject.AddComponent<UniqueId>();
        }

        private static void CreateDirectLight(Transform parent, string name, Vector3 position,
            float intensity, Color color, float range = 14f, bool castShadows = true)
        {
            GameObject lightObject = new GameObject(name);
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.localPosition = position;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
        }

        // -------------------------------------------------------------- managers

        private static void BuildManagers(Transform parent, AudioClip alarmClip)
        {
            GameObject saveObject = new GameObject("LAB_SaveManager");
            saveObject.transform.SetParent(parent, false);
            saveObject.AddComponent<SaveManager>();

            GameObject audioObject = new GameObject("LAB_AudioManager");
            audioObject.transform.SetParent(parent, false);
            AudioManager audioManager = audioObject.AddComponent<AudioManager>();
            AudioSource ambient = audioObject.AddComponent<AudioSource>();
            ambient.playOnAwake = false;
            ambient.spatialBlend = 0f;
            Set(audioManager, "ambientSource", ambient);
            Set(audioManager, "ambientClip", alarmClip);
            audioObject.AddComponent<AudioEventRelay>();

            GameObject hudObject = new GameObject("LAB_GameplayHUD");
            hudObject.transform.SetParent(parent, false);
            hudObject.AddComponent<GameplayHUD>();
        }

        private static void BuildObjectives(Transform parent, List<ObjectiveDefinition> objectives)
        {
            GameObject objectiveObject = new GameObject("LAB_ObjectiveManager");
            objectiveObject.transform.SetParent(parent, false);
            ObjectiveManager manager = objectiveObject.AddComponent<ObjectiveManager>();
            Set(manager, "definitions", objectives);
            Set(manager, "activateOnStart", true);
            Set(manager, "managerId", "lab");
            objectiveObject.AddComponent<UniqueId>();

            GameObject trigger = CreateCube("LAB_ObjectiveTrigger", parent, new Vector3(12f, 1f, 13f),
                new Vector3(1f, 2f, 1f));
            trigger.GetComponent<BoxCollider>().isTrigger = true;
            ObjectiveTrigger objectiveTrigger = trigger.AddComponent<ObjectiveTrigger>();
            Set(objectiveTrigger, "manager", manager);
            Set(objectiveTrigger, "objectiveId", "obj_escape");
        }

        // ------------------------------------------------------------- utilities

        private static ItemDefinition EnsureItem(string id, string label, ItemCategory category, string description,
            bool canUse = false, GameObject equipped = null, bool stackable = false, int maxStack = 1)
        {
            string path = ItemsFolder + "/" + id + ".asset";
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(item, path);
            }

            item.Configure(id, label);
            Set(item, "description", description);
            Set(item, "category", category);
            Set(item, "canUse", canUse);
            Set(item, "equippedPrefab", equipped);
            Set(item, "stackable", stackable);
            Set(item, "maxStack", Mathf.Max(1, maxStack));
            EditorUtility.SetDirty(item);
            return item;
        }

        private static AIProfile EnsureGuardProfile()
        {
            string path = ProfilesFolder + "/AIProfile_Guard.asset";
            AIProfile profile = AssetDatabase.LoadAssetAtPath<AIProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<AIProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            Set(profile, "patrolSpeed", 1.3f);
            Set(profile, "investigateSpeed", 2f);
            Set(profile, "chaseSpeed", 3.4f);
            Set(profile, "visionRange", 11f);
            Set(profile, "fieldOfView", 100f);
            Set(profile, "hearingRange", 14f);
            Set(profile, "memoryDuration", 6f);
            Set(profile, "investigateDuration", 5f);
            Set(profile, "searchDuration", 7f);
            Set(profile, "attackRange", 1.6f);
            Set(profile, "canOpenDoors", true);
            Set(profile, "canSearchHidingSpots", true);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static List<ObjectiveDefinition> EnsureObjectives()
        {
            ObjectiveDefinition findCard = EnsureObjective("obj_card", "Localiza la tarjeta de seguridad",
                "La tarjeta abre el archivo del laboratorio.", "pickup:keycard_security");
            ObjectiveDefinition restoreLight = EnsureObjective("obj_light", "Restaura la iluminación",
                "Instala el fusible compatible en la caja de fusibles.", "power:lighting:on");
            ObjectiveDefinition openArchive = EnsureObjective("obj_archive", "Abre el archivo",
                "Usa la tarjeta de seguridad en la puerta del archivo.", "door:door_card:open");
            ObjectiveDefinition system = EnsureObjective("obj_system", "Activa el mecanismo",
                "Introduce la secuencia correcta en los pulsadores.", "puzzle:sequence_01");
            ObjectiveDefinition code = EnsureObjective("obj_code", "Accede al teclado",
                "Introduce el código del panel de pruebas.", "puzzle:code_01");
            ObjectiveDefinition escape = EnsureObjective("obj_escape", "Llega a la zona de salida",
                "Alcanza el marcador de salida del laboratorio.", string.Empty);

            Set(openArchive, "prerequisites", new List<string> { "obj_card" });
            Set(escape, "optional", true);
            return new List<ObjectiveDefinition> { findCard, restoreLight, openArchive, system, code, escape };
        }

        private static ObjectiveDefinition EnsureObjective(string id, string title, string description, string signal)
        {
            string path = ObjectivesFolder + "/" + id + ".asset";
            ObjectiveDefinition objective = AssetDatabase.LoadAssetAtPath<ObjectiveDefinition>(path);
            if (objective == null)
            {
                objective = ScriptableObject.CreateInstance<ObjectiveDefinition>();
                AssetDatabase.CreateAsset(objective, path);
            }

            objective.Configure(id, title, description);
            Set(objective, "completionSignal", signal);
            Set(objective, "autoActivate", true);
            EditorUtility.SetDirty(objective);
            return objective;
        }

        private static GameObject EnsureFlashlightPrefab()
        {
            // Recreate every run so the prefab always contains valid MonoScript refs.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FlashlightPrefabPath) != null)
                AssetDatabase.DeleteAsset(FlashlightPrefabPath);

            GameObject root = new GameObject("Gameplay_Flashlight");
            GameObject lightObject = new GameObject("SpotLight");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, -0.08f, 0.3f);
            Light spot = lightObject.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 30f;
            spot.spotAngle = 75f;
            spot.intensity = 8f;
            spot.color = new Color(1f, 0.96f, 0.88f);
            spot.shadows = LightShadows.Soft;

            Flashlight flashlight = root.AddComponent<Flashlight>();
            Set(flashlight, "deviceName", "Linterna");
            Set(flashlight, "spotLight", spot);
            Set(flashlight, "lightIntensity", 8f);
            Set(flashlight, "maxBattery", 100f);
            Set(flashlight, "battery", 100f);
            Set(flashlight, "drainPerSecond", 0.8f);
            Set(flashlight, "startsOn", false);
            FixScripts(root);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, FlashlightPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static AudioClip EnsureTone(string name, float frequency, float seconds)
        {
            string path = AudioFolder + "/" + name + ".wav";
            if (!File.Exists(path))
            {
                const int sampleRate = 22050;
                int samples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * seconds));
                using FileStream stream = new FileStream(path, FileMode.Create);
                using BinaryWriter writer = new BinaryWriter(stream);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + samples * 2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(samples * 2);
                for (int i = 0; i < samples; i++)
                {
                    float t = i / (float)sampleRate;
                    float envelope = Mathf.Clamp01(1f - t / seconds);
                    short sample = (short)(Mathf.Sin(2f * Mathf.PI * frequency * t) * envelope * 8000f);
                    writer.Write(sample);
                }
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void AddSceneToBuildSettings(string path)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == path)
                    return;
            }
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void AddSurface(GameObject target, SurfaceType type)
        {
            FootstepSurface surface = target.AddComponent<FootstepSurface>();
            Set(surface, "surfaceType", type);
        }

        private static GameObject CreateCube(string name, Transform parent, Vector3 localPosition, Vector3 localScale,
            Quaternion? localRotation = null)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPosition;
            cube.transform.localRotation = localRotation ?? Quaternion.identity;
            cube.transform.localScale = localScale;
            if (_matBase != null)
            {
                Material chosen = _matBase;
                if (name.Contains("Alarm") || name.Contains("Sensor") || name.Contains("Guard") || name.Contains("Body"))
                    chosen = _matHazard;
                else if (name.Contains("Generator") || name.Contains("Fuse") || name.Contains("Power") || name.Contains("Crate_"))
                    chosen = _matPower;
                else if (name.Contains("Drawer") || name.Contains("Crate") || name.Contains("Hiding") || name.Contains("Terminal") ||
                         name.Contains("Monitor") || name.Contains("Document") || name.Contains("Audio") || name.Contains("Button") ||
                         name.Contains("Code") || name.Contains("Lever") || name.Contains("Pickup") || name.Contains("Server"))
                    chosen = _matInteract;
                ApplyMat(cube, chosen);
            }
            return cube;
        }

        private static void EnsureDevGridMaterials()
        {
            OriginalEntityGfxPipeline.EnsureDir(GeneratedTestRoot);
            OriginalEntityGfxPipeline.EnsureDir(TestMatFolder);
            OriginalEntityGfxPipeline.EnsureDir(TestMaskFolder);
            OriginalEntityGfxPipeline.EnsureDir(TestProbeFolder);

            string matTex = OriginalEntityGfxPipeline.Assets3DRoot + "/Texturas/Materiales";
            _matBase = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                $"{TestMatFolder}/Mat_DevGrid_Base.mat", "Mat_DevGrid_Base",
                Color.white, 0.0f, 0.32f, 1f, Color.black,
                $"{matTex}/T_DevGrid_ARCH_Base.png", null, TestMaskFolder);
            _matInteract = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                $"{TestMatFolder}/Mat_DevGrid_Interact.mat", "Mat_DevGrid_Interact",
                Color.white, 0.05f, 0.35f, 1f, Color.black,
                $"{matTex}/T_DevGrid_ARCH_Interact.png", null, TestMaskFolder);
            _matHazard = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                $"{TestMatFolder}/Mat_DevGrid_Hazard.mat", "Mat_DevGrid_Hazard",
                Color.white, 0.05f, 0.35f, 1f, Color.black,
                $"{matTex}/T_DevGrid_ARCH_Hazard.png", null, TestMaskFolder);
            _matPower = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                $"{TestMatFolder}/Mat_DevGrid_Power.mat", "Mat_DevGrid_Power",
                Color.white, 0.25f, 0.42f, 1f, Color.black,
                $"{matTex}/T_DevGrid_ARCH_Power.png", null, TestMaskFolder);
        }

        private static void ApplyMat(GameObject go, Material mat)
        {
            if (go == null || mat == null) return;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
        }

        private static void BuildVisualPolishAndProbes(Transform parent)
        {
            // Global ACES Post-Processing Volume
            var volGo = new GameObject("LAB_GlobalVolume_ACES");
            volGo.transform.SetParent(parent, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = OriginalEntityGfxPipeline.CreateOrUpdateVolumeProfile(
                $"{GeneratedTestRoot}/GameplayTest_PostProcessProfile.asset",
                saturation: -10f, contrast: 6f, bloomThreshold: 1.15f, bloomIntensity: 0.20f,
                filmGrainIntensity: 0.08f, vignetteIntensity: 0.12f, postExposure: 1.25f);

            // ReflectionProbes (Main Hall + Archive Room)
            var probesRoot = new GameObject("LAB_ReflectionProbes").transform;
            probesRoot.SetParent(parent, false);
            OriginalEntityGfxPipeline.CreateReflectionProbe(probesRoot, "RP_GameplayTest_Hall", new Vector3(2f, 2.0f, -2f), new Vector3(36f, 5f, 30f), 128);
            OriginalEntityGfxPipeline.CreateReflectionProbe(probesRoot, "RP_GameplayTest_Archive", new Vector3(-12f, 2.0f, 10.5f), new Vector3(13f, 5f, 10f), 128);

            // Decorative A.R.C.H. reference props (no colliders so NavMesh & test geometry stay untouched)
            var propsRoot = new GameObject("LAB_ArchVisualProps").transform;
            propsRoot.SetParent(parent, false);
            void PlaceDecoProp(string relObj, string name, Vector3 pos, float rotY)
            {
                string objPath = $"{OriginalEntityGfxPipeline.Assets3DRoot}/{relObj}";
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
                if (src == null) return;
                var mtlMats = OriginalEntityGfxPipeline.BuildMaterialsFromMtl(Path.ChangeExtension(objPath, ".mtl"), TestMatFolder, TestMaskFolder);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src, propsRoot);
                inst.name = name;
                inst.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));
                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var cur = mr.sharedMaterials;
                    for (int i = 0; i < cur.Length; i++)
                    {
                        string k = cur[i] != null ? cur[i].name : "";
                        if (mtlMats.TryGetValue(k, out var m)) cur[i] = m;
                    }
                    mr.sharedMaterials = cur;
                }
            }

            PlaceDecoProp("Elementos/PTableroElectrico.obj", "LAB_Prop_BreakerPanel", new Vector3(17.6f, 1.45f, 8.5f), 270f);
            PlaceDecoProp("Elementos/PLuzEmergenciaExit.obj", "LAB_Prop_ExitArchive", new Vector3(-9.4f, 2.65f, 5.75f), 180f);
            PlaceDecoProp("Elementos/PExtintorGabinete.obj", "LAB_Prop_Extinguisher", new Vector3(-17.4f, 0f, -10.5f), 90f);
            PlaceDecoProp("Elementos/PSenalWayfinding.obj", "LAB_Prop_SignArchive", new Vector3(-9.4f, 3.15f, 5.75f), 180f);

            OriginalEntityGfxPipeline.BakeProbesIfPossible(probesRoot, TestProbeFolder);
        }

        private static void FixScripts(GameObject root)
        {
            if (root == null)
                return;

            // A .cs file may declare several MonoBehaviours. LoadAssetAtPath only
            // returns the first MonoScript, so load every sub-asset of every file.
            Dictionary<System.Type, MonoScript> scripts = new Dictionary<System.Type, MonoScript>();
            string[] guids = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.StartsWith("Assets/Scripts/"))
                    continue;

                Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
                for (int j = 0; j < assets.Length; j++)
                {
                    MonoScript script = assets[j] as MonoScript;
                    System.Type type = script != null ? script.GetClass() : null;
                    if (type != null && !scripts.ContainsKey(type))
                        scripts[type] = script;
                }
            }

            MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour == null || !scripts.TryGetValue(behaviour.GetType(), out MonoScript script))
                    continue;

                SerializedObject serializedObject = new SerializedObject(behaviour);
                SerializedProperty property = serializedObject.FindProperty("m_Script");
                if (property == null || property.objectReferenceValue == script)
                    continue;

                property.objectReferenceValue = script;
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static void Set(Object target, string field, object value)
        {
            if (target == null)
                return;
            SerializedObject serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(field);
            if (property == null)
            {
                Debug.LogError($"[Gameplay] Serialized field '{field}' not found on {target.GetType().Name}.");
                return;
            }

            switch (value)
            {
                case null:
                    property.objectReferenceValue = null;
                    break;
                case bool boolean:
                    property.boolValue = boolean;
                    break;
                case int integer:
                    property.intValue = integer;
                    break;
                case float single:
                    property.floatValue = single;
                    break;
                case string text:
                    property.stringValue = text;
                    break;
                case Color color:
                    property.colorValue = color;
                    break;
                case Vector3 vector:
                    property.vector3Value = vector;
                    break;
                case LayerMask mask:
                    property.intValue = mask.value;
                    break;
                case Object reference:
                    property.objectReferenceValue = reference;
                    break;
                case System.Enum enumeration:
                    property.intValue = System.Convert.ToInt32(enumeration);
                    break;
                case IList<string> strings:
                    property.arraySize = strings.Count;
                    for (int i = 0; i < strings.Count; i++)
                        property.GetArrayElementAtIndex(i).stringValue = strings[i];
                    break;
                case IList<Light> lights:
                    property.arraySize = lights.Count;
                    for (int i = 0; i < lights.Count; i++)
                        property.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
                    break;
                case IList<Transform> transforms:
                    property.arraySize = transforms.Count;
                    for (int i = 0; i < transforms.Count; i++)
                        property.GetArrayElementAtIndex(i).objectReferenceValue = transforms[i];
                    break;
                case IList<SecurityCamera> cameras:
                    property.arraySize = cameras.Count;
                    for (int i = 0; i < cameras.Count; i++)
                        property.GetArrayElementAtIndex(i).objectReferenceValue = cameras[i];
                    break;
                case IList<ObjectiveDefinition> objectiveDefinitions:
                    property.arraySize = objectiveDefinitions.Count;
                    for (int i = 0; i < objectiveDefinitions.Count; i++)
                        property.GetArrayElementAtIndex(i).objectReferenceValue = objectiveDefinitions[i];
                    break;
                default:
                    Debug.LogError($"[Gameplay] Unsupported value type for field '{field}' on {target.GetType().Name}.");
                    return;
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
