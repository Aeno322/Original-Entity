using System.Collections.Generic;
using System.IO;
using System.Text;
using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Idempotent editor integration for the Watcher and the section power systems.
/// Batchmode entry point: -executeMethod GameplayIntegrationSetup.SetupAll
/// </summary>
public static class GameplayIntegrationSetup
{
    private const string WatcherPrefabPath = "Assets/Prefabs/Watcher.prefab";
    private const string WatcherMaterialPath = "Assets/Generated/Level-1_Lab/Materials/Mat_Watcher_Entity01.mat";
    private const string WatcherControllerPath = "Assets/Generated/Level-1_Lab/Animation/Watcher_Entity01.controller";
    private const string GeneratorPrefabPath = "Assets/Generated/Level0_Admin/Prefabs/PF_PGenerador.prefab";
    private const string GeneratorLoopPath = "Assets/RESOURCES/Audios/sonidos de ambiente/Generador on.mp3";
    private const string GeneratorShutdownPath = "Assets/RESOURCES/Audios/sonidos de ambiente/Generador apagando.mp3";
    private const string AdminScenePath = "Assets/Scenes/Nivel0_Administracion.unity";
    private const string LabsScenePath = "Assets/Scenes/Nivel-1_Laboratorios.unity";

    public static void SetupAll()
    {
        new Runner().Run();
    }

    private sealed class Runner
    {
        private readonly StringBuilder Report = new StringBuilder();

        public void Run()
        {
            Report.Clear();
            AssetDatabase.Refresh();

            Material watcherMaterial = CreateWatcherMaterial();
            RuntimeAnimatorController watcherController = CreateWatcherAnimatorController();
            UpdateWatcherPrefab(watcherMaterial, watcherController);
            ConfigureNavigationMeshes();
            AssetDatabase.SaveAssets();

            SetupAdminScene();
            SetupLabsScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            File.WriteAllText("/tmp/opencode/integration_report.txt", Report.ToString());
            Debug.Log("[GameplayIntegrationSetup] Complete. Report at /tmp/opencode/integration_report.txt");
        }

    private void EnsureFolder(string assetPath)
    {
        string dir = Path.GetDirectoryName(assetPath).Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(dir))
            return;
        string[] parts = dir.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private void ConfigureTexture(string path, bool normalMap, bool linear)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            return;
        bool changed = false;
        if (normalMap && importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            changed = true;
        }
        if (linear && importer.sRGBTexture)
        {
            importer.sRGBTexture = false;
            changed = true;
        }
        if (changed)
            importer.SaveAndReimport();
    }

    private void ConfigureNavigationMeshes()
    {
        // RuntimeNavMeshBuilder collects MeshCollider geometry; unreadable source
        // meshes log errors and fail in player builds. Only the import flag is
        // changed, the original architecture mesh and scene references stay intact.
        const string architecturePath = "Assets/RESOURCES/3D models/Maps/Nivel-1/Level-1_Architecture.fbx";
        ModelImporter importer = AssetImporter.GetAtPath(architecturePath) as ModelImporter;
        if (importer != null && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
            Report.AppendLine("Enabled Read/Write on " + architecturePath + " for runtime NavMesh colliders.");
        }
        else
        {
            Report.AppendLine("Read/Write already enabled or importer missing: " + architecturePath);
        }
    }

    private Material CreateWatcherMaterial()
    {
        const string folder = "Assets/RESOURCES/3D models/Personajes/Watcher/";
        ConfigureTexture(folder + "texture_pbr_20250901_normal.png", true, false);
        ConfigureTexture(folder + "texture_pbr_20250901_metallic.png", false, true);
        ConfigureTexture(folder + "texture_pbr_20250901_roughness.png", false, true);

        Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "texture_pbr_20250901.png");
        Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "texture_pbr_20250901_normal.png");
        Texture2D metallicMap = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "texture_pbr_20250901_metallic.png");

        EnsureFolder(WatcherMaterialPath);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(WatcherMaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, WatcherMaterialPath);
        }
        material.shader = shader;
        material.SetTexture("_BaseMap", baseMap);
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BumpMap", normalMap);
        material.SetFloat("_BumpScale", 1f);
        if (normalMap != null)
            material.EnableKeyword("_NORMALMAP");
        material.SetTexture("_MetallicGlossMap", metallicMap);
        material.SetFloat("_Metallic", 1f);
        material.SetFloat("_WorkflowMode", 1f);
        material.SetFloat("_SmoothnessTextureChannel", 0f);
        material.SetFloat("_Smoothness", 0.38f);
        if (metallicMap != null)
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        Report.AppendLine("Watcher material: " + WatcherMaterialPath +
                          " base=" + (baseMap != null) + " normal=" + (normalMap != null) +
                          " metallic=" + (metallicMap != null));
        return material;
    }

    private RuntimeAnimatorController CreateWatcherAnimatorController()
    {
        EnsureFolder(WatcherControllerPath);
        if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(WatcherControllerPath) != null)
            AssetDatabase.DeleteAsset(WatcherControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(WatcherControllerPath);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("MovementSpeed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsChasing", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsAggressive", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsObserving", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        string[] stateNames = { "Idle", "Move", "Crawl", "Chase", "Observe", "Aggressive" };
        var states = new Dictionary<string, AnimatorState>();
        for (int i = 0; i < stateNames.Length; i++)
        {
            AnimatorState state = stateMachine.AddState(stateNames[i]);
            states[stateNames[i]] = state;
        }
        stateMachine.defaultState = states["Idle"];

        // Parameter-driven states matching WatcherController.UpdateAnimator().
        AddTransition(states["Idle"], states["Move"],
            new[] { ("IsMoving", true), ("IsChasing", false), ("IsAggressive", false), ("IsObserving", false) });
        AddTransition(states["Move"], states["Idle"],
            new[] { ("IsMoving", false) });
        AddAnyStateTransition(stateMachine, states["Chase"], new[] { ("IsChasing", true) });
        AddAnyStateTransition(stateMachine, states["Aggressive"],
            new[] { ("IsAggressive", true), ("IsChasing", false) });
        AddAnyStateTransition(stateMachine, states["Observe"],
            new[] { ("IsObserving", true), ("IsChasing", false), ("IsAggressive", false), ("IsMoving", false) });
        AddAnyStateTransition(stateMachine, states["Idle"],
            new[] { ("IsObserving", false), ("IsChasing", false), ("IsAggressive", false), ("IsMoving", false) });

        EditorUtility.SetDirty(controller);
        Report.AppendLine("Watcher animator controller: " + WatcherControllerPath + " states=" + stateNames.Length);
        return controller;
    }

    private void AddTransition(AnimatorState from, AnimatorState to, (string name, bool value)[] conditions)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.15f;
        transition.hasFixedDuration = true;
        for (int i = 0; i < conditions.Length; i++)
            transition.AddCondition(conditions[i].value
                ? AnimatorConditionMode.If
                : AnimatorConditionMode.IfNot, 0f, conditions[i].name);
    }

    private void AddAnyStateTransition(AnimatorStateMachine machine, AnimatorState to,
        (string name, bool value)[] conditions)
    {
        AnimatorStateTransition transition = machine.AddAnyStateTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.1f;
        transition.hasFixedDuration = true;
        transition.canTransitionToSelf = false;
        for (int i = 0; i < conditions.Length; i++)
            transition.AddCondition(conditions[i].value
                ? AnimatorConditionMode.If
                : AnimatorConditionMode.IfNot, 0f, conditions[i].name);
    }

    private void UpdateWatcherPrefab(Material material, RuntimeAnimatorController controller)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(WatcherPrefabPath);
        try
        {
            Renderer renderer = root.GetComponentInChildren<Renderer>(true);
            if (renderer != null)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = material;
                renderer.sharedMaterials = materials;
            }
            Transform visual = renderer != null ? renderer.transform : root.transform;

            Animator animator = root.GetComponent<Animator>();
            if (animator == null)
                animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;

            WatcherController watcherController = root.GetComponent<WatcherController>();
            WatcherAnimationController animationController = root.GetComponent<WatcherAnimationController>();
            if (animationController == null)
                animationController = root.AddComponent<WatcherAnimationController>();

            NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
            animationController.Configure(watcherController, agent, visual);

            Rigidbody body = root.GetComponent<Rigidbody>();
            if (body == null)
                body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;

            SerializedObject controllerSo = new SerializedObject(watcherController);
            controllerSo.FindProperty("animator").objectReferenceValue = animator;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject animationSo = new SerializedObject(animationController);
            animationSo.FindProperty("controller").objectReferenceValue = watcherController;
            animationSo.FindProperty("agent").objectReferenceValue = agent;
            animationSo.FindProperty("visualRoot").objectReferenceValue = visual;
            animationSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, WatcherPrefabPath);
            Report.AppendLine("Watcher prefab updated: animator=" + (animator != null) +
                              " controller=" + (controller != null) +
                              " visual=" + (visual != null ? visual.name : "null"));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private GameObject FindOrCreateRoot(string name)
    {
        GameObject existing = GameObject.Find(name);
        if (existing != null)
            return existing;
        GameObject created = new GameObject(name);
        return created;
    }

    private void EnsureAudioSource(GameObject target)
    {
        AudioSource source = target.GetComponent<AudioSource>();
        if (source == null)
            source = target.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.loop = true;
        source.clip = null;
        source.volume = 0.65f;
        source.minDistance = 2f;
        source.maxDistance = 28f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.dopplerLevel = 0f;
    }

    private void SetupAdminScene()
    {
        EditorSceneManager.OpenScene(AdminScenePath, OpenSceneMode.Single);
        Transform root = GameObject.Find("Level0_SectorA_Administration").transform;
        GameObject generatorObject = GameObject.Find("Generator_Main");
        if (generatorObject == null)
        {
            Debug.LogError("[GameplayIntegrationSetup] Generator_Main not found in " + AdminScenePath);
            return;
        }

        AudioClip loopClip = AssetDatabase.LoadAssetAtPath<AudioClip>(GeneratorLoopPath);
        AudioClip offClip = AssetDatabase.LoadAssetAtPath<AudioClip>(GeneratorShutdownPath);

        SectionGeneratorController generator = generatorObject.GetComponent<SectionGeneratorController>();
        if (generator == null)
            generator = generatorObject.AddComponent<SectionGeneratorController>();
        generator.Configure("admin_generator", "Section0_Administracion", "Generador de Administración",
            true, 4f, false, loopClip, offClip);
        EnsureAudioSource(generatorObject);

        GameObject managerObject = FindOrCreateRoot("PowerManager");
        if (managerObject.GetComponent<PowerManager>() == null)
            managerObject.AddComponent<PowerManager>();

        GameObject systemObject = GameObject.Find("SectionPowerSystem_Admin");
        if (systemObject == null)
        {
            systemObject = new GameObject("SectionPowerSystem_Admin");
            systemObject.transform.SetParent(root, false);
        }
        SectionPowerController system = systemObject.GetComponent<SectionPowerController>();
        if (system == null)
            system = systemObject.AddComponent<SectionPowerController>();
        system.Configure("Section0_Administracion", "Administración", root,
            new[] { generator }, true, true, 90f);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), AdminScenePath);
        Report.AppendLine("Admin scene setup: rootLights=" + root.GetComponentsInChildren<Light>(true).Length +
                          " rootRenderers=" + root.GetComponentsInChildren<Renderer>(true).Length +
                          " generator=" + generator.GeneratorId);
    }

    private sealed class LabGeneratorPlacement
    {
        public string Name;
        public string Id;
        public string Label;
        public Vector3 Position;
        public float Yaw;
    }

    private void SetupLabsScene()
    {
        EditorSceneManager.OpenScene(LabsScenePath, OpenSceneMode.Single);
        Transform root = GameObject.Find("LevelMinus1_SectorB_Laboratories").transform;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GeneratorPrefabPath);
        if (prefab == null)
        {
            Debug.LogError("[GameplayIntegrationSetup] Generator prefab not found: " + GeneratorPrefabPath);
            return;
        }

        Transform generatorsRoot = root.Find("Section1_Generators");
        if (generatorsRoot == null)
        {
            GameObject go = new GameObject("Section1_Generators");
            go.transform.SetParent(root, false);
            generatorsRoot = go.transform;
        }

        AudioClip loopClip = AssetDatabase.LoadAssetAtPath<AudioClip>(GeneratorLoopPath);
        AudioClip offClip = AssetDatabase.LoadAssetAtPath<AudioClip>(GeneratorShutdownPath);

        LabGeneratorPlacement[] placements =
        {
            new LabGeneratorPlacement
            {
                Name = "Generator_Lab_Utility", Id = "lab_generator_utility",
                Label = "Generador de laboratorio (Sala técnica)", Position = new Vector3(12f, 0f, 18f), Yaw = 180f
            },
            new LabGeneratorPlacement
            {
                Name = "Generator_Lab_Synthesis", Id = "lab_generator_synthesis",
                Label = "Generador de laboratorio (Síntesis/Hazmat)", Position = new Vector3(15f, 0f, 4.3f), Yaw = 180f
            },
            new LabGeneratorPlacement
            {
                Name = "Generator_Lab_Centrifuge", Id = "lab_generator_centrifuge",
                Label = "Generador de laboratorio (Centrífugas)", Position = new Vector3(31.4f, 0f, 15.5f), Yaw = 270f
            }
        };

        var generatorControllers = new List<SectionGeneratorController>();
        for (int i = 0; i < placements.Length; i++)
        {
            LabGeneratorPlacement placement = placements[i];
            GameObject existing = GameObject.Find(placement.Name);
            GameObject instance = existing;
            if (instance == null)
            {
                instance = PrefabUtility.InstantiatePrefab(prefab, generatorsRoot) as GameObject;
                instance.name = placement.Name;
            }
            if (instance.transform.parent != generatorsRoot)
                instance.transform.SetParent(generatorsRoot, true);
            instance.transform.SetPositionAndRotation(placement.Position, Quaternion.Euler(0f, placement.Yaw, 0f));

            SectionGeneratorController generator = instance.GetComponent<SectionGeneratorController>();
            if (generator == null)
                generator = instance.AddComponent<SectionGeneratorController>();
            generator.Configure(placement.Id, "Section1_Laboratorios", placement.Label,
                true, 4f, true, loopClip, offClip);
            EnsureAudioSource(instance);
            generatorControllers.Add(generator);
        }

        Physics.SyncTransforms();
        foreach (SectionGeneratorController generator in generatorControllers)
        {
            Transform t = generator.transform;
            Collider[] overlaps = Physics.OverlapBox(t.position + Vector3.up * 0.75f,
                new Vector3(0.94f, 0.75f, 0.49f), t.rotation, ~0, QueryTriggerInteraction.Ignore);
            int blockers = 0;
            foreach (Collider c in overlaps)
            {
                if (c.transform == t || c.transform.IsChildOf(t) || c.bounds.max.y <= 0.3f)
                    continue;
                blockers++;
                Report.AppendLine("  OVERLAP " + generator.name + " -> " + c.name + " path=" + c.transform.root.name);
            }
            Report.AppendLine("Lab generator " + generator.GeneratorId + " pos=" + t.position.ToString("F2") +
                              " yaw=" + t.eulerAngles.y.ToString("F0") + " blockers=" + blockers);
        }

        GameObject managerObject = FindOrCreateRoot("PowerManager");
        if (managerObject.GetComponent<PowerManager>() == null)
            managerObject.AddComponent<PowerManager>();

        GameObject systemObject = GameObject.Find("SectionPowerSystem_Laboratories");
        if (systemObject == null)
        {
            systemObject = new GameObject("SectionPowerSystem_Laboratories");
            systemObject.transform.SetParent(root, false);
        }
        SectionPowerController system = systemObject.GetComponent<SectionPowerController>();
        if (system == null)
            system = systemObject.AddComponent<SectionPowerController>();
        system.Configure("Section1_Laboratorios", "Laboratorios", root,
            generatorControllers.ToArray(), true, false, 0f);

        LabGeneratorScheduler scheduler = systemObject.GetComponent<LabGeneratorScheduler>();
        if (scheduler == null)
            scheduler = systemObject.AddComponent<LabGeneratorScheduler>();
        scheduler.Configure(generatorControllers.ToArray(), 60f, 180f, true, false);

        // Watcher instance + runtime NavMesh builder.
        GameObject watcherPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WatcherPrefabPath);
        Vector3 watcherPosition = new Vector3(21f, 0f, 21f);
        Vector3[] watcherCandidates =
        {
            new Vector3(21f, 0f, 21f),
            new Vector3(22f, 0f, 21f),
            new Vector3(21f, 0f, 20f),
            new Vector3(23f, 0f, 21f),
            new Vector3(10f, 0f, 16f),
            new Vector3(24f, 0f, 12f)
        };
        if (watcherPrefab != null)
        {
            GameObject watcher = GameObject.Find("Watcher_Entity01");
            if (watcher == null)
            {
                watcher = PrefabUtility.InstantiatePrefab(watcherPrefab, root) as GameObject;
                watcher.name = "Watcher_Entity01";
            }
            for (int i = 0; i < watcherCandidates.Length; i++)
            {
                Vector3 candidate = watcherCandidates[i];
                bool floor = Physics.Raycast(candidate + Vector3.up * 1.5f, Vector3.down,
                    out RaycastHit floorHit, 4f, ~0, QueryTriggerInteraction.Ignore) && floorHit.point.y < 0.2f;
                Collider[] overlaps = Physics.OverlapCapsule(candidate + Vector3.up * 0.3f,
                    candidate + Vector3.up * 0.95f, 0.45f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                foreach (Collider c in overlaps)
                {
                    if (c.transform == watcher.transform || c.transform.IsChildOf(watcher.transform))
                        continue;
                    if (c.bounds.max.y > 0.2f)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (floor && !blocked)
                {
                    watcherPosition = candidate;
                    break;
                }
            }
            watcher.transform.SetPositionAndRotation(watcherPosition, Quaternion.Euler(0f, 180f, 0f));
            watcher.layer = 8;
            NavMeshAgent agent = watcher.GetComponent<NavMeshAgent>();
            if (agent != null)
                agent.enabled = false;
            WatcherController watcherController = watcher.GetComponent<WatcherController>();
            if (watcherController != null)
            {
                SerializedObject so = new SerializedObject(watcherController);
                so.FindProperty("activateOnStart").boolValue = false;
                so.FindProperty("activateWhenPlayerInRange").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Report.AppendLine("Watcher placed at " + watcherPosition.ToString("F2") +
                              " animator=" + (watcher.GetComponent<Animator>() != null) +
                              " collider=" + (watcher.GetComponent<Collider>() != null) +
                              " agent=" + (agent != null));
        }
        else
        {
            Report.AppendLine("ERROR: Watcher prefab not found");
        }

        GameObject navBuilder = GameObject.Find("RuntimeNavMeshBuilder");
        if (navBuilder == null)
            navBuilder = new GameObject("RuntimeNavMeshBuilder");
        RuntimeNavMeshBuilder builder = navBuilder.GetComponent<RuntimeNavMeshBuilder>();
        if (builder == null)
            builder = navBuilder.AddComponent<RuntimeNavMeshBuilder>();
        SerializedObject builderSo = new SerializedObject(builder);
        builderSo.FindProperty("boundsCenter").vector3Value = new Vector3(21f, 2f, 12.5f);
        builderSo.FindProperty("boundsSize").vector3Value = new Vector3(50f, 12f, 30f);
        SerializedProperty maskProperty = builderSo.FindProperty("geometryMask");
        maskProperty.intValue = ~(1 << 8);
        builderSo.FindProperty("agentRadius").floatValue = 0.3f;
        builderSo.FindProperty("agentHeight").floatValue = 1.16f;
        builderSo.FindProperty("agentClimb").floatValue = 0.3f;
        builderSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), LabsScenePath);
        Report.AppendLine("Labs scene setup: rootLights=" + root.GetComponentsInChildren<Light>(true).Length +
                          " rootRenderers=" + root.GetComponentsInChildren<Renderer>(true).Length +
                          " generators=" + generatorControllers.Count);
    }
    }
}
