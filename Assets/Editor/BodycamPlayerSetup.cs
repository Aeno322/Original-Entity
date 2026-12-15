using System.Collections.Generic;
using Bodycam.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bodycam.EditorTools
{
    /// <summary>
    /// Editor-only setup helper. It builds the Player prefab with all references
    /// wired and creates a small validation scene used to exercise the controller.
    /// It never touches existing game levels, builds, UI or storytelling content.
    /// </summary>
    public static class BodycamPlayerSetup
    {
        private const string InputPath = "Assets/Input/PlayerControls.inputactions";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string PrefabPath = "Assets/Prefabs/Player.prefab";
        private const string ScenePath = "Assets/Scenes/BodycamTest.unity";

        [MenuItem("Tools/Bodycam/1. Create Player Prefab")]
        public static void CreatePlayerPrefabMenu()
        {
            EnsureFolder(PrefabFolder);
            CreatePlayerPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Bodycam] Player prefab created at " + PrefabPath);
        }

        [MenuItem("Tools/Bodycam/2. Create Validation Scene")]
        public static void CreateValidationSceneMenu()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
                CreatePlayerPrefabMenu();

            EnsureFolder("Assets/Scenes");
            CreateValidationScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Bodycam] Validation scene created at " + ScenePath);
        }

        [MenuItem("Tools/Bodycam/3. Validate Setup")]
        public static void ValidateSetupMenu()
        {
            ValidateSetup();
        }

        /// <summary>Batch-mode entry point: builds prefab, scene and validates everything.</summary>
        public static void SetupAll()
        {
            EnsureFolder(PrefabFolder);
            EnsureFolder("Assets/Scenes");

            CreatePlayerPrefab();
            CreateValidationScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ValidateSetup();
            Debug.Log("[Bodycam] SetupAll finished successfully.");
        }

        private static GameObject CreatePlayerPrefab()
        {
            GameObject root = new GameObject("Player");
            root.tag = "Player";
            root.layer = 0;

            // CharacterController -------------------------------------------------
            CharacterController controller = root.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.slopeLimit = 45f;
            controller.stepOffset = 0.3f;
            controller.skinWidth = 0.02f;
            controller.minMoveDistance = 0f;
            controller.detectCollisions = true;

            // GroundCheck ---------------------------------------------------------
            GameObject groundCheck = new GameObject("GroundCheck");
            groundCheck.transform.SetParent(root.transform, false);
            groundCheck.transform.localPosition = new Vector3(0f, 0.1f, 0f);

            // CameraPivot ---------------------------------------------------------
            GameObject cameraPivot = new GameObject("CameraPivot");
            cameraPivot.transform.SetParent(root.transform, false);
            cameraPivot.transform.localPosition = new Vector3(0f, 1.62f, 0f);

            // BodycamCamera -------------------------------------------------------
            GameObject bodycam = new GameObject("BodycamCamera");
            bodycam.transform.SetParent(cameraPivot.transform, false);
            bodycam.transform.localPosition = Vector3.zero;
            bodycam.transform.localRotation = Quaternion.identity;
            bodycam.tag = "MainCamera";

            Camera camera = bodycam.AddComponent<Camera>();
            camera.fieldOfView = 68f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 500f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;
            camera.allowMSAA = true;

            try
            {
                UniversalAdditionalCameraData urpData = bodycam.AddComponent<UniversalAdditionalCameraData>();
                if (urpData != null)
                    urpData.renderPostProcessing = true;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[Bodycam] Could not add URP camera data: " + exception.Message);
            }

            bodycam.AddComponent<AudioListener>();

            // Player components ---------------------------------------------------
            AudioSource audioSource = root.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;

            PlayerInputHandler input = root.AddComponent<PlayerInputHandler>();
            PlayerMovement movement = root.AddComponent<PlayerMovement>();
            PlayerCrouch crouch = root.AddComponent<PlayerCrouch>();
            PlayerPhysics physics = root.AddComponent<PlayerPhysics>();
            PlayerJump jump = root.AddComponent<PlayerJump>();
            CameraShake shake = root.AddComponent<CameraShake>();
            FootstepSystem footsteps = root.AddComponent<FootstepSystem>();
            PlayerAnimatorBridge animatorBridge = root.AddComponent<PlayerAnimatorBridge>();

            PlayerCamera playerCamera = cameraPivot.AddComponent<PlayerCamera>();
            BodycamController bodycamController = bodycam.AddComponent<BodycamController>();

            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            if (inputAsset == null)
                Debug.LogError("[Bodycam] Input action asset was not found at " + InputPath);

            // Wire every reference so the prefab is ready to drop into a scene.
            SetReference(input, "inputActions", inputAsset);

            SetReference(movement, "input", input);
            SetReference(movement, "cameraPivot", cameraPivot.transform);
            SetReference(movement, "physics", physics);
            SetReference(movement, "crouch", crouch);

            SetReference(crouch, "input", input);
            SetReference(crouch, "cameraPivot", cameraPivot.transform);

            SetReference(physics, "movement", movement);
            SetReference(physics, "crouch", crouch);
            SetReference(physics, "groundCheck", groundCheck.transform);

            SetReference(jump, "input", input);
            SetReference(jump, "physics", physics);
            SetReference(jump, "crouch", crouch);

            SetReference(playerCamera, "input", input);
            SetReference(playerCamera, "cameraPivot", cameraPivot.transform);

            SetReference(shake, "physics", physics);

            SetReference(footsteps, "movement", movement);
            SetReference(footsteps, "physics", physics);
            SetReference(footsteps, "crouch", crouch);
            SetReference(footsteps, "audioSource", audioSource);

            SetReference(animatorBridge, "movement", movement);
            SetReference(animatorBridge, "physics", physics);
            SetReference(animatorBridge, "crouch", crouch);

            SetReference(bodycamController, "bodycamCamera", camera);
            SetReference(bodycamController, "cameraPivot", cameraPivot.transform);
            SetReference(bodycamController, "movement", movement);
            SetReference(bodycamController, "crouch", crouch);
            SetReference(bodycamController, "physics", physics);
            SetReference(bodycamController, "playerCamera", playerCamera);
            SetReference(bodycamController, "cameraShake", shake);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void CreateValidationScene()
        {
            OriginalEntityGfxPipeline.ConfigureProjectTextures();
            const string testRoot = "Assets/Generated/TestScenes";
            const string matFolder = testRoot + "/Materials";
            const string maskFolder = testRoot + "/Textures";
            const string probeFolder = testRoot + "/Probes";
            OriginalEntityGfxPipeline.EnsureDir(testRoot);
            OriginalEntityGfxPipeline.EnsureDir(matFolder);
            OriginalEntityGfxPipeline.EnsureDir(maskFolder);
            OriginalEntityGfxPipeline.EnsureDir(probeFolder);

            string matTex = OriginalEntityGfxPipeline.Assets3DRoot + "/Texturas/Materiales";
            Material matBase = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                $"{matFolder}/Mat_BodycamTest_Base.mat", "Mat_BodycamTest_Base",
                Color.white, 0.0f, 0.30f, 1f, Color.black,
                $"{matTex}/T_DevGrid_ARCH_Base.png", null, maskFolder);
            Material matMetalRamp = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                $"{matFolder}/Mat_BodycamTest_MetalRamp.mat", "Mat_BodycamTest_MetalRamp",
                Color.white, 0.55f, 0.48f, 1f, Color.black,
                $"{matTex}/T_DevGrid_ARCH_Power.png", null, maskFolder);
            Material matHazard = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                $"{matFolder}/Mat_BodycamTest_Hazard.mat", "Mat_BodycamTest_Hazard",
                Color.white, 0.05f, 0.35f, 1f, Color.black,
                $"{matTex}/T_DevGrid_ARCH_Hazard.png", null, maskFolder);
            Material matInteract = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                $"{matFolder}/Mat_BodycamTest_Interact.mat", "Mat_BodycamTest_Interact",
                Color.white, 0.05f, 0.35f, 1f, Color.black,
                $"{matTex}/T_DevGrid_ARCH_Interact.png", null, maskFolder);

            void SetMat(GameObject go, Material m)
            {
                if (go != null && m != null && go.TryGetComponent<MeshRenderer>(out var mr))
                    mr.sharedMaterial = m;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = OriginalEntityGfxPipeline.Hex("#4C5A62");
            RenderSettings.ambientEquatorColor = OriginalEntityGfxPipeline.Hex("#3E4A50");
            RenderSettings.ambientGroundColor = OriginalEntityGfxPipeline.Hex("#2A3236");
            RenderSettings.fog = false;

            GameObject lightObject = new GameObject("TEST_DirectionalLight");
            Light directional = lightObject.AddComponent<Light>();
            directional.type = LightType.Directional;
            directional.intensity = 1.65f;
            directional.color = OriginalEntityGfxPipeline.Hex("#D8DCD6");
            directional.shadows = LightShadows.Soft;
            directional.shadowStrength = 0.80f;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            GameObject environment = new GameObject("TEST_Environment");

            GameObject floor = CreateCube("TEST_Floor", environment.transform,
                new Vector3(0f, -0.1f, 8f), new Vector3(24f, 0.2f, 34f), Quaternion.identity);
            AddSurface(floor, SurfaceType.Concrete);
            SetMat(floor, matBase);

            GameObject backWall = CreateCube("TEST_BackWall", environment.transform,
                new Vector3(0f, 1.5f, 25f), new Vector3(24f, 3f, 0.4f), Quaternion.identity);
            AddSurface(backWall, SurfaceType.Concrete);
            SetMat(backWall, matBase);

            // Close south drop-off at Z=-9 so player cannot walk off into the void
            GameObject frontWall = CreateCube("TEST_FrontWall", environment.transform,
                new Vector3(0f, 1.5f, -9f), new Vector3(24f, 3f, 0.4f), Quaternion.identity);
            AddSurface(frontWall, SurfaceType.Concrete);
            SetMat(frontWall, matBase);

            SetMat(CreateCube("TEST_SideWallLeft", environment.transform,
                new Vector3(-12f, 1.5f, 8f), new Vector3(0.4f, 3f, 34f), Quaternion.identity), matBase);
            SetMat(CreateCube("TEST_SideWallRight", environment.transform,
                new Vector3(12f, 1.5f, 8f), new Vector3(0.4f, 3f, 34f), Quaternion.identity), matBase);

            // Ramp inside the 45 degree slope limit.
            GameObject ramp = CreateCube("TEST_Ramp", environment.transform,
                new Vector3(5.5f, 0.62f, 7f), new Vector3(4f, 0.2f, 8f),
                Quaternion.Euler(-12f, 0f, 0f));
            AddSurface(ramp, SurfaceType.Metal);
            SetMat(ramp, matMetalRamp);

            // Low tunnel: standing height is blocked, crouch passes underneath.
            SetMat(CreateCube("TEST_LowCeiling", environment.transform,
                new Vector3(-6f, 1.68f, 7f), new Vector3(3.5f, 0.2f, 6f), Quaternion.identity), matHazard);
            SetMat(CreateCube("TEST_LowCeilingSupportL", environment.transform,
                new Vector3(-7.8f, 0.85f, 7f), new Vector3(0.2f, 1.7f, 6f), Quaternion.identity), matBase);
            SetMat(CreateCube("TEST_LowCeilingSupportR", environment.transform,
                new Vector3(-4.2f, 0.85f, 7f), new Vector3(0.2f, 1.7f, 6f), Quaternion.identity), matBase);

            // Step stack moved to X=9.0 (clear of TEST_Ramp!) — 0.22 m per step, below 0.3 m step offset.
            SetMat(CreateStep("TEST_Step1", environment.transform, new Vector3(9f, 0.11f, 2f), 0.22f), matBase);
            SetMat(CreateStep("TEST_Step2", environment.transform, new Vector3(9f, 0.22f, 2.5f), 0.44f), matBase);
            SetMat(CreateStep("TEST_Step3", environment.transform, new Vector3(9f, 0.33f, 3f), 0.66f), matBase);

            SetMat(CreateCube("TEST_Obstacle", environment.transform,
                new Vector3(1.5f, 0.5f, 4f), new Vector3(1f, 1f, 1f), Quaternion.identity), matInteract);

            // Global ACES Post-Processing Volume
            var volGo = new GameObject("TEST_GlobalVolume_ACES");
            volGo.transform.SetParent(environment.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = OriginalEntityGfxPipeline.CreateOrUpdateVolumeProfile(
                $"{testRoot}/BodycamTest_PostProcessProfile.asset",
                saturation: -10f, contrast: 6f, bloomThreshold: 1.15f, bloomIntensity: 0.20f,
                filmGrainIntensity: 0.08f, vignetteIntensity: 0.12f, postExposure: 0.55f);

            // ReflectionProbes
            var probesRoot = new GameObject("TEST_ReflectionProbes").transform;
            probesRoot.SetParent(environment.transform, false);
            OriginalEntityGfxPipeline.CreateReflectionProbe(probesRoot, "RP_BodycamTest_Main", new Vector3(0f, 1.8f, 6f), new Vector3(24f, 6f, 34f), 128);

            // Reference A.R.C.H. scale props along walls
            var refProps = new GameObject("TEST_ReferenceProps").transform;
            refProps.SetParent(environment.transform, false);
            void PlaceRefProp(string relObj, string pName, Vector3 pos, float rotY)
            {
                string objPath = $"{OriginalEntityGfxPipeline.Assets3DRoot}/{relObj}";
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
                if (src == null) return;
                var mtlMats = OriginalEntityGfxPipeline.BuildMaterialsFromMtl(System.IO.Path.ChangeExtension(objPath, ".mtl"), matFolder, maskFolder);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src, refProps);
                inst.name = pName;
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
            PlaceRefProp("Elementos/PExtintorGabinete.obj", "TEST_Prop_Extinguisher", new Vector3(-11.4f, 0f, 3f), 90f);
            PlaceRefProp("Elementos/PTableroElectrico.obj", "TEST_Prop_BreakerPanel", new Vector3(11.65f, 1.4f, 6f), 270f);
            PlaceRefProp("Elementos/PLuzEmergenciaExit.obj", "TEST_Prop_ExitSign", new Vector3(0f, 2.5f, 24.72f), 180f);

            OriginalEntityGfxPipeline.BakeProbesIfPossible(probesRoot, probeFolder);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[Bodycam] Player prefab is missing; creating it first.");
                prefab = CreatePlayerPrefab();
            }

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            player.name = "Player";
            player.transform.position = new Vector3(0f, 0.05f, 0f);
            player.transform.rotation = Quaternion.identity;

            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = player;
        }

        private static GameObject CreateCube(string name, Transform parent, Vector3 position, Vector3 scale,
            Quaternion rotation)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localRotation = rotation;
            cube.transform.localScale = scale;
            return cube;
        }

        private static GameObject CreateStep(string name, Transform parent, Vector3 position, float height)
        {
            GameObject step = CreateCube(name, parent, position, new Vector3(2f, height, 0.5f), Quaternion.identity);
            AddSurface(step, SurfaceType.Concrete);
            return step;
        }

        private static void AddSurface(GameObject target, SurfaceType type)
        {
            FootstepSurface surface = target.AddComponent<FootstepSurface>();
            SerializedObject serializedObject = new SerializedObject(surface);
            SerializedProperty property = serializedObject.FindProperty("surfaceType");
            if (property != null)
            {
                property.enumValueIndex = (int)type;
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static bool SetReference(Object target, string propertyName, Object value)
        {
            if (target == null)
            {
                Debug.LogError("[Bodycam] Cannot assign '" + propertyName + "' because the target is null.");
                return false;
            }

            SerializedObject serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError("[Bodycam] Serialized property '" + propertyName + "' was not found on " +
                               target.GetType().Name + ".");
                return false;
            }

            property.objectReferenceValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            return value != null;
        }

        private static void ValidateSetup()
        {
            bool valid = true;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            valid &= Check(prefab != null, "Player prefab exists at " + PrefabPath);
            if (prefab == null)
            {
                FinishValidation(valid);
                return;
            }

            CharacterController controller = prefab.GetComponent<CharacterController>();
            valid &= Check(controller != null, "Player has a CharacterController");
            if (controller != null)
            {
                valid &= Check(Mathf.Abs(controller.height - 1.8f) < 0.01f, "CharacterController height is 1.8");
                valid &= Check(Mathf.Abs(controller.radius - 0.3f) < 0.01f, "CharacterController radius is 0.3");
                valid &= Check(controller.slopeLimit >= 40f, "CharacterController slope limit is at least 40");
            }

            PlayerInputHandler input = prefab.GetComponent<PlayerInputHandler>();
            PlayerMovement movement = prefab.GetComponent<PlayerMovement>();
            PlayerCrouch crouch = prefab.GetComponent<PlayerCrouch>();
            PlayerPhysics physics = prefab.GetComponent<PlayerPhysics>();
            PlayerJump jump = prefab.GetComponent<PlayerJump>();
            CameraShake shake = prefab.GetComponent<CameraShake>();
            FootstepSystem footsteps = prefab.GetComponent<FootstepSystem>();
            PlayerAnimatorBridge animatorBridge = prefab.GetComponent<PlayerAnimatorBridge>();

            valid &= Check(input != null, "PlayerInputHandler present");
            valid &= Check(movement != null, "PlayerMovement present");
            valid &= Check(crouch != null, "PlayerCrouch present");
            valid &= Check(physics != null, "PlayerPhysics present");
            valid &= Check(jump != null, "PlayerJump present");
            valid &= Check(shake != null, "CameraShake present");
            valid &= Check(footsteps != null, "FootstepSystem present");
            valid &= Check(animatorBridge != null, "PlayerAnimatorBridge present");

            PlayerCamera playerCamera = prefab.GetComponentInChildren<PlayerCamera>(true);
            BodycamController bodycamController = prefab.GetComponentInChildren<BodycamController>(true);
            Camera camera = prefab.GetComponentInChildren<Camera>(true);
            AudioListener[] listeners = prefab.GetComponentsInChildren<AudioListener>(true);

            valid &= Check(playerCamera != null, "PlayerCamera present on CameraPivot");
            valid &= Check(bodycamController != null, "BodycamController present on BodycamCamera");
            valid &= Check(camera != null, "Bodycam Camera present");
            valid &= Check(listeners.Length == 1, "Exactly one AudioListener in the player prefab");
            if (camera != null)
            {
                valid &= Check(camera.CompareTag("MainCamera"), "Bodycam Camera uses the MainCamera tag");
                valid &= Check(camera.fieldOfView > 50f && camera.fieldOfView < 90f, "Bodycam FOV is in a safe range");
                valid &= Check(camera.nearClipPlane <= 0.1f, "Bodycam near clip plane is small enough");
            }

            valid &= Check(ReferenceIsAssigned(input, "inputActions"), "InputActionAsset assigned");
            valid &= Check(ReferenceIsAssigned(movement, "input"), "PlayerMovement input assigned");
            valid &= Check(ReferenceIsAssigned(movement, "cameraPivot"), "PlayerMovement camera pivot assigned");
            valid &= Check(ReferenceIsAssigned(movement, "physics"), "PlayerMovement physics assigned");
            valid &= Check(ReferenceIsAssigned(movement, "crouch"), "PlayerMovement crouch assigned");
            valid &= Check(ReferenceIsAssigned(crouch, "cameraPivot"), "PlayerCrouch camera pivot assigned");
            valid &= Check(ReferenceIsAssigned(physics, "groundCheck"), "PlayerPhysics ground check assigned");
            valid &= Check(ReferenceIsAssigned(physics, "movement"), "PlayerPhysics movement assigned");
            valid &= Check(ReferenceIsAssigned(jump, "physics"), "PlayerJump physics assigned");
            valid &= Check(ReferenceIsAssigned(playerCamera, "cameraPivot"), "PlayerCamera pivot assigned");
            valid &= Check(ReferenceIsAssigned(shake, "physics"), "CameraShake physics assigned");
            valid &= Check(ReferenceIsAssigned(footsteps, "audioSource"), "FootstepSystem audio source assigned");
            valid &= Check(ReferenceIsAssigned(bodycamController, "bodycamCamera"), "Bodycam camera assigned");
            valid &= Check(ReferenceIsAssigned(bodycamController, "movement"), "Bodycam movement assigned");
            valid &= Check(ReferenceIsAssigned(bodycamController, "physics"), "Bodycam physics assigned");
            valid &= Check(ReferenceIsAssigned(bodycamController, "playerCamera"), "Bodycam PlayerCamera assigned");
            valid &= Check(ReferenceIsAssigned(bodycamController, "cameraShake"), "Bodycam CameraShake assigned");

            InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            valid &= Check(actions != null, "Input action asset exists");
            if (actions != null)
            {
                InputActionMap map = actions.FindActionMap("Player", false);
                valid &= Check(map != null, "Player action map exists");
                if (map != null)
                {
                    valid &= Check(map.FindAction("Move", false) != null, "Move action exists");
                    valid &= Check(map.FindAction("Look", false) != null, "Look action exists");
                    valid &= Check(map.FindAction("Jump", false) != null, "Jump action exists");
                    valid &= Check(map.FindAction("Sprint", false) != null, "Sprint action exists");
                    valid &= Check(map.FindAction("Crouch", false) != null, "Crouch action exists");
                }
            }

            valid &= Check(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null, "Validation scene exists");

            FinishValidation(valid);
        }

        private static bool ReferenceIsAssigned(Object target, string propertyName)
        {
            if (target == null)
                return false;

            SerializedObject serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            return property != null && property.objectReferenceValue != null;
        }

        private static bool Check(bool condition, string description)
        {
            if (condition)
                Debug.Log("[Bodycam][PASS] " + description);
            else
                Debug.LogError("[Bodycam][FAIL] " + description);
            return condition;
        }

        private static void FinishValidation(bool valid)
        {
            if (valid)
            {
                Debug.Log("[Bodycam] VALIDATION PASSED.");
                return;
            }

            Debug.LogError("[Bodycam] VALIDATION FAILED. See the entries above.");
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string folderName = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
