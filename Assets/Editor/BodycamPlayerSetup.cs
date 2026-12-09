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
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.18f, 0.19f, 0.22f);

            GameObject lightObject = new GameObject("TEST_DirectionalLight");
            Light directional = lightObject.AddComponent<Light>();
            directional.type = LightType.Directional;
            directional.intensity = 1.1f;
            directional.color = new Color(1f, 0.96f, 0.9f);
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            GameObject environment = new GameObject("TEST_Environment");

            GameObject floor = CreateCube("TEST_Floor", environment.transform,
                new Vector3(0f, -0.1f, 8f), new Vector3(24f, 0.2f, 34f), Quaternion.identity);
            AddSurface(floor, SurfaceType.Concrete);

            GameObject backWall = CreateCube("TEST_BackWall", environment.transform,
                new Vector3(0f, 1.5f, 25f), new Vector3(24f, 3f, 0.4f), Quaternion.identity);
            AddSurface(backWall, SurfaceType.Concrete);

            CreateCube("TEST_SideWallLeft", environment.transform,
                new Vector3(-12f, 1.5f, 8f), new Vector3(0.4f, 3f, 34f), Quaternion.identity);
            CreateCube("TEST_SideWallRight", environment.transform,
                new Vector3(12f, 1.5f, 8f), new Vector3(0.4f, 3f, 34f), Quaternion.identity);

            // Ramp inside the 45 degree slope limit.
            GameObject ramp = CreateCube("TEST_Ramp", environment.transform,
                new Vector3(5.5f, 0.62f, 7f), new Vector3(4f, 0.2f, 8f),
                Quaternion.Euler(-12f, 0f, 0f));
            AddSurface(ramp, SurfaceType.Metal);

            // Low tunnel: standing height is blocked, crouch passes underneath.
            CreateCube("TEST_LowCeiling", environment.transform,
                new Vector3(-6f, 1.68f, 7f), new Vector3(3.5f, 0.2f, 6f), Quaternion.identity);
            CreateCube("TEST_LowCeilingSupportL", environment.transform,
                new Vector3(-7.8f, 0.85f, 7f), new Vector3(0.2f, 1.7f, 6f), Quaternion.identity);
            CreateCube("TEST_LowCeilingSupportR", environment.transform,
                new Vector3(-4.2f, 0.85f, 7f), new Vector3(0.2f, 1.7f, 6f), Quaternion.identity);

            // Step stack (0.22 m per step, below the 0.3 m step offset).
            CreateStep("TEST_Step1", environment.transform, new Vector3(7f, 0.11f, 2f), 0.22f);
            CreateStep("TEST_Step2", environment.transform, new Vector3(7f, 0.22f, 2.5f), 0.44f);
            CreateStep("TEST_Step3", environment.transform, new Vector3(7f, 0.33f, 3f), 0.66f);

            CreateCube("TEST_Obstacle", environment.transform,
                new Vector3(3.5f, 0.5f, 4f), new Vector3(1f, 1f, 1f), Quaternion.identity);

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

        private static void CreateStep(string name, Transform parent, Vector3 position, float height)
        {
            GameObject step = CreateCube(name, parent, position, new Vector3(2f, height, 0.5f), Quaternion.identity);
            AddSurface(step, SurfaceType.Concrete);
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
