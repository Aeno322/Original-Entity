using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Bodycam.Gameplay;
using Bodycam.Player;
using OriginalEntity.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the playable Level 0 — Sector A: Administration scene for Original Entity (Unity 6 URP).
/// Reads Level0_Architecture.fbx (9 watertight occlusion zones) + level0_layout.json,
/// creates shared GPU-instanced URP/Lit materials and prop prefabs, wires 1:1 'F'-key interactive doors,
/// rainy night forest window particles, FootstepSurface markers, URP lighting, ACES post-processing,
/// narrative triggers, and PlayerInteractor on Player.prefab.
/// </summary>
public static class Level0AdminMapBuilder
{
    const string MapRoot = "Assets/RESOURCES/3D models/Maps/Nivel0";
    const string Assets3DRoot = "Assets/RESOURCES/3D models/Assets";
    const string ArchFbxPath = MapRoot + "/Level0_Architecture.fbx";
    const string LayoutJsonPath = MapRoot + "/level0_layout.json";
    const string GeneratedRoot = "Assets/Generated/Level0_Admin";
    const string MatFolder = GeneratedRoot + "/Materials";
    const string PrefabFolder = GeneratedRoot + "/Prefabs";
    const string ScenePath = "Assets/Scenes/Nivel0_Administracion.unity";
    const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";

    [Serializable] class LayoutData { public MetaData meta; public ZoneEntry[] zones; public PropEntry[] props; public DoorEntry[] doors; public LightEntry[] lights; public TriggerEntry[] triggers; }
    [Serializable] class MetaData { public string level; public float[] dimensions_m; public float ceiling_height_m; public SpawnData player_spawn; }
    [Serializable] class SpawnData { public float[] pos; public float rotY; }
    [Serializable] class ZoneEntry { public string mesh; public string surface; }
    [Serializable] class PropEntry { public string id; public string asset; public float[] pos; public float rotY; public float rotX; public float[] scale; public string tag; }
    [Serializable] class DoorEntry { public string id; public string asset; public float[] pos; public float rotY; public float[] scale; public bool locked; public float openAngle; public float swingDir; }
    [Serializable] class LightEntry { public string name; public float[] pos; public string hex; public float intensity; public float range; public bool shadows; }
    [Serializable] class TriggerEntry { public string name; public float[] pos; public float[] size; public string note; }

    [MenuItem("Tools/Original Entity/Build Level 0 (Administration)")]
    public static void BuildLevel0()
    {
        try
        {
            EnsureFolders();
            ConfigureNormalMaps();
            AssetDatabase.Refresh();

            if (!File.Exists(LayoutJsonPath))
                throw new FileNotFoundException("Missing layout manifest: " + LayoutJsonPath);

            var layout = JsonUtility.FromJson<LayoutData>(File.ReadAllText(LayoutJsonPath));
            var archMaterials = BuildArchitectureMaterials();
            var propPrefabs = new Dictionary<string, GameObject>();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Level0_SectorA_Administration").transform;

            // 1. Architecture (9 watertight occlusion zones, Static + MeshCollider + FootstepSurface)
            var archBounds = BuildArchitecture(root, layout, archMaterials);

            // 2. Props (GPU-instanced shared Prefabs)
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
                if (Mathf.Abs(p.rotX) > 10f) pos.y += 0.32f; // tipped-over chair rests on floor!
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(p.rotX, p.rotY, 0f);
                inst.transform.localScale = ToVec3(p.scale);

                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (!hasPropBounds) { propsBounds = r.bounds; hasPropBounds = true; }
                    else propsBounds.Encapsulate(r.bounds);
                }

                bool isPickup = !string.IsNullOrEmpty(p.tag) && p.tag.StartsWith("Pickup_");
                if (!isPickup)
                    SetStaticRecursive(inst, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);
            }
            Debug.Log($"[LEVEL 0] Props world bounds: min={propsBounds.min}, max={propsBounds.max} (inside arch: {archBounds.Contains(propsBounds.center)})");

            // 3. 1:1 Hinged Interactive Doors (Press 'F' to open/close!)
            var doorsParent = CreateGroup(root, "Doors");
            foreach (var d in layout.doors)
            {
                var prefab = GetOrCreatePropPrefab(d.asset, propPrefabs, isDoor: true);
                if (prefab == null) continue;

                // Door meshes now have hinge baked directly at local X=0!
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
                interactable.Configure(d.locked, d.openAngle * dir, dir);
            }

            // 4. Performance-Budgeted URP Lighting & ACES Post-Processing (Windows cleanly open to exterior void for now)
            BuildLightingAndPostProcessing(root, layout);

            // 6. Narrative Triggers & Player with 'F' Interactor
            BuildGameplayMarkers(root, layout);
            PlacePlayer(layout);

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
        var mtlMats = BuildMaterialsFromMtl(Path.ChangeExtension(objPath, ".mtl"), baseName);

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
                            baseName.Contains("Llave");
        if (!skipCollider)
        {
            var b = ComputeLocalBounds(temp);
            var col = temp.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = b.size;
        }

        var prefab = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
        UnityEngine.Object.DestroyImmediate(temp);
        cache[relAsset] = prefab;
        return prefab;
    }

    static Dictionary<string, Material> BuildMaterialsFromMtl(string mtlAssetPath, string prefix)
    {
        var result = new Dictionary<string, Material>();
        if (!File.Exists(mtlAssetPath)) return result;

        string mtlDir = Path.GetDirectoryName(mtlAssetPath);
        string curMat = null;
        Color kd = Color.white, ke = Color.black;
        float metallic = 0f, rough = 0.55f, alpha = 1f;
        string mapKd = null, mapBump = null;

        void Commit()
        {
            if (string.IsNullOrEmpty(curMat)) return;
            string matPath = $"{MatFolder}/{curMat}.mat";
            result[curMat] = CreateOrUpdateUrpMaterial(matPath, curMat, kd, metallic, 1f - rough, alpha, ke, mapKd, mapBump);
        }

        foreach (var raw in File.ReadAllLines(mtlAssetPath))
        {
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
            var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            switch (parts[0])
            {
                case "newmtl":
                    Commit();
                    curMat = parts[1];
                    kd = Color.white; ke = Color.black; metallic = 0f; rough = 0.55f; alpha = 1f;
                    mapKd = null; mapBump = null;
                    break;
                case "Kd": if (parts.Length >= 4) kd = new Color(PF(parts[1]), PF(parts[2]), PF(parts[3]), 1f); break;
                case "Ke": if (parts.Length >= 4) ke = new Color(PF(parts[1]), PF(parts[2]), PF(parts[3]), 1f); break;
                case "Pm": metallic = PF(parts[1]); break;
                case "Pr": rough = PF(parts[1]); break;
                case "d": alpha = PF(parts[1]); break;
                case "map_Kd": mapKd = NormalizeAssetPath(Path.Combine(mtlDir, parts[parts.Length - 1])); break;
                case "map_Bump": mapBump = NormalizeAssetPath(Path.Combine(mtlDir, parts[parts.Length - 1])); break;
            }
        }
        Commit();
        return result;
    }

    static Dictionary<string, Material> BuildArchitectureMaterials()
    {
        string matTex = Assets3DRoot + "/Texturas/Materiales";
        string propTex = Assets3DRoot + "/Texturas/Props";
        string mapTex = MapRoot + "/Texturas";

        var specs = new (string name, string alb, string nrm, float met, float smooth, float alpha, Color tint, Color emit)[]
        {
            ("Mat_L0_YesoGris",         $"{matTex}/T_0YesoGris_Albedo.png",         $"{matTex}/T_0YesoGris_Normal.png",         0.00f, 0.22f, 1.0f, Color.white, Color.black),
            ("Mat_L0_YesoDeteriorado",  $"{matTex}/T_0YesoDeteriorado_Albedo.png",  $"{matTex}/T_0YesoDeteriorado_Normal.png",  0.00f, 0.16f, 1.0f, Color.white, Color.black),
            ("Mat_L0_MaderaCorp",       $"{matTex}/T_0MaderaListones_Albedo.png",   $"{matTex}/T_0MaderaListones_Normal.png",   0.00f, 0.36f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Acustico",         $"{matTex}/T_0PanelAcustico_Albedo.png",    $"{matTex}/T_0PanelAcustico_Normal.png",    0.00f, 0.12f, 1.0f, Color.white, Color.black),
            ("Mat_L0_MetalMarco",       $"{mapTex}/T_DuctoGalv_Albedo.png",         $"{mapTex}/T_DuctoGalv_Normal.png",         0.72f, 0.60f, 1.0f, Hex("#485054"), Color.black),
            ("Mat_L0_MetalOscuro",      $"{matTex}/T_2MuroMetal_Albedo.png",        $"{matTex}/T_2MuroMetal_Normal.png",        0.80f, 0.56f, 1.0f, Color.white, Color.black),
            ("Mat_L0_SueloViniloClaro", $"{matTex}/T_0ViniloClaro_Albedo.png",      $"{matTex}/T_0ViniloClaro_Normal.png",      0.00f, 0.40f, 1.0f, Color.white, Color.black),
            ("Mat_L0_SueloViniloOsc",   $"{matTex}/T_0ViniloOscuro_Albedo.png",     $"{matTex}/T_0ViniloOscuro_Normal.png",     0.00f, 0.38f, 1.0f, Color.white, Color.black),
            ("Mat_L0_SueloAlfombra",    $"{matTex}/T_0AlfombraGris_Albedo.png",     $"{matTex}/T_0AlfombraGris_Normal.png",     0.00f, 0.08f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Hormigon",         $"{matTex}/T_1HormigonLiso_Albedo.png",     $"{matTex}/T_1HormigonLiso_Normal.png",     0.00f, 0.24f, 1.0f, Color.white, Color.black),
            ("Mat_L0_TechoModular",     $"{matTex}/T_1PanelLabBlanco_Albedo.png",   $"{matTex}/T_1PanelLabBlanco_Normal.png",   0.00f, 0.20f, 1.0f, new Color(0.84f, 0.86f, 0.85f), Color.black),
            ("Mat_L0_LuzFluorescente",  null,                                       null,                                       0.00f, 0.80f, 1.0f, Hex("#DCE5E3"), Hex("#DCE5E3") * 2.4f),
            ("Mat_L0_VidrioEsmerilado", null,                                       null,                                       0.08f, 0.88f, 0.24f, new Color(0.18f, 0.25f, 0.29f, 0.24f), Color.black),
            ("Mat_L0_TapizOscuro",      $"{propTex}/T_PTelaSilla_Albedo.png",       $"{propTex}/T_PTelaSilla_Normal.png",       0.00f, 0.14f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Planta",           null,                                       null,                                       0.00f, 0.24f, 1.0f, Hex("#3A4D41"), Color.black),
            ("Mat_L0_SignARCH",         $"{mapTex}/T_Sign_ARCH_Lobby.png",          null,                                       0.10f, 0.65f, 1.0f, Color.white, new Color(0.24f, 0.27f, 0.27f)),
            ("Mat_L0_DuctoGalv",        $"{mapTex}/T_DuctoGalv_Albedo.png",         $"{mapTex}/T_DuctoGalv_Normal.png",         0.82f, 0.60f, 1.0f, Color.white, Color.black),
            ("Mat_L0_LedVerde",         null,                                       null,                                       0.00f, 0.80f, 1.0f, Hex("#77A58B"), Hex("#77A58B") * 2.5f),
            ("Mat_L0_LedRojo",          null,                                       null,                                       0.00f, 0.80f, 1.0f, Hex("#B43D32"), Hex("#B43D32") * 2.5f),
            ("Mat_L0_BosqueLluvia",     $"{mapTex}/T_Exterior_RainyForest.png",     null,                                       0.00f, 0.10f, 1.0f, Color.white, new Color(0.68f, 0.74f, 0.80f)),
            ("Mat_L0_CajaCarton",       $"{propTex}/T_PCajaCarton_Albedo.png",      $"{propTex}/T_PCajaCarton_Normal.png",      0.00f, 0.15f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Papel",            $"{mapTex}/T_Documento_ARCH.png",           null,                                       0.00f, 0.15f, 1.0f, Color.white, Color.black),
            ("Mat_L0_Carpeta",          null,                                       null,                                       0.00f, 0.22f, 1.0f, Hex("#8E7D60"), Color.black),
            ("Mat_L0_Ceramica",         null,                                       null,                                       0.05f, 0.82f, 1.0f, Hex("#CDD1CF"), Color.black),
            ("Mat_L0_TVScreen",         $"{mapTex}/T_TV_Conference_ARCH.png",       null,                                       0.05f, 0.78f, 1.0f, Color.white, new Color(0.55f, 0.58f, 0.58f)),
            ("Mat_L0_SignRestrooms",    $"{mapTex}/T_Sign_Restrooms.png",           null,                                       0.10f, 0.65f, 1.0f, Color.white, new Color(0.14f, 0.16f, 0.16f)),
            ("Mat_L0_TechoManchado",    $"{mapTex}/T_TechoManchado.png",            null,                                       0.00f, 0.14f, 1.0f, new Color(0.86f, 0.86f, 0.84f), Color.black),
            ("Mat_L0_Mampara",          $"{propTex}/T_PAceroPintado_Albedo.png",    $"{propTex}/T_PAceroPintado_Normal.png",    0.12f, 0.42f, 1.0f, Hex("#4A545B"), Color.black),
            ("Mat_L0_Encimera",         $"{matTex}/T_1HormigonLiso_Albedo.png",     $"{matTex}/T_1HormigonLiso_Normal.png",     0.04f, 0.58f, 1.0f, Hex("#5A6064"), Color.black),
        };

        var dict = new Dictionary<string, Material>();
        foreach (var s in specs)
        {
            string matPath = $"{MatFolder}/{s.name}.mat";
            dict[s.name] = CreateOrUpdateUrpMaterial(matPath, s.name, s.tint, s.met, s.smooth, s.alpha, s.emit, s.alb, s.nrm);
        }
        return dict;
    }

    static Material CreateOrUpdateUrpMaterial(string path, string name, Color baseCol, float metallic, float smoothness, float alpha, Color emission, string albPath, string nrmPath)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            mat.name = name;
        }

        mat.enableInstancing = true;
        mat.SetColor("_BaseColor", new Color(baseCol.r, baseCol.g, baseCol.b, alpha));
        mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
        mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));

        if (!string.IsNullOrEmpty(albPath))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
        }
        if (!string.IsNullOrEmpty(nrmPath))
        {
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            if (nrm != null)
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.SetFloat("_BumpScale", 0.78f);
                mat.EnableKeyword("_NORMALMAP");
            }
        }

        if (alpha < 0.99f)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        else
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetInt("_ZWrite", 1);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = -1;
        }

        if (emission.maxColorComponent > 0.01f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            if (!string.IsNullOrEmpty(albPath))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
                if (tex != null) mat.SetTexture("_EmissionMap", tex);
            }
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------- LIGHTING & POST-PROCESSING -------------------------
    static void BuildLightingAndPostProcessing(Transform root, LayoutData layout)
    {
        var lightsParent = CreateGroup(root, "Lighting");

        foreach (var l in layout.lights)
        {
            var go = new GameObject(l.name);
            go.transform.SetParent(lightsParent, false);
            go.transform.position = ToVec3(l.pos);

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Hex(l.hex);
            light.intensity = l.intensity * 1.4f;
            light.range = l.range;
            light.shadows = l.shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = 0.82f;
            light.shadowBias = 0.04f;
            light.shadowNormalBias = 0.25f;
        }

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#1D262B");
        RenderSettings.ambientEquatorColor = Hex("#161C1F");
        RenderSettings.ambientGroundColor = Hex("#101315");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Hex("#12171A");
        RenderSettings.fogDensity = 0.016f;

        var volGo = new GameObject("GlobalVolume_Level0_ArtDirection");
        volGo.transform.SetParent(lightsParent, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1f;

        string profilePath = $"{GeneratedRoot}/Level0_PostProcessProfile.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }
        else
        {
            profile.components.Clear();
        }

        var tm = profile.Add<Tonemapping>(true);
        tm.mode.Override(TonemappingMode.ACES);

        var ca = profile.Add<ColorAdjustments>(true);
        ca.saturation.Override(-14f);
        ca.contrast.Override(12f);

        var fg = profile.Add<FilmGrain>(true);
        fg.type.Override(FilmGrainLookup.Thin1);
        fg.intensity.Override(0.15f);
        fg.response.Override(0.8f);

        var vig = profile.Add<Vignette>(true);
        vig.color.Override(Hex("#101315"));
        vig.intensity.Override(0.24f);
        vig.smoothness.Override(0.45f);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1.1f);
        bloom.intensity.Override(0.30f);

        EditorUtility.SetDirty(profile);
        vol.sharedProfile = profile;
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
        }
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
        if (player.GetComponent<PlayerInteractor>() == null)
            player.AddComponent<PlayerInteractor>();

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
    static void ConfigureNormalMaps()
    {
        foreach (var folder in new[] { Assets3DRoot + "/Texturas", MapRoot + "/Texturas" })
        {
            if (!AssetDatabase.IsValidFolder(folder)) continue;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (!p.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase)) continue;
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.SaveAndReimport();
                }
            }
        }
    }

    static void EnsureFolders()
    {
        EnsureDir("Assets/Generated");
        EnsureDir(GeneratedRoot);
        EnsureDir(MatFolder);
        EnsureDir(PrefabFolder);
    }

    static void EnsureDir(string assetFolder)
    {
        if (AssetDatabase.IsValidFolder(assetFolder)) return;
        string parent = Path.GetDirectoryName(assetFolder).Replace("\\", "/");
        string name = Path.GetFileName(assetFolder);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureDir(parent);
        AssetDatabase.CreateFolder(parent, name);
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

    static string NormalizeAssetPath(string combined)
    {
        string norm = Path.GetFullPath(combined).Replace("\\", "/");
        string proj = Path.GetFullPath(Application.dataPath + "/..").Replace("\\", "/");
        if (norm.StartsWith(proj + "/", StringComparison.OrdinalIgnoreCase))
            return norm.Substring(proj.Length + 1);
        return combined.Replace("\\", "/");
    }

    static Vector3 ToVec3(float[] a) => (a != null && a.Length >= 3) ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
    static float PF(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
    static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;
}
