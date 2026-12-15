using System;
using System.Collections.Generic;
using System.IO;
using Bodycam.Gameplay;
using Bodycam.Player;
using OriginalEntity.Environment;
using OriginalEntity.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the playable Level -1 — Sector B: Laboratories & Bio-Research scene for Original Entity (Unity 6 URP 17.7.0).
/// Integrates full PBR Roughness->MetallicGlossMap packing, clean RGBA decals (WatcherWall, BloodDry, ContamSlime),
/// valid ACES+Bloom+Vignette+FilmGrain VolumeProfile, 11 Box-Projected ReflectionProbes, downward SpotLights,
/// ColdRoom mist + pipe steam particles, surgical FBX patches (Door_BSL3_Mid, Door_Synthesis_W, Hood niches, 07A->07C),
/// hollow HidingSpot locker (HidingCloset_Cap2), Wayfinding B-01..09, PC Sector B screens, and LevelMinus1GameplayBootstrap.
/// </summary>
public static class LevelMinus1LabMapBuilder
{
    const string MapRoot = "Assets/RESOURCES/3D models/Maps/Nivel-1";
    const string Level0TexRoot = "Assets/RESOURCES/3D models/Maps/Nivel0/Texturas";
    const string Assets3DRoot = "Assets/RESOURCES/3D models/Assets";
    const string ArchFbxPath = MapRoot + "/Level-1_Architecture.fbx";
    const string LayoutJsonPath = MapRoot + "/level-1_layout.json";
    const string GeneratedRoot = "Assets/Generated/Level-1_Lab";
    const string MatFolder = GeneratedRoot + "/Materials";
    const string MaskFolder = GeneratedRoot + "/Textures";
    const string MeshFolder = GeneratedRoot + "/Meshes";
    const string ProbeFolder = GeneratedRoot + "/Probes";
    const string PrefabFolder = GeneratedRoot + "/Prefabs";
    const string ScenePath = "Assets/Scenes/Nivel-1_Laboratorios.unity";
    const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";

    [Serializable] class LayoutData { public MetaData meta; public ZoneEntry[] zones; public PropEntry[] props; public DoorEntry[] doors; public LightEntry[] lights; public TriggerEntry[] triggers; }
    [Serializable] class MetaData { public string level; public float[] dimensions_m; public float ceiling_height_m; public SpawnData player_spawn; }
    [Serializable] class SpawnData { public float[] pos; public float rotY; }
    [Serializable] class ZoneEntry { public string mesh; public string surface; }
    [Serializable] class PropEntry { public string id; public string asset; public float[] pos; public float rotY; public float rotX; public float[] scale; public string tag; public string wayfindingCell; public string screenVariant; }
    [Serializable] class DoorEntry { public string id; public string asset; public float[] pos; public float rotY; public float[] scale; public bool locked; public float openAngle; public float swingDir; public float maxOpenAngle; }
    [Serializable] class LightEntry { public string name; public float[] pos; public string hex; public float intensity; public float range; public bool shadows; }
    [Serializable] class TriggerEntry { public string name; public float[] pos; public float[] size; public string note; }

    [MenuItem("Tools/Original Entity/Build Level -1 (Laboratories)")]
    public static void BuildLevelMinus1()
    {
        try
        {
            EnsureFolders();
            OriginalEntityGfxPipeline.ConfigureProjectTextures();
            AssetDatabase.Refresh();

            if (!File.Exists(LayoutJsonPath))
                throw new FileNotFoundException("Missing layout manifest: " + LayoutJsonPath);

            var layout = JsonUtility.FromJson<LayoutData>(File.ReadAllText(LayoutJsonPath));
            var archMaterials = BuildArchitectureMaterials();
            var propPrefabs = new Dictionary<string, GameObject>();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("LevelMinus1_SectorB_Laboratories").transform;

            // 1. Architecture (9 watertight zones + surgical FBX carve & washroom tile/SCADA-B splits)
            var archBounds = BuildArchitecture(root, layout, archMaterials);

            // 2. Contamination Slime Decals & Atmospheric Mist/Steam Particles
            BuildDecalsAndAtmosphere(root, archMaterials);

            // 3. Props (GPU-instanced shared Prefabs + Wayfinding B-01..09 + Sector B PC screens + hollow HidingCloset)
            var propsParent = CreateGroup(root, "Props");
            Bounds propsBounds = new Bounds();
            bool hasPropBounds = false;
            foreach (var p in layout.props)
            {
                bool isHidingCloset = p.id == "HidingCloset_Cap2";
                var prefab = GetOrCreatePropPrefab(p.asset, propPrefabs, hollowCollider: isHidingCloset);
                if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, propsParent);
                inst.name = p.id;
                Vector3 pos = ToVec3(p.pos);
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(p.rotX, p.rotY, 0f);
                inst.transform.localScale = ToVec3(p.scale);

                if (!string.IsNullOrEmpty(p.wayfindingCell))
                    OriginalEntityGfxPipeline.ApplyWayfindingCell(inst, p.wayfindingCell, true, MatFolder, MaskFolder);
                if (!string.IsNullOrEmpty(p.screenVariant))
                    OriginalEntityGfxPipeline.ApplyScreenVariant(inst, p.screenVariant, MatFolder, MaskFolder);

                if (isHidingCloset)
                    ConfigureHidingClosetInScene(inst);

                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (!hasPropBounds) { propsBounds = r.bounds; hasPropBounds = true; }
                    else propsBounds.Encapsulate(r.bounds);
                }

                bool isPickup = !string.IsNullOrEmpty(p.tag) && (p.tag.StartsWith("Pickup_") || p.tag.StartsWith("HidingSpot_"));
                if (!isPickup)
                    SetStaticRecursive(inst, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            }
            Debug.Log($"[LEVEL -1] Props world bounds: min={propsBounds.min}, max={propsBounds.max} (inside arch: {archBounds.Contains(propsBounds.center)})");

            // 4. 1:1 Hinged Interactive Doors (Unified 'E' interaction)
            var doorsParent = CreateGroup(root, "Doors");
            foreach (var d in layout.doors)
            {
                var prefab = GetOrCreatePropPrefab(d.asset, propPrefabs);
                if (prefab == null) continue;

                var doorPivot = new GameObject(d.id);
                doorPivot.transform.SetParent(doorsParent, false);
                doorPivot.transform.position = ToVec3(d.pos);
                doorPivot.transform.rotation = Quaternion.Euler(0f, d.rotY, 0f);

                var meshChild = (GameObject)PrefabUtility.InstantiatePrefab(prefab, doorPivot.transform);
                meshChild.name = "DoorLeaf";
                meshChild.transform.localPosition = Vector3.zero;
                meshChild.transform.localRotation = Quaternion.identity;
                meshChild.transform.localScale = ToVec3(d.scale);

                var interactable = doorPivot.AddComponent<InteractableDoor>();
                float dir = Mathf.Approximately(d.swingDir, 0f) ? 1f : d.swingDir;
                float maxOpen = d.maxOpenAngle > 1f ? d.maxOpenAngle : 92f;
                interactable.Configure(d.locked, d.openAngle * dir, dir, maxOpen);
            }

            // 5. URP Lighting (downward SpotLights), Valid ACES+Bloom VolumeProfile & 11 ReflectionProbes
            Transform probesRoot = BuildLightingAndPostProcessing(root, layout);

            // 6. Narrative Triggers (Chapters 2 & 3) & Player with LevelMinus1GameplayBootstrap
            BuildGameplayMarkers(root, layout);
            PlacePlayer(layout);

            // 7. Bake ReflectionProbes cubemaps
            OriginalEntityGfxPipeline.BakeProbesIfPossible(probesRoot, ProbeFolder);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureSceneInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[LEVEL -1] Built successfully: {ScenePath} | Props={layout.props.Length}, InteractiveDoors={layout.doors.Length}, Lights={layout.lights.Length}");
        }
        catch (Exception ex)
        {
            Debug.LogError("[LEVEL -1] Build failed: " + ex);
            throw;
        }
    }

    // ------------------------- ARCHITECTURE -------------------------
    static Bounds BuildArchitecture(Transform root, LayoutData layout, Dictionary<string, Material> archMats)
    {
        var archAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ArchFbxPath);
        if (archAsset == null)
            throw new FileNotFoundException("Could not load architecture FBX: " + ArchFbxPath);

        var archRoot = (GameObject)PrefabUtility.InstantiatePrefab(archAsset, root);
        archRoot.name = "Architecture";
        // Compensate Unity's +Z FBX forward import (180 deg Y) so Architecture aligns 1:1 with Blender X/Y coordinates
        archRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
        archRoot.transform.localScale = Vector3.one;

        var surfaceLookup = new Dictionary<string, SurfaceType>();
        if (layout.zones != null)
        {
            foreach (var z in layout.zones)
                if (Enum.TryParse<SurfaceType>(z.surface, true, out var st))
                    surfaceLookup[z.mesh] = st;
        }

        var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                    StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI |
                    StaticEditorFlags.ReflectionProbeStatic;

        Bounds totalBounds = new Bounds();
        bool hasBounds = false;

        foreach (var mr in archRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            var go = mr.gameObject;
            GameObjectUtility.SetStaticEditorFlags(go, flags);

            var shared = mr.sharedMaterials;
            var remapped = new Material[shared.Length];
            for (int i = 0; i < shared.Length; i++)
            {
                string mName = shared[i] != null ? shared[i].name : "";
                remapped[i] = archMats.TryGetValue(mName, out var urpMat) ? urpMat : shared[i];
            }
            mr.sharedMaterials = remapped;
            mr.shadowCastingMode = ShadowCastingMode.TwoSided;

            if (go.GetComponent<MeshCollider>() == null)
                go.AddComponent<MeshCollider>();

            // Surgical non-destructive FBX patches
            if (go.name == "Zone_03_BSL3AndColdRoom")
            {
                // Carve clean doorway tunnel through perpendicular wall bisecting Door_BSL3_Mid (max Z=15.57 keeps solid 7cm jamb for Door_BSL3_Inner at Z=15.64!)
                var carves = new List<OriginalEntityGfxPipeline.MeshCarveBox>
                {
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(2.90f, 0.008f, 12.90f),
                        new Vector3(3.82f, 2.22f, 15.57f),
                        OriginalEntityGfxPipeline.NormalFilter.Any)
                };
                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, carves, null);
            }
            else if (go.name == "Zone_04_SynthesisAndHazmat")
            {
                var carves = new List<OriginalEntityGfxPipeline.MeshCarveBox>
                {
                    // Carve ONLY counter/cabinet geometry sealing Door_Synthesis_W (Z ∈ [8.25, 10.20])
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(8.88f, 0.02f, 8.25f),
                        new Vector3(10.10f, 1.25f, 10.20f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Encimera", "Gabinete" }),
                    // Carve ONLY counter/cabinet niche under Hood_Synthesis_Main
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(11.30f, 0.02f, 15.70f),
                        new Vector3(12.90f, 1.15f, 16.78f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Encimera", "Gabinete" })
                };

                var splits = new List<OriginalEntityGfxPipeline.MeshMaterialSplitRule>();
                if (archMats.TryGetValue("Mat_L1_AzulejoBano", out var tileMat))
                {
                    // Ceramic bathroom tile in 04B_Hazmat_Washroom (X 6.8..9.6, Z 2.0..5.4)
                    splits.Add(new OriginalEntityGfxPipeline.MeshMaterialSplitRule
                    {
                        WorldBounds = new Bounds(new Vector3(8.2f, 1.6f, 3.7f), new Vector3(2.85f, 3.1f, 3.45f)),
                        Filter = OriginalEntityGfxPipeline.NormalFilter.NonFloor,
                        SourceMaterialContains = new[] { "Hormigon", "PanelLab" },
                        TargetMaterial = tileMat
                    });
                }

                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, carves, splits);
            }
            else if (go.name == "Zone_06_ChemSynthesisAndAnalysis")
            {
                // Carve ONLY counter/cabinet niche under Hood_ChemSynth
                var carves = new List<OriginalEntityGfxPipeline.MeshCarveBox>
                {
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(26.40f, 0.02f, 21.00f),
                        new Vector3(28.00f, 1.15f, 22.18f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Encimera", "Gabinete" })
                };
                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, carves, null);
            }
            else if (go.name == "Zone_07_CentrifugeArray")
            {
                // Carve ONLY counter/cabinet geometry (never PanelLab walls!) for Sink_Cent_W nook (24.25, 0, 9.1)
                var carves = new List<OriginalEntityGfxPipeline.MeshCarveBox>
                {
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(23.62f, 0.02f, 8.40f),
                        new Vector3(24.75f, 1.15f, 9.80f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Encimera", "Gabinete" })
                };
                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, carves, null);
            }
            else if (go.name == "Zone_08_SecurityCommand")
            {
                // Swap the east SCADA monitor in 08A to Mat_L1_SCADA_B so the 2 monitors are distinct!
                var splits = new List<OriginalEntityGfxPipeline.MeshMaterialSplitRule>();
                if (archMats.TryGetValue("Mat_L1_SCADA_B", out var scadaB))
                {
                    splits.Add(new OriginalEntityGfxPipeline.MeshMaterialSplitRule
                    {
                        WorldBounds = new Bounds(new Vector3(39.8f, 1.8f, 21.8f), new Vector3(3.5f, 2.5f, 1.5f)),
                        Filter = OriginalEntityGfxPipeline.NormalFilter.Any,
                        SourceMaterialContains = new[] { "SCADA" },
                        TargetMaterial = scadaB
                    });
                }
                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, null, splits);
            }

            var surf = go.GetComponent<FootstepSurface>() ?? go.AddComponent<FootstepSurface>();
            SurfaceType st = surfaceLookup.TryGetValue(go.name, out var mapped) ? mapped : SurfaceType.Concrete;
            var so = new SerializedObject(surf);
            var prop = so.FindProperty("surfaceType");
            if (prop != null)
            {
                prop.enumValueIndex = (int)st;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (!hasBounds) { totalBounds = mr.bounds; hasBounds = true; }
            else totalBounds.Encapsulate(mr.bounds);
        }

        Debug.Log($"[LEVEL -1] Architecture world bounds: min={totalBounds.min}, max={totalBounds.max}, size={totalBounds.size}");
        return totalBounds;
    }

    // ------------------------- CONTAMINATION DECALS & ATMOSPHERIC PARTICLES -------------------------
    static void BuildDecalsAndAtmosphere(Transform root, Dictionary<string, Material> archMats)
    {
        var envParent = CreateGroup(root, "Atmosphere_And_Decals");

        // Contamination Slime decals (TEX-03: Crawler trail in 09B, Hazmat spill in 04C, ColdRoom seepage in 03F)
        if (archMats.TryGetValue("Mat_L1_ContamSlime", out var slimeMat))
        {
            void MakeDecalQuad(string name, Vector3 pos, Vector3 euler, Vector3 scale)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = name;
                q.transform.SetParent(envParent, false);
                q.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
                q.transform.localScale = scale;
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = slimeMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 09B_EmergencyWash: Crawler trail climbing south wall toward TornDuct_Crawler_09B
            MakeDecalQuad("Decal_Slime_CrawlerWall_09B", new Vector3(28.5f, 1.55f, 2.04f), new Vector3(0f, 180f, 0f), new Vector3(1.85f, 2.25f, 1f));
            MakeDecalQuad("Decal_Slime_CrawlerFloor_09B", new Vector3(28.5f, 0.015f, 2.85f), new Vector3(90f, 15f, 0f), new Vector3(1.8f, 1.6f, 1f));
            // 04C_Hazmat: subtle bio-slime puddle near crates
            MakeDecalQuad("Decal_Slime_Hazmat_04C", new Vector3(12.2f, 0.015f, 3.65f), new Vector3(90f, 110f, 0f), new Vector3(1.4f, 1.4f, 1f));
            // 03F_ColdRoom: biological seepage near cryo units
            MakeDecalQuad("Decal_Slime_ColdRoom_03F", new Vector3(1.75f, 0.015f, 6.2f), new Vector3(90f, 45f, 0f), new Vector3(1.3f, 1.3f, 1f));
        }

        // Cold creeping mist in ColdRoom (3.4, 0.2, 6.2)
        var coldMist = new GameObject("Particles_ColdRoom_Mist");
        coldMist.transform.SetParent(envParent, false);
        coldMist.transform.position = new Vector3(3.4f, 0.25f, 6.2f);
        coldMist.AddComponent<AmbientAtmosphericParticles>().Configure(
            AmbientAtmosphericParticles.EffectKind.ColdMist, new Vector3(5.2f, 0.5f, 6.5f), 8f);

        // Escaping pipe steam in UtilityShaft (10.5, 2.1, 21.0) & EmergencyWashCorridor (28.5, 2.3, 2.6)
        var steamUtil = new GameObject("Particles_Steam_UtilityShaft");
        steamUtil.transform.SetParent(envParent, false);
        steamUtil.transform.position = new Vector3(10.5f, 2.15f, 21.0f);
        steamUtil.AddComponent<AmbientAtmosphericParticles>().Configure(
            AmbientAtmosphericParticles.EffectKind.PipeSteam, new Vector3(0.4f, 0.2f, 0.4f), 14f);

        var steamWash = new GameObject("Particles_Steam_EmergencyWash");
        steamWash.transform.SetParent(envParent, false);
        steamWash.transform.position = new Vector3(28.5f, 2.35f, 2.6f);
        steamWash.AddComponent<AmbientAtmosphericParticles>().Configure(
            AmbientAtmosphericParticles.EffectKind.PipeSteam, new Vector3(0.6f, 0.2f, 0.4f), 14f);
    }

    // ------------------------- PROP PREFABS & MATERIALS -------------------------
    static GameObject GetOrCreatePropPrefab(string relAsset, Dictionary<string, GameObject> cache, bool hollowCollider = false)
    {
        string cacheKey = hollowCollider ? relAsset + "#hollow" : relAsset;
        if (cache.TryGetValue(cacheKey, out var existing))
            return existing;

        string objPath = $"{Assets3DRoot}/{relAsset}";
        var srcObj = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
        if (srcObj == null)
        {
            Debug.LogWarning("[LEVEL -1] Missing prop asset: " + objPath);
            return null;
        }

        string baseName = Path.GetFileNameWithoutExtension(relAsset);
        string prefabName = hollowCollider ? $"PF_{baseName}_Hollow" : $"PF_{baseName}";
        string prefabPath = $"{PrefabFolder}/{prefabName}.prefab";
        var mtlMats = OriginalEntityGfxPipeline.BuildMaterialsFromMtl(Path.ChangeExtension(objPath, ".mtl"), MatFolder, MaskFolder);

        var temp = (GameObject)PrefabUtility.InstantiatePrefab(srcObj);
        temp.name = prefabName;
        PrefabUtility.UnpackPrefabInstance(temp, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        foreach (var mr in temp.GetComponentsInChildren<MeshRenderer>(true))
        {
            var cur = mr.sharedMaterials;
            var mapped = new Material[cur.Length];
            for (int i = 0; i < cur.Length; i++)
            {
                string key = cur[i] != null ? cur[i].name : "";
                mapped[i] = mtlMats.TryGetValue(key, out var m) ? m : cur[i];
            }
            mr.sharedMaterials = mapped;
        }

        bool skipCollider = baseName.Contains("Reloj") || baseName.Contains("Camara") ||
                            baseName.Contains("Lector") || baseName.Contains("Tarjeta") ||
                            baseName.Contains("Llave") || baseName.Contains("SenalWayfinding") ||
                            baseName.Contains("LuzEmergencia") || baseName.Contains("Baliza") ||
                            baseName.Contains("LamparaQuirurgica") || baseName.Contains("DuctoArrancado") ||
                            baseName.Contains("ClutterEscritorio") || baseName.Contains("MarcoFoto") ||
                            baseName.Contains("Expediente") || baseName.Contains("SetCristaleria") ||
                            baseName.Contains("PizarraBlanca");

        if (hollowCollider)
        {
            // Hollow collider walls so player can enter/hide inside PArmarioSeguridad without solid-box ejection!
            var b = ComputeLocalBounds(temp);
            float t = 0.05f;
            void AddWallCol(string colName, Vector3 c, Vector3 s, bool isTrigger = false)
            {
                var g = new GameObject(colName);
                g.transform.SetParent(temp.transform, false);
                var bc = g.AddComponent<BoxCollider>();
                bc.center = c;
                bc.size = s;
                bc.isTrigger = isTrigger;
            }
            // Left, Right, Back, Top shell walls
            AddWallCol("Col_Left",  new Vector3(b.min.x + t * 0.5f, b.center.y, b.center.z), new Vector3(t, b.size.y, b.size.z));
            AddWallCol("Col_Right", new Vector3(b.max.x - t * 0.5f, b.center.y, b.center.z), new Vector3(t, b.size.y, b.size.z));
            AddWallCol("Col_Back",  new Vector3(b.center.x, b.center.y, b.min.z + t * 0.5f), new Vector3(b.size.x, b.size.y, t));
            AddWallCol("Col_Top",   new Vector3(b.center.x, b.max.y - t * 0.5f, b.center.z), new Vector3(b.size.x, t, b.size.z));
            // Front door interactable hitbox (solid thin plane for raycast targeting)
            AddWallCol("Col_DoorInteract", new Vector3(b.center.x, b.center.y, b.max.z - 0.02f), new Vector3(b.size.x, b.size.y, 0.04f));
        }
        else if (!skipCollider)
        {
            var b = ComputeLocalBounds(temp);
            var col = temp.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = b.size;
        }

        var prefab = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
        UnityEngine.Object.DestroyImmediate(temp);
        cache[cacheKey] = prefab;
        return prefab;
    }

    static void ConfigureHidingClosetInScene(GameObject closet)
    {
        if (closet == null) return;
        var uid = closet.GetComponent<UniqueId>() ?? closet.AddComponent<UniqueId>();
        var spot = closet.GetComponent<HidingSpot>() ?? closet.AddComponent<HidingSpot>();

        var hidePt = new GameObject("HidePoint");
        hidePt.transform.SetParent(closet.transform, false);
        hidePt.transform.localPosition = new Vector3(0f, 0.05f, 0.0f);
        hidePt.transform.localRotation = Quaternion.identity;

        var camPt = new GameObject("CameraAnchor");
        camPt.transform.SetParent(closet.transform, false);
        camPt.transform.localPosition = new Vector3(0f, 1.56f, 0.08f);
        camPt.transform.localRotation = Quaternion.identity;

        var exitPt = new GameObject("ExitPoint");
        exitPt.transform.SetParent(closet.transform, false);
        exitPt.transform.localPosition = new Vector3(0f, 0.05f, 0.95f);
        exitPt.transform.localRotation = Quaternion.identity;

        spot.Configure("hiding_closet_cap2", "Armario de seguridad", hidePt.transform, camPt.transform, exitPt.transform, 0f, true);
    }

    static Dictionary<string, Material> BuildArchitectureMaterials()
    {
        string matTex = Assets3DRoot + "/Texturas/Materiales";
        string propTex = Assets3DRoot + "/Texturas/Props";
        string mapTex = MapRoot + "/Texturas";

        var specs = new (string name, string alb, string nrm, float met, float smooth, float alpha, Color tint, Color emit, bool isDecal)[]
        {
            ("Mat_L1_HormigonLiso",      $"{matTex}/T_1HormigonLiso_Albedo.png",      $"{matTex}/T_1HormigonLiso_Normal.png",      0.00f, 0.26f, 1.0f, Color.white, Color.black, false),
            ("Mat_L1_HormigonAgrietado", $"{matTex}/T_1HormigonAgrietado_Albedo.png", $"{matTex}/T_1HormigonAgrietado_Normal.png", 0.00f, 0.16f, 1.0f, Color.white, Color.black, false),
            ("Mat_L1_PanelLabBlanco",    $"{matTex}/T_1PanelLabBlanco_Albedo.png",    $"{matTex}/T_1PanelLabBlanco_Normal.png",    0.00f, 0.44f, 1.0f, Color.white, Color.black, false),
            ("Mat_L1_AzulejoBano",       $"{matTex}/T_0AzulejoBano_Albedo.png",       $"{matTex}/T_0AzulejoBano_Normal.png",       0.00f, 0.55f, 1.0f, Color.white, Color.black, false),
            ("Mat_L1_BioVerde",          $"{matTex}/T_1HormigonLiso_Albedo.png",      $"{matTex}/T_1HormigonLiso_Normal.png",      0.00f, 0.28f, 1.0f, Hex("#53665C"), Color.black, false),
            ("Mat_L1_SeguridadOscura",   $"{propTex}/T_PAceroPintado_Albedo.png",     $"{propTex}/T_PAceroPintado_Normal.png",     0.16f, 0.42f, 1.0f, Hex("#252D31"), Color.black, false),
            ("Mat_L1_MetalMarco",        $"{Level0TexRoot}/T_DuctoGalv_Albedo.png",   $"{Level0TexRoot}/T_DuctoGalv_Normal.png",   0.74f, 0.56f, 1.0f, Hex("#444B4E"), Color.black, false),
            ("Mat_L1_TuberiaGalv",       $"{Level0TexRoot}/T_DuctoGalv_Albedo.png",   $"{Level0TexRoot}/T_DuctoGalv_Normal.png",   0.80f, 0.54f, 1.0f, Color.white, Color.black, false),
            ("Mat_L1_MetalOscuro",       $"{matTex}/T_2MuroMetal_Albedo.png",         $"{matTex}/T_2MuroMetal_Normal.png",         0.80f, 0.56f, 1.0f, Color.white, Color.black, false),
            ("Mat_L1_SueloHormigon",     $"{matTex}/T_1SueloHormigon_Albedo.png",     $"{matTex}/T_1SueloHormigon_Normal.png",     0.00f, 0.32f, 1.0f, Color.white, Color.black, false),
            ("Mat_L1_SueloEpoxiFrio",    $"{matTex}/T_0ViniloClaro_Albedo.png",       $"{matTex}/T_0ViniloClaro_Normal.png",       0.02f, 0.48f, 1.0f, Hex("#788082"), Color.black, false),
            ("Mat_L1_SueloSeguridad",    $"{matTex}/T_0ViniloOscuro_Albedo.png",      $"{matTex}/T_0ViniloOscuro_Normal.png",      0.00f, 0.38f, 1.0f, Hex("#343B3D"), Color.black, false),
            ("Mat_L1_TechoLab",          $"{Level0TexRoot}/T_TechoManchado.png",      $"{Level0TexRoot}/T_TechoManchado_Normal.png", 0.00f, 0.16f, 1.0f, new Color(0.86f, 0.89f, 0.88f), Color.black, false),
            ("Mat_L1_LuzFluorescente",   null,                                        null,                                        0.00f, 0.80f, 1.0f, Hex("#DCE5E3"), Hex("#DCE5E3") * 2.6f, false),
            ("Mat_L1_VidrioLab",         null,                                        null,                                        0.08f, 0.90f, 0.24f, new Color(0.18f, 0.28f, 0.31f, 0.24f), Color.black, false),
            ("Mat_L1_EncimeraLab",       $"{matTex}/T_1HormigonLiso_Albedo.png",      $"{matTex}/T_1HormigonLiso_Normal.png",      0.05f, 0.56f, 1.0f, Hex("#1F2426"), Color.black, false),
            ("Mat_L1_GabineteLab",       $"{matTex}/T_1GabineteLab_Albedo.png",       $"{matTex}/T_1GabineteLab_Normal.png",       0.12f, 0.52f, 1.0f, Color.white, Color.black, false),
            ("Mat_L1_SignHazard",        $"{mapTex}/T_B_Sign_Hazard.png",             $"{mapTex}/T_B_Sign_Hazard_Normal.png",      0.10f, 0.58f, 1.0f, Color.white, new Color(0.16f, 0.16f, 0.16f), false),
            ("Mat_L1_FranjaHazard",      $"{mapTex}/T_B_Hazard_Stripe.png",           $"{mapTex}/T_B_Hazard_Stripe_Normal.png",    0.00f, 0.38f, 1.0f, Color.white, Color.black, false),
            ("Mat_L1_SCADA",             $"{mapTex}/T_B_Monitor_SCADA.png",           null,                                        0.05f, 0.78f, 1.0f, Color.white, new Color(0.55f, 0.68f, 0.70f), false),
            ("Mat_L1_SCADA_B",           $"{mapTex}/T_B_Monitor_SCADA_B.png",         null,                                        0.05f, 0.78f, 1.0f, Color.white, new Color(0.65f, 0.78f, 0.80f), false),
            ("Mat_L1_WatcherWall",       $"{mapTex}/T_B_Watcher_Wall.png",            $"{mapTex}/T_B_Watcher_Wall_Normal.png",     0.00f, 0.08f, 1.0f, Color.white, Color.black, true),
            ("Mat_L1_SangreSeca",        $"{mapTex}/T_B_BloodDry.png",                $"{mapTex}/T_B_BloodDry_Normal.png",         0.00f, 0.08f, 1.0f, Color.white, Color.black, true),
            ("Mat_L1_ContamSlime",       $"{mapTex}/T_B_Contam_Slime.png",            $"{mapTex}/T_B_Contam_Slime_Normal.png",     0.00f, 0.88f, 1.0f, Color.white, Color.black, true),
            ("Mat_L1_LedVerde",          null,                                        null,                                        0.00f, 0.80f, 1.0f, Hex("#77A58B"), Hex("#77A58B") * 2.5f, false),
            ("Mat_L1_LedRojo",           null,                                        null,                                        0.00f, 0.80f, 1.0f, Hex("#B43D32"), Hex("#B43D32") * 2.8f, false),
            ("Mat_L1_Papel",             $"{Level0TexRoot}/T_Documento_ARCH.png",     null,                                        0.00f, 0.14f, 1.0f, Color.white, Color.black, false),
        };

        var dict = new Dictionary<string, Material>();
        foreach (var s in specs)
        {
            string matPath = $"{MatFolder}/{s.name}.mat";
            dict[s.name] = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                matPath, s.name, s.tint, s.met, s.smooth, s.alpha, s.emit, s.alb, s.nrm, MaskFolder,
                isTransparentDecal: s.isDecal);
        }
        return dict;
    }

    // ------------------------- LIGHTING, POST-PROCESSING & REFLECTION PROBES -------------------------
    static Transform BuildLightingAndPostProcessing(Transform root, LayoutData layout)
    {
        var lightsParent = CreateGroup(root, "Lighting");

        foreach (var l in layout.lights)
        {
            var go = new GameObject(l.name);
            go.transform.SetParent(lightsParent, false);
            go.transform.position = ToVec3(l.pos);

            var light = go.AddComponent<Light>();
            bool isAccent = l.name.StartsWith("L_Accent_", StringComparison.OrdinalIgnoreCase);

            if (isAccent)
            {
                light.type = LightType.Point;
                light.intensity = l.intensity * 1.8f;
                light.range = l.range;
            }
            else
            {
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                light.type = LightType.Spot;
                light.spotAngle = 152f;
                light.innerSpotAngle = 86f;
                light.intensity = l.intensity * 3.8f;
                light.range = Mathf.Min(l.range * 1.15f, 12.0f);
            }

            light.color = Hex(l.hex);
            light.shadows = l.shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = 0.80f;
            light.shadowBias = 0.04f;
            light.shadowNormalBias = 0.25f;
        }

        // Art Direction §3.2: Subtle cold underground haze in Level -1 + indirect ambient bounce (no crushed blacks)
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#303D43");
        RenderSettings.ambientEquatorColor = Hex("#253035");
        RenderSettings.ambientGroundColor = Hex("#182024");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Hex("#101416");
        RenderSettings.fogDensity = 0.015f;

        // Global URP VolumeProfile with properly serialized sub-assets (ACES + Bloom + FilmGrain + Vignette)
        var volGo = new GameObject("GlobalVolume_LevelMinus1_ArtDirection");
        volGo.transform.SetParent(lightsParent, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1f;

        string profilePath = $"{GeneratedRoot}/LevelMinus1_PostProcessProfile.asset";
        vol.sharedProfile = OriginalEntityGfxPipeline.CreateOrUpdateVolumeProfile(
            profilePath,
            saturation: -18f,
            contrast: 10f,
            bloomThreshold: 1.1f,
            bloomIntensity: 0.26f,
            filmGrainIntensity: 0.16f,
            vignetteIntensity: 0.20f,
            postExposure: 1.10f);

        // 11 ReflectionProbes (Box Projection ON) covering all of Level -1 (Section C.1 #3)
        var probesParent = CreateGroup(lightsParent, "ReflectionProbes");
        var probeSpecs = new (string name, Vector3 pos, Vector3 size)[]
        {
            ("RP_L1_Core",         new Vector3(20.5f, 1.65f, 19.5f), new Vector3(7.0f,  4.0f, 8.0f)),
            ("RP_L1_DeconUtil",    new Vector3(12.0f, 1.65f, 20.4f), new Vector3(11.5f, 3.8f, 4.4f)),
            ("RP_L1_BSL3",         new Vector3(3.4f,  1.65f, 14.5f), new Vector3(7.4f,  3.8f, 9.0f)),
            ("RP_L1_ColdRoom",     new Vector3(3.4f,  1.65f, 6.2f),  new Vector3(7.4f,  3.8f, 9.0f)),
            ("RP_L1_Synthesis",    new Vector3(13.2f, 1.65f, 12.0f), new Vector3(9.6f,  3.8f, 10.2f)),
            ("RP_L1_CentralLab",   new Vector3(20.6f, 1.65f, 12.2f), new Vector3(6.8f,  3.8f, 10.2f)),
            ("RP_L1_ChemAnalysis", new Vector3(28.5f, 1.65f, 20.5f), new Vector3(11.5f, 3.8f, 4.4f)),
            ("RP_L1_Centrifuge",   new Vector3(28.0f, 1.65f, 11.5f), new Vector3(9.6f,  3.8f, 10.2f)),
            ("RP_L1_SecurityCmd",  new Vector3(38.2f, 1.65f, 18.0f), new Vector3(8.2f,  3.8f, 9.0f)),
            ("RP_L1_LockerAirlock",new Vector3(38.2f, 1.65f, 7.0f),  new Vector3(8.2f,  3.8f, 10.5f)),
            ("RP_L1_WashCorridor", new Vector3(26.5f, 1.65f, 3.7f),  new Vector3(16.0f, 3.8f, 4.4f)),
        };
        foreach (var rp in probeSpecs)
            OriginalEntityGfxPipeline.CreateReflectionProbe(probesParent, rp.name, rp.pos, rp.size, 128);

        return probesParent;
    }

    // ------------------------- GAMEPLAY & PLAYER -------------------------
    static void BuildGameplayMarkers(Transform root, LayoutData layout)
    {
        var gp = CreateGroup(root, "GameplayMarkers");
        var trigGroup = CreateGroup(gp, "Triggers");
        foreach (var t in layout.triggers)
        {
            var go = new GameObject(t.name);
            go.transform.SetParent(trigGroup, false);
            go.transform.position = ToVec3(t.pos);
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = ToVec3(t.size);
        }

        // Single Central Staircase Top -> Return to Level 0 (centered on upper landing!)
        var toLvl0 = new GameObject("Trigger_Stairs_To_Level0");
        toLvl0.transform.SetParent(trigGroup, false);
        toLvl0.transform.position = new Vector3(22.1f, 3.90f, 23.65f);
        var toCol = toLvl0.AddComponent<BoxCollider>();
        toCol.isTrigger = true;
        toCol.size = new Vector3(2.4f, 2.2f, 1.2f);
        toLvl0.AddComponent<FloorTransitionTrigger>().Configure("Nivel0_Administracion", "FromLevelMinus1_Stairs");

        var spawnGroup = CreateGroup(gp, "SpawnPoints");
        var fromLvl0 = new GameObject("Spawn_FromLevel0_Stairs");
        fromLvl0.transform.SetParent(spawnGroup, false);
        fromLvl0.transform.SetPositionAndRotation(new Vector3(22.1f, 0.05f, 18.60f), Quaternion.Euler(0f, 180f, 0f));
        fromLvl0.AddComponent<FloorSpawnPoint>().Configure("FromLevel0_Stairs");
    }

    static void PlacePlayer(LayoutData layout)
    {
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab == null)
        {
            Debug.LogWarning("[LEVEL -1] Player.prefab not found at " + PlayerPrefabPath);
            return;
        }
        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        player.name = "Player";
        player.transform.position = ToVec3(layout.meta.player_spawn.pos);
        player.transform.rotation = Quaternion.Euler(0f, layout.meta.player_spawn.rotY, 0f);

        // Unified 'E' interaction via InteractionScanner + LevelMinus1GameplayBootstrap
        var legacy = player.GetComponent<PlayerInteractor>();
        if (legacy != null) legacy.enabled = false;
        if (player.GetComponent<InteractionScanner>() == null)
            player.AddComponent<InteractionScanner>();

        var bootstrap = player.GetComponent<LevelMinus1GameplayBootstrap>();
        if (bootstrap == null)
            bootstrap = player.AddComponent<LevelMinus1GameplayBootstrap>();
        ConfigureLevelMinus1Bootstrap(bootstrap);
    }

    static void ConfigureLevelMinus1Bootstrap(LevelMinus1GameplayBootstrap bootstrap)
    {
        if (bootstrap == null) return;
        var serialized = new SerializedObject(bootstrap);
        SetObjectReference(serialized, "flashlightItem",
            AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Gameplay/Items/flashlight.asset"));
        SetObjectReference(serialized, "securityCardFace",
            AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/RESOURCES/3D models/Assets/Texturas/Props/T_PTarjetaAcceso_Face.png"));
        SetObjectReference(serialized, "cardPickupPrefab",
            AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/PF_PTarjetaAcceso.prefab"));
        SetObjectReference(serialized, "accessBeep",
            AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/RESOURCES/Audios/sonidos de ambiente/Tarjeta aceptada.mp3"));
        SetObjectReference(serialized, "accessDeniedClip",
            AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/RESOURCES/Audios/sonidos de ambiente/Golpear puerta.mp3"));
        SetObjectReference(serialized, "doorOpenClip",
            AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/RESOURCES/Audios/sonidos de ambiente/Puerta abriendose.mp3"));
        SetObjectReference(serialized, "doorCloseClip",
            AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/RESOURCES/Audios/sonidos de ambiente/Cerrar puerta.mp3"));
        SetObjectReference(serialized, "doorLockedClip",
            AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/RESOURCES/Audios/sonidos de ambiente/Golpear puerta.mp3"));
        SetObjectReference(serialized, "doorUnlockClip",
            AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/RESOURCES/Audios/sonidos de ambiente/Llave abrir.mp3"));
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetObjectReference(SerializedObject serialized, string propertyName, UnityEngine.Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }

    static void EnsureSceneInBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(scene => scene.path == ScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }

    // ------------------------- HELPERS -------------------------
    static void EnsureFolders()
    {
        OriginalEntityGfxPipeline.EnsureDir("Assets/Generated");
        OriginalEntityGfxPipeline.EnsureDir(GeneratedRoot);
        OriginalEntityGfxPipeline.EnsureDir(MatFolder);
        OriginalEntityGfxPipeline.EnsureDir(MaskFolder);
        OriginalEntityGfxPipeline.EnsureDir(MeshFolder);
        OriginalEntityGfxPipeline.EnsureDir(ProbeFolder);
        OriginalEntityGfxPipeline.EnsureDir(PrefabFolder);
    }

    static Transform CreateGroup(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static void SetStaticRecursive(GameObject go, StaticEditorFlags flags)
    {
        GameObjectUtility.SetStaticEditorFlags(go, flags);
        foreach (Transform c in go.transform)
            SetStaticRecursive(c.gameObject, flags);
    }

    static Bounds ComputeLocalBounds(GameObject go)
    {
        var mfs = go.GetComponentsInChildren<MeshFilter>(true);
        Bounds b = new Bounds(Vector3.zero, Vector3.one * 0.2f);
        bool init = false;
        foreach (var mf in mfs)
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            if (!init) { b = mb; init = true; }
            else b.Encapsulate(mb);
        }
        return b;
    }

    static Vector3 ToVec3(float[] a) => (a != null && a.Length >= 3) ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
    static Color Hex(string h) => OriginalEntityGfxPipeline.Hex(h);
}
