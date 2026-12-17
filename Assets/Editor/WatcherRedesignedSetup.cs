using System;
using System.Collections.Generic;
using System.IO;
using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.Scripting.LifecycleManagement;

namespace OriginalEntity.Editor
{
    /// <summary>
    /// Deterministic asset importer, Animator controller builder, Prefab updater, and
    /// Level -1 scene integrator for the redesigned ENTITY 01 — THE WATCHER.
    /// Run via menu "Original Entity/Watcher/Apply Redesigned Watcher Setup" or batchmode:
    /// -executeMethod OriginalEntity.Editor.WatcherRedesignedSetup.ApplyAll
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class WatcherRedesignedSetup
    {
        private const string RiggedFbxPath = "Assets/RESOURCES/3D models/Personajes/Watcher/Redesigned/Watcher_Rigged.fbx";
        private const string AlbedoPath = "Assets/RESOURCES/3D models/Personajes/Watcher/Redesigned/Textures/T_Watcher_Albedo.png";
        private const string NormalPath = "Assets/RESOURCES/3D models/Personajes/Watcher/Redesigned/Textures/T_Watcher_Normal.png";
        private const string MaskMapPath = "Assets/RESOURCES/3D models/Personajes/Watcher/Redesigned/Textures/T_Watcher_MaskMap.png";
        private const string CustomAnimDir = "Assets/RESOURCES/Animations/WATCHER/Custom";
        private const string MaterialPath = "Assets/Generated/Level-1_Lab/Materials/Mat_Watcher_Entity01.mat";
        private const string ControllerPath = "Assets/Generated/Level-1_Lab/Animation/Watcher_Entity01.controller";
        private const string ProfilePath = "Assets/Gameplay/AI/WatcherProfile.asset";
        private const string PrefabPath = "Assets/Prefabs/Watcher.prefab";
        private const string ScenePath = "Assets/Scenes/Nivel-1_Laboratorios.unity";

        private const string AttackAudioPath = "Assets/RESOURCES/Audios/Ataques/Ataque watcher.mp3";
        private const string FootstepAudioPath = "Assets/RESOURCES/Audios/sonidos de ambiente/Caminar concreto.mp3";
        private const string FootstepFallbackPath = "Assets/RESOURCES/Audios/sonidos de ambiente/Metal caminar.mp3";
        private const string ClosetScrapeAudioPath = "Assets/RESOURCES/Audios/sonidos de ambiente/Golpear puerta.mp3";
        private const string DroneAudioPath = "Assets/RESOURCES/Audios/sonidos de ambiente/Estatica.mp3";
        private const string RaspAudioPath = "Assets/RESOURCES/Audios/sonidos de ambiente/Agitado.mp3";
        private const string ExhaleAudioPath = "Assets/RESOURCES/Audios/sonidos de ambiente/Suspiro.mp3";

        private sealed class ClipSpec
        {
            public string FileName;
            public bool Loop;
            public (float normalizedTime, string functionName)[] Events;
        }

        private static readonly ClipSpec[] ClipSpecs =
        {
            new ClipSpec { FileName = "Anim_Watcher_Dormant.fbx", Loop = true, Events = Array.Empty<(float, string)>() },
            new ClipSpec { FileName = "Anim_Watcher_Idle_Observing.fbx", Loop = true, Events = Array.Empty<(float, string)>() },
            new ClipSpec
            {
                FileName = "Anim_Watcher_Stalking_Walk.fbx",
                Loop = true,
                Events = new[] { (0.25f, "OnWatcherFootstep"), (0.75f, "OnWatcherFootstep") }
            },
            new ClipSpec
            {
                FileName = "Anim_Watcher_Approaching_Creep.fbx",
                Loop = true,
                Events = new[] { (0.25f, "OnWatcherFootstep"), (0.75f, "OnWatcherFootstep") }
            },
            new ClipSpec { FileName = "Anim_Watcher_Exposed_Freeze.fbx", Loop = true, Events = Array.Empty<(float, string)>() },
            new ClipSpec { FileName = "Anim_Watcher_Aggressive_Telegraph.fbx", Loop = true, Events = Array.Empty<(float, string)>() },
            new ClipSpec
            {
                FileName = "Anim_Watcher_Chasing_Sprint.fbx",
                Loop = true,
                Events = new[] { (0.25f, "OnWatcherFootstep"), (0.75f, "OnWatcherFootstep") }
            },
            new ClipSpec { FileName = "Anim_Watcher_Searching_LookAround.fbx", Loop = true, Events = Array.Empty<(float, string)>() },
            new ClipSpec
            {
                FileName = "Anim_Watcher_Closet_Inspect.fbx",
                Loop = true,
                Events = new[] { (0.32f, "OnWatcherClosetScrape"), (0.75f, "OnWatcherClosetScrape") }
            },
            new ClipSpec
            {
                FileName = "Anim_Watcher_Attack_Lunge.fbx",
                Loop = false,
                Events = new[] { (0.40f, "OnWatcherAttackHit") }
            }
        };

        [MenuItem("Original Entity/Watcher/Apply Redesigned Watcher Setup")]
        public static void ApplyAll()
        {
            Debug.Log("[WatcherRedesignedSetup] Starting full redesigned Watcher integration...");

            ConfigureTextures();
            Avatar watcherAvatar = ConfigureRiggedModel();
            Dictionary<string, AnimationClip> clips = ConfigureAnimationClips(watcherAvatar);
            Material mat = UpdateMaterial();
            WatcherProfile profile = UpdateProfileAsset();
            AnimatorController controller = RebuildAnimatorController(clips);
            UpdatePrefab(watcherAvatar, mat, profile, controller);
            UpdateLevelMinus1Scene(profile);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WatcherRedesignedSetup] Completed successfully! All assets, Animator, Prefab, and Nivel-1_Laboratorios.unity updated.");
        }

        private static void ConfigureTextures()
        {
            ConfigureTexture(AlbedoPath, TextureImporterType.Default, sRgb: true);
            ConfigureTexture(NormalPath, TextureImporterType.NormalMap, sRgb: false);
            ConfigureTexture(MaskMapPath, TextureImporterType.Default, sRgb: false);
        }

        private static void ConfigureTexture(string path, TextureImporterType type, bool sRgb)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[WatcherRedesignedSetup] TextureImporter not found at {path}");
                return;
            }

            importer.textureType = type;
            importer.sRGBTexture = sRgb;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.SaveAndReimport();
            Debug.Log($"[WatcherRedesignedSetup] Configured texture: {path} (type={type}, sRGB={sRgb})");
        }

        private static Avatar ConfigureRiggedModel()
        {
            AssetDatabase.ImportAsset(RiggedFbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(RiggedFbxPath) as ModelImporter;
            if (importer == null)
                throw new InvalidOperationException($"ModelImporter not found at {RiggedFbxPath}");

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.isReadable = false;
            importer.SaveAndReimport();

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(RiggedFbxPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Avatar av)
                {
                    Debug.Log($"[WatcherRedesignedSetup] Loaded Watcher Generic Avatar: {av.name} (valid={av.isValid})");
                    return av;
                }
            }

            throw new InvalidOperationException($"No Avatar sub-asset generated for {RiggedFbxPath}");
        }

        private static Dictionary<string, AnimationClip> ConfigureAnimationClips(Avatar watcherAvatar)
        {
            var result = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);

            foreach (ClipSpec spec in ClipSpecs)
            {
                string fbxPath = $"{CustomAnimDir}/{spec.FileName}";
                AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null)
                {
                    Debug.LogWarning($"[WatcherRedesignedSetup] Missing animation FBX: {fbxPath}");
                    continue;
                }

                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = watcherAvatar;
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();

                // Second pass: configure loopTime and AnimationEvents on default clip animations
                ModelImporterClipAnimation[] clipAnims = importer.clipAnimations;
                if (clipAnims == null || clipAnims.Length == 0)
                    clipAnims = importer.defaultClipAnimations;

                if (clipAnims != null && clipAnims.Length > 0)
                {
                    string expectedClipName = Path.GetFileNameWithoutExtension(spec.FileName);
                    for (int i = 0; i < clipAnims.Length; i++)
                    {
                        clipAnims[i].name = i == 0 ? expectedClipName : $"{expectedClipName}_{i}";
                        clipAnims[i].loopTime = spec.Loop;
                        clipAnims[i].loopPose = spec.Loop;
                        clipAnims[i].keepOriginalOrientation = true;
                        clipAnims[i].keepOriginalPositionY = true;
                        clipAnims[i].keepOriginalPositionXZ = true;

                        if (spec.Events != null && spec.Events.Length > 0)
                        {
                            var evts = new AnimationEvent[spec.Events.Length];
                            for (int e = 0; e < spec.Events.Length; e++)
                            {
                                evts[e] = new AnimationEvent
                                {
                                    time = spec.Events[e].normalizedTime,
                                    functionName = spec.Events[e].functionName
                                };
                            }
                            clipAnims[i].events = evts;
                        }
                        else
                        {
                            clipAnims[i].events = Array.Empty<AnimationEvent>();
                        }
                    }

                    importer.clipAnimations = clipAnims;
                    importer.SaveAndReimport();
                }

                AnimationClip loadedClip = null;
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
                for (int i = 0; i < assets.Length; i++)
                {
                    if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                    {
                        loadedClip = clip;
                        break;
                    }
                }

                if (loadedClip != null)
                {
                    EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(loadedClip);
                    bool hasArmaturePelvis = false;
                    bool hasRootRotationCurve = false;
                    for (int i = 0; i < bindings.Length; i++)
                    {
                        if (bindings[i].path == "Armature_Watcher/Root/Pelvis")
                            hasArmaturePelvis = true;
                        if (string.IsNullOrEmpty(bindings[i].path) && bindings[i].propertyName.StartsWith("m_LocalRotation", StringComparison.Ordinal))
                            hasRootRotationCurve = true;
                    }
                    if (!hasArmaturePelvis || hasRootRotationCurve)
                    {
                        Debug.LogError($"[WatcherRedesignedSetup] Hierarchy mismatch in clip {loadedClip.name} ({fbxPath}): hasArmaturePelvis={hasArmaturePelvis}, hasRootRotationCurve={hasRootRotationCurve}");
                    }

                    string key = Path.GetFileNameWithoutExtension(spec.FileName);
                    result[key] = loadedClip;
                    Debug.Log($"[WatcherRedesignedSetup] Configured clip: {loadedClip.name} (loop={spec.Loop}, len={loadedClip.length:F2}s, events={loadedClip.events.Length}, pelvisBound={hasArmaturePelvis})");
                }
                else
                {
                    Debug.LogWarning($"[WatcherRedesignedSetup] No AnimationClip found inside {fbxPath}");
                }
            }

            return result;
        }

        private static Material UpdateMaterial()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
                throw new InvalidOperationException("Universal Render Pipeline/Lit shader not found.");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath) ?? "Assets/Generated/Level-1_Lab/Materials");
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
            Texture2D maskMap = AssetDatabase.LoadAssetAtPath<Texture2D>(MaskMapPath);

            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", albedo);

            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 1.0f);
            if (normal != null) mat.EnableKeyword("_NORMALMAP");

            // MaskMap RGBA: R=Metallic, G=AO, B=0, A=Smoothness -> bind to both _MetallicGlossMap and _OcclusionMap
            mat.SetTexture("_MetallicGlossMap", maskMap);
            mat.SetFloat("_Metallic", 1.0f);
            mat.SetFloat("_Smoothness", 1.0f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic Alpha
            if (maskMap != null) mat.EnableKeyword("_METALLICSPECGLOSSMAP");

            mat.SetTexture("_OcclusionMap", maskMap);
            mat.SetFloat("_OcclusionStrength", 1.0f);

            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);

            EditorUtility.SetDirty(mat);
            Debug.Log($"[WatcherRedesignedSetup] Updated URP/Lit material: {MaterialPath}");
            return mat;
        }

        private static WatcherProfile UpdateProfileAsset()
        {
            WatcherProfile profile = AssetDatabase.LoadAssetAtPath<WatcherProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<WatcherProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            SerializedObject so = new SerializedObject(profile);
            SetFloat(so, "lightVisibilityMultiplier", 1.3f);
            SetFloat(so, "darknessVisibilityMultiplier", 0.6f);
            SetFloat(so, "directStareHalfAngle", 18f);
            SetFloat(so, "peripheralHalfAngle", 55f);
            SetFloat(so, "attentionIncreaseRate", 0.22f);
            SetFloat(so, "peripheralAttentionRate", 0.035f);
            SetFloat(so, "peripheralAttentionCap", 0.38f);
            SetFloat(so, "peripheralAttentionDecayRate", 0.02f);
            SetFloat(so, "backTurnedSpeedMultiplier", 1.5f);
            SetFloat(so, "peripheralSpeedMultiplier", 0.65f);
            SetFloat(so, "flashlightBeamAttentionMultiplier", 1.25f);
            SetFloat(so, "flashlightBeamAggressionPerSecond", 2.5f);
            SetFloat(so, "flashlightConeHalfAngle", 27.5f);
            SetFloat(so, "flashlightBeamRange", 14f);
            SetFloat(so, "closetFlashlightDetectRange", 8f);
            SetFloat(so, "inspectClosetDuration", 5.5f);
            SetFloat(so, "inspectClosetSearchRange", 10f);
            SetFloat(so, "inspectClosetTriggerDistance", 4.5f);
            SetFloat(so, "inspectClosetNoiseExposeThreshold", 0.30f);
            SetFloat(so, "activationRange", 15f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
            Debug.Log($"[WatcherRedesignedSetup] Updated WatcherProfile: {ProfilePath}");
            return profile;
        }

        private static AnimatorController RebuildAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath) ?? "Assets/Generated/Level-1_Lab/Animation");

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            // 11 Required Animator Parameters (Spec Section 5.3)
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("MovementSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsObserving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsExposed", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsAggressive", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsChasing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsSearching", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsInspectingCloset", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsRetreating", AnimatorControllerParameterType.Bool);
            controller.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TwitchTrigger", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            clips.TryGetValue("Anim_Watcher_Dormant", out AnimationClip clipDormant);
            clips.TryGetValue("Anim_Watcher_Idle_Observing", out AnimationClip clipObserve);
            clips.TryGetValue("Anim_Watcher_Stalking_Walk", out AnimationClip clipStalk);
            clips.TryGetValue("Anim_Watcher_Approaching_Creep", out AnimationClip clipApproach);
            clips.TryGetValue("Anim_Watcher_Exposed_Freeze", out AnimationClip clipExposed);
            clips.TryGetValue("Anim_Watcher_Aggressive_Telegraph", out AnimationClip clipAggressive);
            clips.TryGetValue("Anim_Watcher_Chasing_Sprint", out AnimationClip clipChase);
            clips.TryGetValue("Anim_Watcher_Searching_LookAround", out AnimationClip clipSearch);
            clips.TryGetValue("Anim_Watcher_Closet_Inspect", out AnimationClip clipCloset);
            clips.TryGetValue("Anim_Watcher_Attack_Lunge", out AnimationClip clipAttack);

            // States
            AnimatorState stIdle = sm.AddState("Idle", new Vector3(240, 0, 0));
            stIdle.motion = clipDormant != null ? clipDormant : clipObserve;
            sm.defaultState = stIdle;

            AnimatorState stObserve = sm.AddState("Observe", new Vector3(240, 80, 0));
            stObserve.motion = clipObserve != null ? clipObserve : clipDormant;

            // Locomotion 1D BlendTree driven by MovementSpeed
            BlendTree locoTree = new BlendTree
            {
                name = "Locomotion_BlendTree",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "MovementSpeed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locoTree, controller);
            if (clipObserve != null) locoTree.AddChild(clipObserve, 0.0f);
            if (clipStalk != null) locoTree.AddChild(clipStalk, 1.2f);
            if (clipApproach != null) locoTree.AddChild(clipApproach, 1.8f);
            if (clipChase != null) locoTree.AddChild(clipChase, 3.8f);

            AnimatorState stLocomotion = sm.AddState("Locomotion", new Vector3(500, 0, 0));
            stLocomotion.motion = locoTree;

            AnimatorState stExposed = sm.AddState("Exposed", new Vector3(500, 80, 0));
            stExposed.motion = clipExposed;

            AnimatorState stAggressive = sm.AddState("Aggressive", new Vector3(500, 160, 0));
            stAggressive.motion = clipAggressive;

            AnimatorState stChase = sm.AddState("Chase", new Vector3(500, 240, 0));
            stChase.motion = clipChase;

            AnimatorState stSearch = sm.AddState("Search", new Vector3(240, 160, 0));
            stSearch.motion = clipSearch;

            AnimatorState stInspectCloset = sm.AddState("InspectCloset", new Vector3(240, 240, 0));
            stInspectCloset.motion = clipCloset;

            AnimatorState stRetreat = sm.AddState("Retreat", new Vector3(240, 320, 0));
            stRetreat.motion = clipStalk != null ? clipStalk : clipChase;
            stRetreat.speed = 1.45f;

            AnimatorState stAttack = sm.AddState("AttackLunge", new Vector3(760, 120, 0));
            stAttack.motion = clipAttack;

            // High-priority AnyState transitions (canTransitionToSelf = false)
            AddAnyTransition(sm, stAttack, 0.08f, ("AttackTrigger", AnimatorConditionMode.If, 0f));
            AddAnyTransition(sm, stInspectCloset, 0.18f, ("IsInspectingCloset", AnimatorConditionMode.If, 0f));
            AddAnyTransition(sm, stChase, 0.12f, ("IsChasing", AnimatorConditionMode.If, 0f));
            AddAnyTransition(sm, stAggressive, 0.15f, ("IsAggressive", AnimatorConditionMode.If, 0f));
            AddAnyTransition(sm, stExposed, 0.10f, ("IsExposed", AnimatorConditionMode.If, 0f));
            AddAnyTransition(sm, stRetreat, 0.18f, ("IsRetreating", AnimatorConditionMode.If, 0f));
            AddAnyTransition(sm, stSearch, 0.20f, ("IsSearching", AnimatorConditionMode.If, 0f));

            // Core Idle <-> Observe <-> Locomotion transitions
            AddStateTransition(stIdle, stObserve, 0.20f, ("IsObserving", AnimatorConditionMode.If, 0f));
            AddStateTransition(stIdle, stLocomotion, 0.20f, ("IsMoving", AnimatorConditionMode.If, 0f));
            AddStateTransition(stObserve, stLocomotion, 0.18f, ("IsMoving", AnimatorConditionMode.If, 0f));
            AddStateTransition(stObserve, stIdle, 0.25f, ("IsObserving", AnimatorConditionMode.IfNot, 0f), ("IsMoving", AnimatorConditionMode.IfNot, 0f));
            AddStateTransition(stLocomotion, stObserve, 0.20f, ("IsMoving", AnimatorConditionMode.IfNot, 0f), ("IsObserving", AnimatorConditionMode.If, 0f));
            AddStateTransition(stLocomotion, stIdle, 0.25f, ("IsMoving", AnimatorConditionMode.IfNot, 0f), ("IsObserving", AnimatorConditionMode.IfNot, 0f));

            // Exit transitions back to Idle/Locomotion when state flags clear
            AddStateTransition(stExposed, stLocomotion, 0.15f, ("IsExposed", AnimatorConditionMode.IfNot, 0f), ("IsMoving", AnimatorConditionMode.If, 0f));
            AddStateTransition(stExposed, stObserve, 0.18f, ("IsExposed", AnimatorConditionMode.IfNot, 0f), ("IsMoving", AnimatorConditionMode.IfNot, 0f));

            AddStateTransition(stAggressive, stChase, 0.12f, ("IsChasing", AnimatorConditionMode.If, 0f));
            AddStateTransition(stAggressive, stObserve, 0.20f, ("IsAggressive", AnimatorConditionMode.IfNot, 0f), ("IsChasing", AnimatorConditionMode.IfNot, 0f));

            AddStateTransition(stChase, stLocomotion, 0.18f, ("IsChasing", AnimatorConditionMode.IfNot, 0f), ("IsMoving", AnimatorConditionMode.If, 0f));
            AddStateTransition(stChase, stObserve, 0.20f, ("IsChasing", AnimatorConditionMode.IfNot, 0f), ("IsMoving", AnimatorConditionMode.IfNot, 0f));

            AddStateTransition(stSearch, stLocomotion, 0.20f, ("IsSearching", AnimatorConditionMode.IfNot, 0f), ("IsMoving", AnimatorConditionMode.If, 0f));
            AddStateTransition(stSearch, stObserve, 0.20f, ("IsSearching", AnimatorConditionMode.IfNot, 0f), ("IsMoving", AnimatorConditionMode.IfNot, 0f));

            AddStateTransition(stInspectCloset, stRetreat, 0.20f, ("IsInspectingCloset", AnimatorConditionMode.IfNot, 0f), ("IsRetreating", AnimatorConditionMode.If, 0f));
            AddStateTransition(stInspectCloset, stObserve, 0.20f, ("IsInspectingCloset", AnimatorConditionMode.IfNot, 0f), ("IsRetreating", AnimatorConditionMode.IfNot, 0f));

            AddStateTransition(stRetreat, stIdle, 0.25f, ("IsRetreating", AnimatorConditionMode.IfNot, 0f), ("IsMoving", AnimatorConditionMode.IfNot, 0f));
            AddStateTransition(stRetreat, stLocomotion, 0.20f, ("IsRetreating", AnimatorConditionMode.IfNot, 0f), ("IsMoving", AnimatorConditionMode.If, 0f));

            AnimatorStateTransition attackExit = stAttack.AddTransition(stObserve);
            attackExit.hasExitTime = true;
            attackExit.exitTime = 0.92f;
            attackExit.duration = 0.15f;

            EditorUtility.SetDirty(controller);
            Debug.Log($"[WatcherRedesignedSetup] Rebuilt AnimatorController: {ControllerPath} (11 params, {sm.states.Length} states)");
            return controller;
        }

        private static void AddAnyTransition(
            AnimatorStateMachine sm,
            AnimatorState target,
            float duration,
            params (string param, AnimatorConditionMode mode, float threshold)[] conditions)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(target);
            t.hasExitTime = false;
            t.duration = duration;
            t.canTransitionToSelf = false;
            foreach (var c in conditions)
                t.AddCondition(c.mode, c.threshold, c.param);
        }

        private static void AddStateTransition(
            AnimatorState from,
            AnimatorState to,
            float duration,
            params (string param, AnimatorConditionMode mode, float threshold)[] conditions)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            foreach (var c in conditions)
                t.AddCondition(c.mode, c.threshold, c.param);
        }

        private static void UpdatePrefab(Avatar watcherAvatar, Material mat, WatcherProfile profile, AnimatorController controller)
        {
            GameObject riggedFbx = AssetDatabase.LoadAssetAtPath<GameObject>(RiggedFbxPath);
            if (riggedFbx == null)
                throw new InvalidOperationException($"Rigged FBX not found at {RiggedFbxPath}");

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                root.layer = 0; // Default layer so gaze raycasts hit cleanly

                // Remove legacy visual children (keep Eye if present)
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = root.transform.GetChild(i);
                    if (child.name == "Eye") continue;
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }

                // Ensure Eye at (0, 2.38, 0.12)
                Transform eye = root.transform.Find("Eye");
                if (eye == null)
                {
                    GameObject eyeObj = new GameObject("Eye");
                    eye = eyeObj.transform;
                    eye.SetParent(root.transform, false);
                }
                eye.localPosition = new Vector3(0f, 2.38f, 0.12f);
                eye.localRotation = Quaternion.identity;

                // Instantiate rigged visual FBX
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(riggedFbx, root.transform);
                visual.name = "Watcher_Visual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                SetLayerRecursive(visual, 0);
                RemoveMissingScriptsRecursive(root);

                // Ensure the visual front (chest ID badge) faces +Z (root forward)
                Transform chestBone = FindDeepChild(visual.transform, "Chest");
                Transform badgeBone = FindDeepChild(visual.transform, "Badge_Lanyard");
                if (chestBone != null && badgeBone != null && badgeBone.position.z < chestBone.position.z)
                {
                    visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    Debug.Log("[WatcherRedesignedSetup] Rotated Watcher_Visual 180 deg around Y so front/badge faces +Z.");
                }

                // Assign URP/Lit material to all SkinnedMeshRenderers and build LODGroup
                SkinnedMeshRenderer[] renderers = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Renderer lod0 = null, lod1 = null, lod2 = null;
                foreach (SkinnedMeshRenderer smr in renderers)
                {
                    smr.sharedMaterial = mat;
                    smr.updateWhenOffscreen = true;
                    string n = smr.name;
                    if (n.IndexOf("LOD0", StringComparison.OrdinalIgnoreCase) >= 0) lod0 = smr;
                    else if (n.IndexOf("LOD1", StringComparison.OrdinalIgnoreCase) >= 0) lod1 = smr;
                    else if (n.IndexOf("LOD2", StringComparison.OrdinalIgnoreCase) >= 0) lod2 = smr;
                }

                LODGroup lodGroup = visual.GetComponent<LODGroup>();
                if (lodGroup == null) lodGroup = visual.AddComponent<LODGroup>();
                var lods = new List<LOD>();
                if (lod0 != null) lods.Add(new LOD(0.45f, new[] { lod0 }));
                if (lod1 != null) lods.Add(new LOD(0.18f, new[] { lod1 }));
                if (lod2 != null) lods.Add(new LOD(0.03f, new[] { lod2 }));
                if (lods.Count > 0)
                {
                    lodGroup.SetLODs(lods.ToArray());
                    lodGroup.RecalculateBounds();
                }

                // Configure Animator on Watcher_Visual
                Animator anim = visual.GetComponent<Animator>();
                if (anim == null) anim = visual.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller;
                anim.avatar = watcherAvatar;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                // Remove any stray Animator on root so there's only one Animator
                Animator rootAnim = root.GetComponent<Animator>();
                if (rootAnim != null) UnityEngine.Object.DestroyImmediate(rootAnim);

                // Add Animation Event relay on Watcher_Visual
                WatcherAnimationEventRelay relay = visual.GetComponent<WatcherAnimationEventRelay>();
                if (relay == null) relay = visual.AddComponent<WatcherAnimationEventRelay>();

                // Configure NavMeshAgent (height=2.10, radius=0.35 — strictly < 2.22m lintels)
                NavMeshAgent agent = root.GetComponent<NavMeshAgent>() ?? root.AddComponent<NavMeshAgent>();
                agent.height = 2.10f;
                agent.radius = 0.35f;
                agent.baseOffset = 0f;
                agent.angularSpeed = 180f;
                agent.acceleration = 8f;
                agent.stoppingDistance = 0.50f;
                agent.autoBraking = true;

                // Configure CapsuleCollider (height=2.55, radius=0.32, center=(0,1.275,0))
                CapsuleCollider capsule = root.GetComponent<CapsuleCollider>() ?? root.AddComponent<CapsuleCollider>();
                capsule.height = 2.55f;
                capsule.radius = 0.32f;
                capsule.center = new Vector3(0f, 1.275f, 0f);
                capsule.isTrigger = false;

                // Ensure kinematic Rigidbody so NavMeshAgent never physically snags on lintels
                Rigidbody rb = root.GetComponent<Rigidbody>() ?? root.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;

                // Core Watcher components
                WatcherPerception perception = root.GetComponent<WatcherPerception>() ?? root.AddComponent<WatcherPerception>();
                WatcherAttentionSystem attention = root.GetComponent<WatcherAttentionSystem>() ?? root.AddComponent<WatcherAttentionSystem>();
                WatcherTerritoryBounds territory = root.GetComponent<WatcherTerritoryBounds>() ?? root.AddComponent<WatcherTerritoryBounds>();
                WatcherController watcherController = root.GetComponent<WatcherController>() ?? root.AddComponent<WatcherController>();
                WatcherAnimationController animCtrl = root.GetComponent<WatcherAnimationController>() ?? root.AddComponent<WatcherAnimationController>();
                WatcherVisualCorruption visualCorruption = root.GetComponent<WatcherVisualCorruption>() ?? root.AddComponent<WatcherVisualCorruption>();
                WatcherAudioController audioCtrl = root.GetComponent<WatcherAudioController>() ?? root.AddComponent<WatcherAudioController>();

                // Wire serialized references
                WirePerception(perception, eye, profile);
                WireAttention(attention, profile, perception);
                WireController(watcherController, profile, agent, perception, attention, territory, anim, eye);
                WireAnimController(animCtrl, watcherController, agent, anim, visual.transform);
                WireVisualCorruption(visualCorruption, watcherController);
                WireAudioController(audioCtrl, watcherController, visualCorruption, relay);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[WatcherRedesignedSetup] Updated Prefab: {PrefabPath} (LODs={lods.Count}, AgentH=2.10, CapsuleH=2.55, EyeY=2.38)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void WirePerception(WatcherPerception perception, Transform eye, WatcherProfile profile)
        {
            SerializedObject so = new SerializedObject(perception);
            so.FindProperty("eye").objectReferenceValue = eye;
            so.FindProperty("profile").objectReferenceValue = profile;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireAttention(WatcherAttentionSystem attention, WatcherProfile profile, WatcherPerception perception)
        {
            SerializedObject so = new SerializedObject(attention);
            so.FindProperty("profile").objectReferenceValue = profile;
            so.FindProperty("perception").objectReferenceValue = perception;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireController(
            WatcherController ctrl,
            WatcherProfile profile,
            NavMeshAgent agent,
            WatcherPerception perception,
            WatcherAttentionSystem attention,
            WatcherTerritoryBounds territory,
            Animator anim,
            Transform eye)
        {
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("profile").objectReferenceValue = profile;
            so.FindProperty("agent").objectReferenceValue = agent;
            so.FindProperty("perception").objectReferenceValue = perception;
            so.FindProperty("attention").objectReferenceValue = attention;
            so.FindProperty("territoryBounds").objectReferenceValue = territory;
            so.FindProperty("animator").objectReferenceValue = anim;
            so.FindProperty("eye").objectReferenceValue = eye;
            SerializedProperty activateRangeProp = so.FindProperty("activateWhenPlayerInRange");
            if (activateRangeProp != null) activateRangeProp.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireAnimController(
            WatcherAnimationController animCtrl,
            WatcherController ctrl,
            NavMeshAgent agent,
            Animator anim,
            Transform visualRoot)
        {
            Transform neck01 = FindDeepChild(visualRoot, "Neck_01");
            Transform neck02 = FindDeepChild(visualRoot, "Neck_02");
            Transform neck03 = FindDeepChild(visualRoot, "Neck_03");
            Transform head = FindDeepChild(visualRoot, "Head");

            SerializedObject so = new SerializedObject(animCtrl);
            so.FindProperty("controller").objectReferenceValue = ctrl;
            so.FindProperty("agent").objectReferenceValue = agent;
            so.FindProperty("animator").objectReferenceValue = anim;
            so.FindProperty("visualRoot").objectReferenceValue = visualRoot;
            so.FindProperty("neck01").objectReferenceValue = neck01;
            so.FindProperty("neck02").objectReferenceValue = neck02;
            so.FindProperty("neck03").objectReferenceValue = neck03;
            so.FindProperty("head").objectReferenceValue = head;
            so.ApplyModifiedPropertiesWithoutUndo();

            Debug.Log($"[WatcherRedesignedSetup] Wired neck/head bones: Neck_01={neck01 != null}, Neck_02={neck02 != null}, Neck_03={neck03 != null}, Head={head != null}");
        }

        private static void WireVisualCorruption(WatcherVisualCorruption corruption, WatcherController ctrl)
        {
            SerializedObject so = new SerializedObject(corruption);
            so.FindProperty("watcher").objectReferenceValue = ctrl;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireAudioController(
            WatcherAudioController audioCtrl,
            WatcherController ctrl,
            WatcherVisualCorruption corruption,
            WatcherAnimationEventRelay relay)
        {
            AudioClip attackClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AttackAudioPath);
            AudioClip footstepClip = AssetDatabase.LoadAssetAtPath<AudioClip>(FootstepAudioPath) ??
                                     AssetDatabase.LoadAssetAtPath<AudioClip>(FootstepFallbackPath);
            AudioClip scrapeClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClosetScrapeAudioPath);
            AudioClip droneClip = AssetDatabase.LoadAssetAtPath<AudioClip>(DroneAudioPath);
            AudioClip raspClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RaspAudioPath);
            AudioClip exhaleClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ExhaleAudioPath);

            SerializedObject so = new SerializedObject(audioCtrl);
            so.FindProperty("watcher").objectReferenceValue = ctrl;
            so.FindProperty("visualCorruption").objectReferenceValue = corruption;
            so.FindProperty("attackStingerClip").objectReferenceValue = attackClip;
            so.FindProperty("footstepClip").objectReferenceValue = footstepClip;
            so.FindProperty("closetScrapeClip").objectReferenceValue = scrapeClip;
            so.FindProperty("gazeDroneClip").objectReferenceValue = droneClip;
            so.FindProperty("raspClip").objectReferenceValue = raspClip;
            so.FindProperty("exhaleClip").objectReferenceValue = exhaleClip;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (relay != null)
            {
                SerializedObject rso = new SerializedObject(relay);
                rso.FindProperty("audioController").objectReferenceValue = audioCtrl;
                rso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void UpdateLevelMinus1Scene(WatcherProfile profile)
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogWarning($"[WatcherRedesignedSetup] Scene not found: {ScenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject watcherPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

            // Locate or replace Watcher_Entity01 cleanly from Watcher.prefab
            GameObject existingWatcher = GameObject.Find("Watcher_Entity01");
            Transform parent = existingWatcher != null ? existingWatcher.transform.parent : null;

            // Relocate out of stairwell vestibule (21,0,21) into Level -1 North Corridor patrol area (11.50, 0.00, 17.80)
            Vector3 targetPos = new Vector3(11.50f, 0.00f, 17.80f);
            Quaternion targetRot = Quaternion.Euler(0f, 90f, 0f);

            if (existingWatcher != null)
            {
                // Preserve any WatcherActivationTrigger references in the scene before replacing
                WatcherController oldCtrl = existingWatcher.GetComponent<WatcherController>();
                WatcherActivationTrigger[] triggers = UnityEngine.Object.FindObjectsByType<WatcherActivationTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);

                GameObject newWatcher = (GameObject)PrefabUtility.InstantiatePrefab(watcherPrefab, scene);
                newWatcher.name = "Watcher_Entity01";
                if (parent != null) newWatcher.transform.SetParent(parent, true);
                newWatcher.transform.position = targetPos;
                newWatcher.transform.rotation = targetRot;
                newWatcher.layer = 0;

                WatcherController newCtrl = newWatcher.GetComponent<WatcherController>();
                foreach (WatcherActivationTrigger trig in triggers)
                {
                    SerializedObject tso = new SerializedObject(trig);
                    SerializedProperty watcherProp = tso.FindProperty("watcher");
                    if (watcherProp != null && (watcherProp.objectReferenceValue == oldCtrl || watcherProp.objectReferenceValue == null))
                    {
                        watcherProp.objectReferenceValue = newCtrl;
                        tso.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(trig);
                    }
                }

                UnityEngine.Object.DestroyImmediate(existingWatcher);
                EditorUtility.SetDirty(newWatcher);
                Debug.Log($"[WatcherRedesignedSetup] Refreshed Watcher_Entity01 in {ScenePath} at {targetPos}");
            }
            else if (watcherPrefab != null)
            {
                GameObject newWatcher = (GameObject)PrefabUtility.InstantiatePrefab(watcherPrefab, scene);
                newWatcher.name = "Watcher_Entity01";
                newWatcher.transform.position = targetPos;
                newWatcher.transform.rotation = targetRot;
                newWatcher.layer = 0;
                Debug.Log($"[WatcherRedesignedSetup] Instantiated Watcher_Entity01 in {ScenePath} at {targetPos}");
            }

            // Ensure RuntimeNavMeshBuilder keeps agentHeight = 1.85f and agentRadius = 0.35f
            RuntimeNavMeshBuilder[] builders = UnityEngine.Object.FindObjectsByType<RuntimeNavMeshBuilder>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (RuntimeNavMeshBuilder b in builders)
            {
                SerializedObject bso = new SerializedObject(b);
                SetFloat(bso, "agentHeight", 1.85f);
                SetFloat(bso, "agentRadius", 0.35f);
                bso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(b);
            }

            // Ensure HidingCloset_Cap2 has InspectStandPoint at world (18.30, 0.00, 3.80)
            GameObject closet = GameObject.Find("HidingCloset_Cap2");
            if (closet != null)
            {
                Transform standPoint = closet.transform.Find("InspectStandPoint");
                if (standPoint == null)
                {
                    GameObject sp = new GameObject("InspectStandPoint");
                    standPoint = sp.transform;
                    standPoint.SetParent(closet.transform, true);
                }
                standPoint.position = new Vector3(18.30f, 0.00f, 3.80f);
                standPoint.rotation = Quaternion.LookRotation(
                    (new Vector3(18.30f, 0.00f, 2.55f) - standPoint.position).normalized,
                    Vector3.up);
                EditorUtility.SetDirty(closet);
                Debug.Log("[WatcherRedesignedSetup] Ensured InspectStandPoint on HidingCloset_Cap2 at (18.30, 0.00, 3.80)");
            }

            // Trim shadow-casting punctual lights in Nivel-1 so the Flashlight keeps full shadow atlas resolution
            Light[] sceneLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var shadowLights = new List<Light>();
            for (int i = 0; i < sceneLights.Length; i++)
            {
                Light l = sceneLights[i];
                if (l != null && l.type != LightType.Directional && l.shadows != LightShadows.None)
                    shadowLights.Add(l);
            }
            shadowLights.Sort((a, b) => (b.intensity * b.range).CompareTo(a.intensity * a.range));
            int keptShadows = 0;
            for (int i = 0; i < shadowLights.Count; i++)
            {
                if (i < 3)
                {
                    keptShadows++;
                }
                else
                {
                    shadowLights[i].shadows = LightShadows.None;
                    EditorUtility.SetDirty(shadowLights[i]);
                }
            }
            if (shadowLights.Count > 3)
                Debug.Log($"[WatcherRedesignedSetup] Kept shadows on top {keptShadows} punctual lights; disabled shadows on {shadowLights.Count - keptShadows} fill lights to protect Flashlight shadow atlas.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[WatcherRedesignedSetup] Saved scene: {ScenePath}");
        }

        private static void RemoveMissingScriptsRecursive(GameObject obj)
        {
            if (obj == null) return;
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(obj);
            foreach (Transform child in obj.transform)
                RemoveMissingScriptsRecursive(child.gameObject);
        }

        private static Transform FindDeepChild(Transform parent, string childName)
        {
            if (parent == null) return null;
            Transform[] all = parent.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == childName)
                    return all[i];
            }
            return null;
        }

        private static void SetLayerRecursive(GameObject obj, int layer)
        {
            obj.layer = layer;
            foreach (Transform child in obj.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        private static void SetFloat(SerializedObject so, string propName, float value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.floatValue = value;
        }
    }
}
