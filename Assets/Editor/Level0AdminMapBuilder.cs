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
/// Builds the playable Level 0 — Sector A: Administration scene for Original Entity (Unity 6 URP 17.7.0).
/// Integrates full PBR Roughness->MetallicGlossMap packing, valid ACES/Bloom/Vignette/FilmGrain VolumeProfile,
/// 10 Box-Projected ReflectionProbes, downward SpotLights, exterior rainy forest dioramas + RainWindowEffects,
/// non-destructive FBX surgical patches, Wayfinding atlas cells, PC screen variants, and unified 'E' interaction.
/// </summary>
public static class Level0AdminMapBuilder
{
    const string MapRoot = "Assets/RESOURCES/3D models/Maps/Nivel0";
    const string Assets3DRoot = "Assets/RESOURCES/3D models/Assets";
    const string ArchFbxPath = MapRoot + "/Level0_Architecture.fbx";
    const string LayoutJsonPath = MapRoot + "/level0_layout.json";
    const string GeneratedRoot = "Assets/Generated/Level0_Admin";
    const string MatFolder = GeneratedRoot + "/Materials";
    const string MaskFolder = GeneratedRoot + "/Textures";
    const string MeshFolder = GeneratedRoot + "/Meshes";
    const string ProbeFolder = GeneratedRoot + "/Probes";
    const string PrefabFolder = GeneratedRoot + "/Prefabs";
    const string ScenePath = "Assets/Scenes/Nivel0_Administracion.unity";
    const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";

    [Serializable] class LayoutData { public MetaData meta; public ZoneEntry[] zones; public PropEntry[] props; public DoorEntry[] doors; public LightEntry[] lights; public TriggerEntry[] triggers; }
    [Serializable] class MetaData { public string level; public float[] dimensions_m; public float ceiling_height_m; public SpawnData player_spawn; }
    [Serializable] class SpawnData { public float[] pos; public float rotY; }
    [Serializable] class ZoneEntry { public string mesh; public string surface; }
    [Serializable] class PropEntry { public string id; public string asset; public float[] pos; public float rotY; public float rotX; public float[] scale; public string tag; public string wayfindingCell; public string screenVariant; }
    [Serializable] class DoorEntry { public string id; public string asset; public float[] pos; public float rotY; public float[] scale; public bool locked; public float openAngle; public float swingDir; public float maxOpenAngle; }
    [Serializable] class LightEntry { public string name; public float[] pos; public string hex; public float intensity; public float range; public bool shadows; }
    [Serializable] class TriggerEntry { public string name; public float[] pos; public float[] size; public string note; }

    [MenuItem("Tools/Original Entity/Build Level 0 (Administration)")]
    public static void BuildLevel0()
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
            var root = new GameObject("Level0_SectorA_Administration").transform;

            // 1. Architecture (9 watertight occlusion zones + surgical C# fixes + restroom/IT material splits)
            var archBounds = BuildArchitecture(root, layout, archMaterials);

            // 2. Exterior Enclosed Forest Dioramas & Interior Dust (no visual/audio rain, no entry vestibule)
            BuildExteriorsAndAtmosphere(root, archMaterials);

            // 2b. Single-elevator lobby wall closure & waiting area props (replaces 2 removed elevators)
            BuildElevatorLobbyReplacement(root, archMaterials, propPrefabs);

            // 3. Props (GPU-instanced shared Prefabs + Wayfinding cells + PC screen variants)
            var propsParent = CreateGroup(root, "Props");
            Bounds propsBounds = new Bounds();
            bool hasPropBounds = false;
            foreach (var p in layout.props)
            {
                var prefab = GetOrCreatePropPrefab(p.asset, propPrefabs);
                if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, propsParent);
                inst.name = p.id;
                Vector3 pos = ToVec3(p.pos);
                if (Mathf.Abs(p.rotX) > 10f) pos.y += 0.25f; // tipped-over chair rests cleanly on floor
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(p.rotX, p.rotY, 0f);
                inst.transform.localScale = ToVec3(p.scale);

                if (!string.IsNullOrEmpty(p.wayfindingCell))
                    OriginalEntityGfxPipeline.ApplyWayfindingCell(inst, p.wayfindingCell, false, MatFolder, MaskFolder);
                if (!string.IsNullOrEmpty(p.screenVariant))
                    OriginalEntityGfxPipeline.ApplyScreenVariant(inst, p.screenVariant, MatFolder, MaskFolder);

                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (!hasPropBounds) { propsBounds = r.bounds; hasPropBounds = true; }
                    else propsBounds.Encapsulate(r.bounds);
                }

                bool isPickup = !string.IsNullOrEmpty(p.tag) && p.tag.StartsWith("Pickup_");
                if (!isPickup)
                    SetStaticRecursive(inst, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            }
            Debug.Log($"[LEVEL 0] Props world bounds: min={propsBounds.min}, max={propsBounds.max} (inside arch: {archBounds.Contains(propsBounds.center)})");

            // 4. 1:1 Hinged Interactive Doors (Unified 'E' interaction)
            var doorsParent = CreateGroup(root, "Doors");
            foreach (var d in layout.doors)
            {
                var prefab = GetOrCreatePropPrefab(d.asset, propPrefabs, isDoor: true);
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

            // 5. URP Lighting (downward SpotLights), Valid ACES VolumeProfile & 10 ReflectionProbes
            Transform probesRoot = BuildLightingAndPostProcessing(root, layout);

            // 6. Narrative Triggers (incl. Architect Light Guide flicker) & Player with Level0GameplayBootstrap
            BuildGameplayMarkers(root, layout);
            PlacePlayer(layout);

            // 7. Bake ReflectionProbes cubemaps now that all geometry & lighting are placed
            OriginalEntityGfxPipeline.BakeProbesIfPossible(probesRoot, ProbeFolder);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureSceneInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[LEVEL 0] Built successfully: {ScenePath} | Props={layout.props.Length}, InteractiveDoors={layout.doors.Length}, Lights={layout.lights.Length}");
        }
        catch (Exception ex)
        {
            Debug.LogError("[LEVEL 0] Build failed: " + ex);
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
        // Compensate Unity's +Z FBX forward import (180 deg Y) so Architecture aligns 1:1 with (0..39.2, 0..3.2, 1.4..23.6)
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

            // Surgical non-destructive FBX patches & room-specific material remapping
            if (go.name == "Zone_03_ReceptionLobby")
            {
                // Remove embedded FBX block sofas, cactus prism & floating coffee-table papers in Waiting Lounge
                var carves = new List<OriginalEntityGfxPipeline.MeshCarveBox>
                {
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(10.05f, 0.02f, 2.65f),
                        new Vector3(15.95f, 2.20f, 7.55f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Tapiz", "Planta" }),
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(14.50f, 0.02f, 2.65f),
                        new Vector3(15.95f, 0.85f, 4.20f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Hormigon", "MetalOscuro", "Ceramica", "Madera" }),
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(10.05f, 0.25f, 2.65f),
                        new Vector3(15.95f, 1.50f, 7.55f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Papel", "Carpeta" })
                };
                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, carves, null);
            }
            else if (go.name == "Zone_04_CoreRestroomsStorage")
            {
                var carves = new List<OriginalEntityGfxPipeline.MeshCarveBox>
                {
                    // Carve stairwell divider parapet + doorway tunnel behind Door_CentralStair (stops inside jambs 19.86..20.86, above floor Y=0.008)
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(19.80f, 0.008f, 15.80f),
                        new Vector3(20.92f, 2.38f, 17.28f),
                        OriginalEntityGfxPipeline.NormalFilter.Any),
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(19.90f, 0.008f, 17.25f),
                        new Vector3(20.82f, 2.20f, 17.55f),
                        OriginalEntityGfxPipeline.NormalFilter.Any),
                    // Remove South & Center elevator doors, frames, call buttons & red LEDs (keep only North elevator Z=15.38..17.02)
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(15.78f, 0.02f, 10.50f),
                        new Vector3(15.99f, 2.50f, 14.70f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "LedRojo", "MetalMarco", "MetalOscuro" })
                };

                var splits = new List<OriginalEntityGfxPipeline.MeshMaterialSplitRule>();
                if (archMats.TryGetValue("Mat_L0_AzulejoBano", out var tileMat))
                {
                    splits.Add(new OriginalEntityGfxPipeline.MeshMaterialSplitRule
                    {
                        WorldBounds = new Bounds(new Vector3(19.0f, 1.55f, 21.55f), new Vector3(5.9f, 3.0f, 4.15f)),
                        Filter = OriginalEntityGfxPipeline.NormalFilter.NonFloor,
                        SourceMaterialContains = new[] { "Yeso" },
                        TargetMaterial = tileMat
                    });
                }

                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, carves, splits);
            }
            else if (go.name == "Zone_05_Workstations")
            {
                // Carve floating FBX desk papers/folders above floor level (Y > 0.25) so only grounded floor papers & PClutterEscritorio remain
                var carves = new List<OriginalEntityGfxPipeline.MeshCarveBox>
                {
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(22.0f, 0.25f, 9.5f),
                        new Vector3(33.8f, 1.50f, 19.0f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Papel", "Carpeta" })
                };
                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, carves, null);

                // Fix BreakRoom floor z-fighting: Zone_05 dark vinyl floor overlapped into BreakRoom (X=33.6..34.0, Z=7.6..9.8) at Y=0.0
                ClampZone05BreakRoomFloorOverlap(go);
            }
            else if (go.name == "Zone_06_ExecutiveAndIT")
            {
                var carves = new List<OriginalEntityGfxPipeline.MeshCarveBox>
                {
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(22.0f, 0.02f, 19.45f),
                        new Vector3(32.0f, 2.20f, 23.60f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Planta" }),
                    // Remove floating FBX desk papers in Exec1 & Exec2_Mercer (Y > 0.25)
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(22.0f, 0.25f, 19.45f),
                        new Vector3(32.0f, 1.50f, 23.60f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Papel", "Carpeta" })
                };
                var splits = new List<OriginalEntityGfxPipeline.MeshMaterialSplitRule>();
                if (archMats.TryGetValue("Mat_L0_SeguridadOscura", out var secMat))
                {
                    splits.Add(new OriginalEntityGfxPipeline.MeshMaterialSplitRule
                    {
                        WorldBounds = new Bounds(new Vector3(35.65f, 1.55f, 21.55f), new Vector3(7.25f, 3.0f, 4.2f)),
                        Filter = OriginalEntityGfxPipeline.NormalFilter.NonFloor,
                        SourceMaterialContains = new[] { "Yeso" },
                        TargetMaterial = secMat
                    });
                }
                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, carves, splits);
            }
            else if (go.name == "Zone_07_ConferenceRoom")
            {
                var carves = new List<OriginalEntityGfxPipeline.MeshCarveBox>
                {
                    new OriginalEntityGfxPipeline.MeshCarveBox(
                        new Vector3(34.0f, 0.02f, 10.0f),
                        new Vector3(39.2f, 2.20f, 17.4f),
                        OriginalEntityGfxPipeline.NormalFilter.Any,
                        new[] { "Planta" })
                };
                OriginalEntityGfxPipeline.ProcessZoneMesh(go, MeshFolder, carves, null);
            }

            var surf = go.GetComponent<FootstepSurface>() ?? go.AddComponent<FootstepSurface>();
            SurfaceType st = surfaceLookup.TryGetValue(go.name, out var mapped) ? mapped : SurfaceType.Tiles;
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

        Debug.Log($"[LEVEL 0] Architecture world bounds: min={totalBounds.min}, max={totalBounds.max}, size={totalBounds.size}");
        return totalBounds;
    }

    static void ClampZone05BreakRoomFloorOverlap(GameObject zoneGo)
    {
        var mf = zoneGo.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        var mesh = mf.sharedMesh;
        var verts = mesh.vertices;
        bool modified = false;
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 w = zoneGo.transform.TransformPoint(verts[i]);
            if (w.x > 33.58f && w.z < 9.95f && Mathf.Abs(w.y) < 0.05f)
            {
                w.x = 33.56f;
                verts[i] = zoneGo.transform.InverseTransformPoint(w);
                modified = true;
            }
        }
        if (!modified) return;

        mesh.vertices = verts;
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var mc = zoneGo.GetComponent<MeshCollider>();
        if (mc != null)
        {
            mc.sharedMesh = null;
            mc.sharedMesh = mesh;
        }
    }

    // ------------------------- EXTERIORS (ENCLOSED DIORAMAS, NO RAIN, NO VESTIBULE) -------------------------
    static void BuildExteriorsAndAtmosphere(Transform root, Dictionary<string, Material> archMats)
    {
        var extParent = CreateGroup(root, "Exteriors_And_Atmosphere");
        archMats.TryGetValue("Mat_L0_BosqueLluvia", out var forestMat);
        archMats.TryGetValue("Mat_L0_SueloExteriorMojado", out var wetFloorMat);
        archMats.TryGetValue("Mat_L0_MetalOscuro", out var darkMat);

        var skyMat = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
            $"{MatFolder}/Mat_L0_ExteriorNightSky.mat",
            "Mat_L0_ExteriorNightSky",
            Hex("#080D11"), 0f, 0.05f, 1f, Hex("#05090C"), null, null, MaskFolder);

        var staticFlags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                          StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;

        // Watertight 5-sided exterior diorama box outside each window so the void is never visible from any angle.
        // Local frame: +Z points outward away from the building window, width along local X, height along Y.
        void BuildWindowEnclosure(string name, Vector3 windowCenter, float outwardRotY, float totalWidth, float depth)
        {
            var boxRoot = new GameObject(name + "_Enclosure");
            boxRoot.transform.SetParent(extParent, false);
            boxRoot.transform.SetPositionAndRotation(windowCenter, Quaternion.Euler(0f, outwardRotY, 0f));

            float wallH = 7.6f; // spans Y = -1.8..+5.8 relative to floor Y=0
            float centerY = 2.0f - windowCenter.y;
            float thickness = 0.14f;
            float halfDepth = depth * 0.5f + 0.02f;

            void AddPanel(string panelName, Vector3 localPos, Vector3 localScale, Material mat)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.name = panelName;
                c.transform.SetParent(boxRoot.transform, false);
                c.transform.localPosition = localPos;
                c.transform.localScale = localScale;
                var mr = c.GetComponent<MeshRenderer>();
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                var col = c.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
                GameObjectUtility.SetStaticEditorFlags(c, staticFlags);
            }

            // Back forest wall
            AddPanel("BackForest",  new Vector3(0f, centerY, depth + 0.02f),              new Vector3(totalWidth, wallH, thickness), forestMat ?? skyMat);
            // Left & right wrap-around forest walls (strictly outside localZ >= 0.02 so they never enter interior rooms)
            AddPanel("SideLeft",    new Vector3(-totalWidth * 0.5f, centerY, halfDepth),  new Vector3(thickness, wallH, depth), forestMat ?? skyMat);
            AddPanel("SideRight",   new Vector3(totalWidth * 0.5f, centerY, halfDepth),   new Vector3(thickness, wallH, depth), forestMat ?? skyMat);
            // Dark overcast night ceiling & wet exterior ground
            AddPanel("SkyCeiling",  new Vector3(0f, centerY + wallH * 0.5f, halfDepth),   new Vector3(totalWidth + 0.2f, thickness, depth + 0.2f), skyMat);
            AddPanel("GroundPlane", new Vector3(0f, -0.20f - windowCenter.y, halfDepth),  new Vector3(totalWidth + 0.2f, thickness, depth + 0.2f), wetFloorMat ?? darkMat ?? skyMat);
        }

        // 8 Exterior Windows (outwardRotY: 0 = +Z North, 180 = -Z South, 90 = +X East)
        // Reception_N & Lounge_S fit cleanly between flanking Zone_02 (X<=10.14) and Zone_04 (X>=15.82)
        var windows = new (string name, Vector3 winPos, float outRotY, float totalWidth, float depth)[]
        {
            ("ExtWin_Reception_N",  new Vector3(13.0f, 1.6f, 21.60f), 0f,   5.60f, 3.2f),
            ("ExtWin_Lounge_S",     new Vector3(13.0f, 1.6f, 2.40f),  180f, 5.60f, 3.2f),
            ("ExtWin_Exec1_N",      new Vector3(24.5f, 1.6f, 23.80f), 0f,   6.20f, 3.2f),
            ("ExtWin_Exec2_Mercer", new Vector3(29.5f, 1.6f, 23.80f), 0f,   6.20f, 3.2f),
            ("ExtWin_IT_N",         new Vector3(35.6f, 1.6f, 23.80f), 0f,   7.40f, 3.2f),
            ("ExtWin_IT_E",         new Vector3(39.40f, 1.6f, 21.6f), 90f,  6.20f, 3.2f),
            ("ExtWin_Conference_E", new Vector3(39.40f, 1.6f, 13.7f), 90f,  8.20f, 3.2f),
            ("ExtWin_BreakRoom_E",  new Vector3(39.40f, 1.6f, 6.2f),  90f,  8.20f, 3.2f),
        };

        foreach (var w in windows)
            BuildWindowEnclosure(w.name, w.winPos, w.outRotY, w.totalWidth, w.depth);

        // Sealed exterior backing outside Door_Airlock_Entry (vestibule removed; prevents void through door glass slit)
        BuildWindowEnclosure("ExtBack_AirlockEntry_W", new Vector3(-0.20f, 1.6f, 12.8f), 270f, 3.60f, 1.6f);

        // 3 subtle interior dust motes emitters (Art Direction §3.2: no fog in Level 0, only fine dust)
        var dustSpecs = new (string name, Vector3 pos, Vector3 size)[]
        {
            ("Dust_Reception", new Vector3(13.0f, 1.6f, 14.0f), new Vector3(5.0f, 2.4f, 8.0f)),
            ("Dust_Bullpen",   new Vector3(28.0f, 1.6f, 13.5f), new Vector3(9.0f, 2.4f, 6.0f)),
            ("Dust_Mercer",    new Vector3(29.5f, 1.6f, 21.5f), new Vector3(4.0f, 2.2f, 3.4f)),
        };
        foreach (var d in dustSpecs)
        {
            var go = new GameObject(d.name);
            go.transform.SetParent(extParent, false);
            go.transform.position = d.pos;
            go.AddComponent<AmbientAtmosphericParticles>().Configure(AmbientAtmosphericParticles.EffectKind.Dust, d.size, 9f);
        }
    }

    static void BuildElevatorLobbyReplacement(Transform root, Dictionary<string, Material> archMats, Dictionary<string, GameObject> propPrefabs)
    {
        var group = CreateGroup(root, "ElevatorLobby_Replacement");
        archMats.TryGetValue("Mat_L0_MaderaCorp", out var woodMat);
        archMats.TryGetValue("Mat_L0_MetalOscuro", out var darkMetalMat);

        var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                    StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI |
                    StaticEditorFlags.ReflectionProbeStatic;

        // Solid corporate wood-slat wall covering the 2 removed elevator bays (Z=10.05..15.25, keeping only North elevator Z=15.38..17.02)
        var wallPanel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wallPanel.name = "ElevatorWall_WoodClosure";
        wallPanel.transform.SetParent(group, false);
        wallPanel.transform.position = new Vector3(15.89f, 1.60f, 12.65f);
        wallPanel.transform.localScale = new Vector3(0.14f, 3.20f, 5.20f);
        if (woodMat != null) wallPanel.GetComponent<MeshRenderer>().sharedMaterial = woodMat;
        GameObjectUtility.SetStaticEditorFlags(wallPanel, flags);

        // Matching dark baseboard trim along the closed wall
        var baseboard = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseboard.name = "ElevatorWall_Baseboard";
        baseboard.transform.SetParent(group, false);
        baseboard.transform.position = new Vector3(15.81f, 0.06f, 12.65f);
        baseboard.transform.localScale = new Vector3(0.03f, 0.12f, 5.20f);
        if (darkMetalMat != null) baseboard.GetComponent<MeshRenderer>().sharedMaterial = darkMetalMat;
        GameObjectUtility.SetStaticEditorFlags(baseboard, flags);

        void PlaceProp(string id, string relAsset, Vector3 pos, float rotY, string wayfindingCell = null)
        {
            var prefab = GetOrCreatePropPrefab(relAsset, propPrefabs);
            if (prefab == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            inst.name = id;
            inst.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));
            if (!string.IsNullOrEmpty(wayfindingCell))
                OriginalEntityGfxPipeline.ApplyWayfindingCell(inst, wayfindingCell, false, MatFolder, MaskFolder);
            SetStaticRecursive(inst, flags);
        }

        // Waiting area & directory signage filling the freed lobby wall space
        PlaceProp("Sofa_ElevatorLobby",      "Muebles/PSofaCorporativo.obj",   new Vector3(15.30f, 0.0f,  12.60f), 270f);
        PlaceProp("Plant_ElevatorLobby",     "Elementos/PPlantaMacetaReal.obj", new Vector3(15.35f, 0.0f,  10.65f), 30f);
        PlaceProp("TrashBin_ElevatorLobby",  "Elementos/PPapeleraOficina.obj",  new Vector3(15.42f, 0.0f,  14.45f), 270f);
        PlaceProp("Sign_ElevatorDirectory",  "Elementos/PSenalWayfinding.obj",  new Vector3(15.79f, 1.85f, 12.60f), 270f, "A-03");
    }

    // ------------------------- PROP PREFABS & MATERIALS -------------------------
    static GameObject GetOrCreatePropPrefab(string relAsset, Dictionary<string, GameObject> cache, bool isDoor = false)
    {
        if (cache.TryGetValue(relAsset, out var existing))
            return existing;

        string objPath = $"{Assets3DRoot}/{relAsset}";
        var srcObj = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
        if (srcObj == null)
        {
            Debug.LogWarning("[LEVEL 0] Missing prop asset: " + objPath);
            return null;
        }

        string baseName = Path.GetFileNameWithoutExtension(relAsset);
        string prefabPath = $"{PrefabFolder}/PF_{baseName}.prefab";
        var mtlMats = OriginalEntityGfxPipeline.BuildMaterialsFromMtl(Path.ChangeExtension(objPath, ".mtl"), MatFolder, MaskFolder);

        var temp = (GameObject)PrefabUtility.InstantiatePrefab(srcObj);
        temp.name = "PF_" + baseName;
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
                            baseName.Contains("ClutterEscritorio") || baseName.Contains("MarcoFoto") ||
                            baseName.Contains("Expediente") || baseName.Contains("PlanoVentana") ||
                            baseName.Contains("PizarraBlanca");
        if (!skipCollider)
        {
            var b = ComputeLocalBounds(temp);
            var col = temp.AddComponent<BoxCollider>();
            if (baseName == "PInodoro")
            {
                // Keep collider on tank/rear half of toilet so player enters compact stalls cleanly
                col.center = new Vector3(b.center.x, b.center.y, -0.18f);
                col.size = new Vector3(b.size.x * 0.85f, b.size.y, 0.28f);
            }
            else if (baseName == "PPlantaMacetaReal")
            {
                // Collide on pot footprint, not foliage leaves
                col.center = new Vector3(b.center.x, 0.25f, b.center.z);
                col.size = new Vector3(0.42f, 0.50f, 0.42f);
            }
            else
            {
                col.center = b.center;
                col.size = b.size;
            }
        }

        var prefab = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
        UnityEngine.Object.DestroyImmediate(temp);
        cache[relAsset] = prefab;
        return prefab;
    }

    static Dictionary<string, Material> BuildArchitectureMaterials()
    {
        string matTex = Assets3DRoot + "/Texturas/Materiales";
        string propTex = Assets3DRoot + "/Texturas/Props";
        string mapTex = MapRoot + "/Texturas";

        var specs = new (string name, string alb, string nrm, float met, float smooth, float alpha, Color tint, Color emit)[]
        {
            ("Mat_L0_YesoGris",           $"{matTex}/T_0YesoGris_Albedo.png",         $"{matTex}/T_0YesoGris_Normal.png",         0.00f, 0.22f, 1.0f, Color.white, Color.black),
            ("Mat_L0_YesoDeteriorado",    $"{matTex}/T_0YesoDeteriorado_Albedo.png",  $"{matTex}/T_0YesoDeteriorado_Normal.png",  0.00f, 0.18f, 1.0f, Color.white, Color.black),
            ("Mat_L0_AzulejoBano",        $"{matTex}/T_0AzulejoBano_Albedo.png",      $"{matTex}/T_0AzulejoBano_Normal.png",      0.00f, 0.55f, 1.0f, Color.white, Color.black),
            ("Mat_L0_SeguridadOscura",    $"{propTex}/T_PAceroPintado_Albedo.png",    $"{propTex}/T_PAceroPintado_Normal.png",    0.16f, 0.42f, 1.0f, Hex("#252D31"), Color.black),
            ("Mat_L0_MaderaCorp",         $"{matTex}/T_0MaderaListones_Albedo.png",   $"{matTex}/T_0MaderaListones_Normal.png",   0.00f, 0.36f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Acustico",           $"{matTex}/T_0PanelAcustico_Albedo.png",    $"{matTex}/T_0PanelAcustico_Normal.png",    0.00f, 0.14f, 1.0f, Color.white, Color.black),
            ("Mat_L0_MetalMarco",         $"{mapTex}/T_DuctoGalv_Albedo.png",         $"{mapTex}/T_DuctoGalv_Normal.png",         0.72f, 0.55f, 1.0f, Hex("#485054"), Color.black),
            ("Mat_L0_MetalOscuro",        $"{matTex}/T_2MuroMetal_Albedo.png",        $"{matTex}/T_2MuroMetal_Normal.png",        0.80f, 0.54f, 1.0f, Color.white, Color.black),
            ("Mat_L0_SueloViniloClaro",   $"{matTex}/T_0ViniloClaro_Albedo.png",      $"{matTex}/T_0ViniloClaro_Normal.png",      0.00f, 0.40f, 1.0f, Color.white, Color.black),
            ("Mat_L0_SueloViniloOsc",     $"{matTex}/T_0ViniloOscuro_Albedo.png",     $"{matTex}/T_0ViniloOscuro_Normal.png",     0.00f, 0.38f, 1.0f, Color.white, Color.black),
            ("Mat_L0_SueloAlfombra",      $"{matTex}/T_0AlfombraGris_Albedo.png",     $"{matTex}/T_0AlfombraGris_Normal.png",     0.00f, 0.08f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Hormigon",           $"{matTex}/T_1HormigonLiso_Albedo.png",     $"{matTex}/T_1HormigonLiso_Normal.png",     0.00f, 0.24f, 1.0f, Color.white, Color.black),
            ("Mat_L0_SueloExteriorMojado",$"{matTex}/T_ESueloMojado_Albedo.png",      $"{matTex}/T_ESueloMojado_Normal.png",      0.04f, 0.72f, 1.0f, Color.white, Color.black),
            ("Mat_L0_TechoModular",       $"{matTex}/T_0TechoAcustico_Albedo.png",    $"{matTex}/T_0TechoAcustico_Normal.png",    0.00f, 0.18f, 1.0f, Color.white, Color.black),
            ("Mat_L0_LuzFluorescente",    null,                                       null,                                       0.00f, 0.80f, 1.0f, Hex("#DCE5E3"), Hex("#DCE5E3") * 2.6f),
            ("Mat_L0_VidrioEsmerilado",   null,                                       null,                                       0.08f, 0.88f, 0.24f, new Color(0.18f, 0.25f, 0.29f, 0.24f), Color.black),
            ("Mat_L0_TapizOscuro",        $"{propTex}/T_PTelaSilla_Albedo.png",       $"{propTex}/T_PTelaSilla_Normal.png",       0.00f, 0.14f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Planta",             null,                                       null,                                       0.00f, 0.24f, 1.0f, Hex("#3A4D41"), Color.black),
            ("Mat_L0_SignARCH",           $"{mapTex}/T_Sign_ARCH_Lobby.png",          null,                                       0.10f, 0.65f, 1.0f, Color.white, new Color(0.26f, 0.29f, 0.29f)),
            ("Mat_L0_DuctoGalv",          $"{mapTex}/T_DuctoGalv_Albedo.png",         $"{mapTex}/T_DuctoGalv_Normal.png",         0.78f, 0.52f, 1.0f, Color.white, Color.black),
            ("Mat_L0_LedVerde",           null,                                       null,                                       0.00f, 0.80f, 1.0f, Hex("#77A58B"), Hex("#77A58B") * 2.5f),
            ("Mat_L0_LedRojo",            null,                                       null,                                       0.00f, 0.80f, 1.0f, Hex("#B43D32"), Hex("#B43D32") * 2.5f),
            ("Mat_L0_BosqueLluvia",       $"{mapTex}/T_Exterior_RainyForest.png",     null,                                       0.00f, 0.10f, 1.0f, Color.white, new Color(0.55f, 0.62f, 0.68f)),
            ("Mat_L0_CajaCarton",         $"{propTex}/T_PCajaCarton_Albedo.png",      $"{propTex}/T_PCajaCarton_Normal.png",      0.00f, 0.15f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Papel",              $"{mapTex}/T_Documento_ARCH.png",           null,                                       0.00f, 0.14f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Carpeta",            null,                                       null,                                       0.00f, 0.22f, 1.0f, Hex("#8E7D60"), Color.black),
            ("Mat_L0_Ceramica",           $"{propTex}/T_SanitariosCafeteria_PBR_Albedo.png", $"{propTex}/T_SanitariosCafeteria_PBR_Normal.png", 0.04f, 0.72f, 1.0f, Hex("#CDD1CF"), Color.black),
            ("Mat_L0_TVScreen",           $"{mapTex}/T_TV_Conference_ARCH.png",       null,                                       0.05f, 0.78f, 1.0f, Color.white, new Color(0.60f, 0.64f, 0.64f)),
            ("Mat_L0_SignRestrooms",      $"{mapTex}/T_Sign_Restrooms.png",           null,                                       0.10f, 0.65f, 1.0f, Color.white, new Color(0.16f, 0.18f, 0.18f)),
            ("Mat_L0_TechoManchado",      $"{mapTex}/T_TechoManchado.png",            $"{mapTex}/T_TechoManchado_Normal.png",     0.00f, 0.16f, 1.0f, new Color(0.90f, 0.90f, 0.88f), Color.black),
            ("Mat_L0_Mampara",            $"{propTex}/T_PAceroPintado_Albedo.png",    $"{propTex}/T_PAceroPintado_Normal.png",    0.12f, 0.42f, 1.0f, Hex("#4A545B"), Color.black),
            ("Mat_L0_Encimera",           $"{matTex}/T_1HormigonLiso_Albedo.png",     $"{matTex}/T_1HormigonLiso_Normal.png",     0.04f, 0.58f, 1.0f, Hex("#5A6064"), Color.black),
        };

        var dict = new Dictionary<string, Material>();
        foreach (var s in specs)
        {
            string matPath = $"{MatFolder}/{s.name}.mat";
            dict[s.name] = OriginalEntityGfxPipeline.CreateOrUpdateUrpMaterial(
                matPath, s.name, s.tint, s.met, s.smooth, s.alpha, s.emit, s.alb, s.nrm, MaskFolder);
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
                light.intensity = l.intensity * 1.6f;
                light.range = l.range;
            }
            else
            {
                // Wide-cone downward SpotLight eliminates ceiling hotspots while illuminating walls cleanly
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                light.type = LightType.Spot;
                light.spotAngle = 152f;
                light.innerSpotAngle = 86f;
                light.intensity = l.intensity * 3.8f;
                light.range = Mathf.Min(l.range * 1.15f, 12.0f);
            }

            light.color = Hex(l.hex);
            light.shadows = l.shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = 0.78f;
            light.shadowBias = 0.04f;
            light.shadowNormalBias = 0.25f;
        }

        // Art Direction §3.2: No fog in Level 0; soft indirect ambient bounce prevents crushed blacks
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#3A4850");
        RenderSettings.ambientEquatorColor = Hex("#2F3B41");
        RenderSettings.ambientGroundColor = Hex("#1F262A");
        RenderSettings.fog = false;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Hex("#12171A");
        RenderSettings.fogDensity = 0.0f;

        // Global URP VolumeProfile with properly serialized sub-assets (zero {fileID: 0})
        var volGo = new GameObject("GlobalVolume_Level0_ArtDirection");
        volGo.transform.SetParent(lightsParent, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1f;

        string profilePath = $"{GeneratedRoot}/Level0_PostProcessProfile.asset";
        vol.sharedProfile = OriginalEntityGfxPipeline.CreateOrUpdateVolumeProfile(
            profilePath,
            saturation: -14f,
            contrast: 8f,
            bloomThreshold: 1.1f,
            bloomIntensity: 0.26f,
            filmGrainIntensity: 0.14f,
            vignetteIntensity: 0.18f,
            postExposure: 1.15f);

        // 10 ReflectionProbes (Box Projection ON) covering every sector of Level 0 (Section C.1 #3)
        var probesParent = CreateGroup(lightsParent, "ReflectionProbes");
        var probeSpecs = new (string name, Vector3 pos, Vector3 size)[]
        {
            ("RP_L0_Checkpoint",  new Vector3(5.0f,  1.6f, 12.8f), new Vector3(11.0f, 3.6f, 6.4f)),
            ("RP_L0_Utility",     new Vector3(7.7f,  1.6f, 19.6f), new Vector3(5.4f,  3.6f, 8.6f)),
            ("RP_L0_Reception",   new Vector3(13.0f, 1.6f, 14.5f), new Vector3(7.0f,  3.6f, 14.5f)),
            ("RP_L0_Lounge",      new Vector3(13.0f, 1.6f, 5.1f),  new Vector3(7.0f,  3.6f, 6.0f)),
            ("RP_L0_Restroom_M",  new Vector3(17.5f, 1.6f, 21.5f), new Vector3(3.8f,  3.6f, 4.8f)),
            ("RP_L0_Restroom_W",  new Vector3(20.5f, 1.6f, 21.5f), new Vector3(3.8f,  3.6f, 4.8f)),
            ("RP_L0_Bullpen",     new Vector3(28.0f, 1.6f, 13.5f), new Vector3(13.0f, 3.6f, 12.0f)),
            ("RP_L0_Execs",       new Vector3(27.0f, 1.6f, 21.5f), new Vector3(11.0f, 3.6f, 5.0f)),
            ("RP_L0_IT",          new Vector3(35.6f, 1.6f, 21.5f), new Vector3(8.0f,  3.6f, 5.0f)),
            ("RP_L0_ConfBreak",   new Vector3(36.5f, 1.6f, 10.0f), new Vector3(7.0f,  3.6f, 16.0f)),
        };
        foreach (var rp in probeSpecs)
            OriginalEntityGfxPipeline.CreateReflectionProbe(probesParent, rp.name, rp.pos, rp.size, 128);

        return probesParent;
    }

    // ------------------------- GAMEPLAY & PLAYER -------------------------
    static void BuildGameplayMarkers(Transform root, LayoutData layout)
    {
        var gp = CreateGroup(root, "Gameplay");
        var spawn = new GameObject("Spawn_Player");
        spawn.transform.SetParent(gp, false);
        spawn.transform.position = ToVec3(layout.meta.player_spawn.pos);
        spawn.transform.rotation = Quaternion.Euler(0f, layout.meta.player_spawn.rotY, 0f);

        var trigGroup = CreateGroup(gp, "Triggers");
        foreach (var t in layout.triggers)
        {
            var go = new GameObject(t.name);
            go.transform.SetParent(trigGroup, false);
            go.transform.position = ToVec3(t.pos);
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = ToVec3(t.size);

            if (t.name == "Trigger_03_ArchitectLightGuide")
            {
                var flicker = go.AddComponent<ArchitectLightFlickerTrigger>();
                var corrLightGo = GameObject.Find("L_Corridor_North");
                if (corrLightGo != null)
                    flicker.Configure(corrLightGo.GetComponent<Light>());
            }
        }

        // Central Stairwell -> Level -1 (Sector B: Laboratories)
        var toLvlMinus1 = new GameObject("Trigger_Stairs_To_LevelMinus1");
        toLvlMinus1.transform.SetParent(trigGroup, false);
        toLvlMinus1.transform.position = new Vector3(19.8f, -0.75f, 10.95f);
        var toCol = toLvlMinus1.AddComponent<BoxCollider>();
        toCol.isTrigger = true;
        toCol.size = new Vector3(1.5f, 2.2f, 2.0f);
        toLvlMinus1.AddComponent<FloorTransitionTrigger>().Configure("Nivel-1_Laboratorios", "FromLevel0_Stairs");

        var spawnGroup = CreateGroup(gp, "SpawnPoints");
        var fromStairs = new GameObject("Spawn_FromLevelMinus1_Stairs");
        fromStairs.transform.SetParent(spawnGroup, false);
        fromStairs.transform.SetPositionAndRotation(new Vector3(19.8f, 0.05f, 16.30f), Quaternion.Euler(0f, 0f, 0f));
        fromStairs.AddComponent<FloorSpawnPoint>().Configure("FromLevelMinus1_Stairs", "Door_CentralStair");
    }

    static void PlacePlayer(LayoutData layout)
    {
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab == null)
        {
            Debug.LogWarning("[LEVEL 0] Player.prefab not found at " + PlayerPrefabPath);
            return;
        }
        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        player.name = "Player";
        player.transform.position = ToVec3(layout.meta.player_spawn.pos);
        player.transform.rotation = Quaternion.Euler(0f, layout.meta.player_spawn.rotY, 0f);

        // Unified 'E' interaction via InteractionScanner + Level0GameplayBootstrap (no legacy PlayerInteractor)
        var legacy = player.GetComponent<PlayerInteractor>();
        if (legacy != null) legacy.enabled = false;
        if (player.GetComponent<InteractionScanner>() == null)
            player.AddComponent<InteractionScanner>();

        var bootstrap = player.GetComponent<Level0GameplayBootstrap>();
        if (bootstrap == null)
            bootstrap = player.AddComponent<Level0GameplayBootstrap>();
        ConfigureGameplayBootstrap(bootstrap);
    }

    static void ConfigureGameplayBootstrap(Level0GameplayBootstrap bootstrap)
    {
        if (bootstrap == null)
            return;

        var serialized = new SerializedObject(bootstrap);
        var unlockProp = serialized.FindProperty("unlockAllDoors");
        if (unlockProp != null)
            unlockProp.boolValue = false;

        SetObjectReference(serialized, "flashlightItem",
            AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Gameplay/Items/flashlight.asset"));
        SetObjectReference(serialized, "securityCardFace",
            AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/RESOURCES/3D models/Assets/Texturas/Props/T_PTarjetaAcceso_Face.png"));
        SetObjectReference(serialized, "keyPickupPrefab",
            AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/PF_PLlave.prefab"));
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
