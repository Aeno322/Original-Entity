using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the administrative section architecture from the modular OBJ kit located at
/// Assets/RESOURCES/3D models/Assets/Paredes/Administracion.
/// The builder only creates architecture (walls/floors) and scene references. It never
/// edits the original models, materials or textures.
/// </summary>
public static class AdministrativeSectionBuilder
{
    const string AssetRoot = "Assets/RESOURCES/3D models/Assets/Paredes/Administracion";
    const string ScenePath = "Assets/Scenes/Administrative_Section.unity";
    const string GeneratedMaterialFolder = "Assets/Generated/AdministrativeSection/Materials";
    const float TargetWallHeight = 3.0f;

    // Modular dimensions are derived from the real meshes at build time so the
    // architecture always matches the source assets exactly.
    static float A; // W01 panel width
    static float B; // W03 panel width
    static float C; // W04 panel width
    static float D; // W02 panel width

    static WallDef W01, W02, W03, W04;
    static FloorDef F01, F02, F03;

    static Transform architecture;
    static readonly List<string> buildLog = new List<string>();

    [MenuItem("Tools/Administrative Section/Build Scene")]
    public static void Build()
    {
        try
        {
            LoadKit();
            ComputeLayoutUnits();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = new GameObject("Administrative_Section").transform;
            architecture = new GameObject("Architecture").transform;
            architecture.SetParent(root, false);

            BuildReception();
            BuildGeneralAdministration();
            BuildPrivateOffices();
            BuildArchive();
            BuildDirectorOffice();
            BuildCorridors();

            BuildNavigationReference(root);
            BuildScenePreview(root);
            ConfigureEnvironment();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ADMIN] Scene built successfully at " + ScenePath);
            foreach (var line in buildLog)
                Debug.Log("[ADMIN] " + line);
        }
        catch (Exception ex)
        {
            Debug.LogError("[ADMIN] Build failed: " + ex);
            throw;
        }
    }

    // ------------------------------------------------------------------ KIT

    class WallDef
    {
        public string Name;
        public Mesh Mesh;
        public Material Material;
        public Bounds Bounds;
        public float Scale;
        public float Step;
        public float PanelHeight;
        public float Thickness;
    }

    class FloorDef
    {
        public string Name;
        public Mesh Mesh;
        public Material Material;
        public Bounds Bounds;
        public float Scale;
        public float StepX;
        public float StepZ;
    }

    static void LoadKit()
    {
        W01 = LoadWall("0ParedYesoGris.obj", "W01_GypsumGrey");
        W02 = LoadWall("0ParedYesoDeteriorada.obj", "W02_GypsumDamaged");
        W03 = LoadWall("0ParedAcustica.obj", "W03_Acoustic");
        W04 = LoadWall("0ParedDecoracion.obj", "W04_Corporate");

        // The source wall meshes are single-sided architectural panels. A scene
        // material variant with backface culling disabled is used so the panels
        // are visible from both sides of every partition. The original material
        // assets, textures and meshes remain untouched.
        W01.Material = EnsureDoubleSidedMaterial(W01.Material, "W01_GypsumGrey");
        W02.Material = EnsureDoubleSidedMaterial(W02.Material, "W02_GypsumDamaged");
        W03.Material = EnsureDoubleSidedMaterial(W03.Material, "W03_Acoustic");
        W04.Material = EnsureDoubleSidedMaterial(W04.Material, "W04_Corporate");

        F01 = LoadFloor("0SueloViniloClaro.obj", "F01_LightVinyl");
        F02 = LoadFloor("0SueloViniloOscuro.obj", "F02_DarkVinyl");
        F03 = LoadFloor("0SueloAlfombraGris.obj", "F03_Carpet");

        buildLog.Add($"W01 step={W01.Step:F3} h={W01.PanelHeight:F3} t={W01.Thickness:F3}");
        buildLog.Add($"W02 step={W02.Step:F3} h={W02.PanelHeight:F3} t={W02.Thickness:F3}");
        buildLog.Add($"W03 step={W03.Step:F3} h={W03.PanelHeight:F3} t={W03.Thickness:F3}");
        buildLog.Add($"W04 step={W04.Step:F3} h={W04.PanelHeight:F3} t={W04.Thickness:F3}");
        buildLog.Add($"F01 step=({F01.StepX:F3},{F01.StepZ:F3})");
        buildLog.Add($"F02 step=({F02.StepX:F3},{F02.StepZ:F3})");
        buildLog.Add($"F03 step=({F03.StepX:F3},{F03.StepZ:F3})");
    }

    static GameObject LoadSource(string fileName)
    {
        var path = $"{AssetRoot}/{fileName}";
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (go == null)
            throw new FileNotFoundException("Could not load modular asset: " + path);
        return go;
    }

    static WallDef LoadWall(string fileName, string displayName)
    {
        var src = LoadSource(fileName);
        var mf = src.GetComponentInChildren<MeshFilter>();
        var mr = src.GetComponentInChildren<MeshRenderer>();
        if (mf == null || mf.sharedMesh == null || mr == null || mr.sharedMaterial == null)
            throw new InvalidOperationException("Invalid wall asset: " + fileName);

        var mesh = mf.sharedMesh;
        var b = mesh.bounds;
        var scale = TargetWallHeight / (4f * b.size.y);
        return new WallDef
        {
            Name = displayName,
            Mesh = mesh,
            Material = mr.sharedMaterial,
            Bounds = b,
            Scale = scale,
            Step = b.size.x * scale,
            PanelHeight = b.size.y * scale,
            Thickness = b.size.z * scale
        };
    }

    static FloorDef LoadFloor(string fileName, string displayName)
    {
        var src = LoadSource(fileName);
        var mf = src.GetComponentInChildren<MeshFilter>();
        var mr = src.GetComponentInChildren<MeshRenderer>();
        if (mf == null || mf.sharedMesh == null || mr == null || mr.sharedMaterial == null)
            throw new InvalidOperationException("Invalid floor asset: " + fileName);

        var mesh = mf.sharedMesh;
        var b = mesh.bounds;
        return new FloorDef
        {
            Name = displayName,
            Mesh = mesh,
            Material = mr.sharedMaterial,
            Bounds = b,
            Scale = 1f,
            StepX = b.size.x,
            StepZ = b.size.z
        };
    }

    static void ComputeLayoutUnits()
    {
        A = W01.Step;
        B = W03.Step;
        C = W04.Step;
        D = W02.Step;
    }

    static Material EnsureDoubleSidedMaterial(Material source, string key)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Generated"))
            AssetDatabase.CreateFolder("Assets", "Generated");
        if (!AssetDatabase.IsValidFolder("Assets/Generated/AdministrativeSection"))
            AssetDatabase.CreateFolder("Assets/Generated", "AdministrativeSection");
        if (!AssetDatabase.IsValidFolder(GeneratedMaterialFolder))
            AssetDatabase.CreateFolder("Assets/Generated/AdministrativeSection", "Materials");

        var path = $"{GeneratedMaterialFolder}/{key}_DoubleSided.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(source);
            mat.name = key + "_DoubleSided";
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.CopyPropertiesFromMaterial(source);
            mat.name = key + "_DoubleSided";
        }

        if (mat.HasProperty("_Cull"))
            mat.SetFloat("_Cull", 0f);
        if (mat.HasProperty("_CullMode"))
            mat.SetFloat("_CullMode", 0f);
        mat.doubleSidedGI = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------------------------------------------------ WALLS

    struct Opening
    {
        public float Start;
        public float End;
        public int RemovedRows; // rows removed from the bottom. 4 = full height opening.

        public Opening(float start, float end, int removedRows)
        {
            Start = start;
            End = end;
            RemovedRows = removedRows;
        }
    }

    static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    /// <summary>
    /// Builds one modular wall run. axis 'X' means the run advances along world X at a
    /// fixed world Z. axis 'Z' advances along world Z at a fixed world X.
    /// start/end are world coordinates along the run. Openings use the same coordinates.
    /// </summary>
    static void BuildWall(Transform parent, string name, WallDef def, char axis,
                          float fixedCoord, float start, float end, params Opening[] openings)
    {
        if (end < start)
        {
            var t = start; start = end; end = t;
        }

        var length = end - start;
        var columns = Mathf.RoundToInt(length / def.Step);
        var covered = columns * def.Step;
        if (Mathf.Abs(covered - length) > 0.02f)
        {
            columns = Mathf.CeilToInt(length / def.Step);
            buildLog.Add($"WARN {name}: run {length:F3} snapped to {columns} x {def.Step:F3} = {columns * def.Step:F3}");
        }

        var walls = Group(parent, name);
        for (int c = 0; c < columns; c++)
        {
            var colStart = start + c * def.Step;
            var colEnd = colStart + def.Step;
            var removedRows = 0;
            foreach (var o in openings)
            {
                var overlap = Mathf.Min(colEnd, o.End) - Mathf.Max(colStart, o.Start);
                if (overlap > def.Step * 0.5f)
                {
                    removedRows = Mathf.Max(removedRows, o.RemovedRows);
                }
            }

            for (int r = 0; r < 4; r++)
            {
                if (r < removedRows)
                    continue;
                PlaceWallPanel(walls, def, axis, fixedCoord, colStart, r, c);
            }
        }
    }

    static void PlaceWallPanel(Transform parent, WallDef def, char axis, float fixedCoord, float colStart, int row, int column)
    {
        var go = new GameObject($"{def.Name}_{axis}_{column:00}_{row}");
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * def.Scale;

        var b = def.Bounds;
        var y = row * def.PanelHeight - b.min.y * def.Scale;

        if (axis == 'X')
        {
            go.transform.rotation = Quaternion.identity;
            go.transform.position = new Vector3(
                colStart - b.min.x * def.Scale,
                y,
                fixedCoord - b.center.z * def.Scale);
        }
        else
        {
            go.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            go.transform.position = new Vector3(
                fixedCoord + b.center.z * def.Scale,
                y,
                colStart - b.min.x * def.Scale);
        }

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = def.Mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = def.Material;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        var bc = go.AddComponent<BoxCollider>();
        bc.center = b.center;
        bc.size = b.size;

        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic |
                                                     StaticEditorFlags.OccluderStatic |
                                                     StaticEditorFlags.OccludeeStatic |
                                                     StaticEditorFlags.ContributeGI |
                                                     StaticEditorFlags.ReflectionProbeStatic);
    }

    // ------------------------------------------------------------------ FLOORS

    static void BuildFloor(Transform parent, string name, FloorDef def,
                           float x0, float x1, float z0, float z1, float topOffset)
    {
        var floor = Group(parent, name);
        var b = def.Bounds;
        var countX = Mathf.CeilToInt((x1 - x0) / def.StepX);
        var countZ = Mathf.CeilToInt((z1 - z0) / def.StepZ);

        for (int ix = 0; ix < countX; ix++)
        {
            for (int iz = 0; iz < countZ; iz++)
            {
                var go = new GameObject($"{def.Name}_{ix:00}_{iz:00}");
                go.transform.SetParent(floor, false);
                go.transform.position = new Vector3(
                    x0 - b.min.x + ix * def.StepX,
                    topOffset - b.max.y,
                    z0 - b.min.z + iz * def.StepZ);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = def.Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = def.Material;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;

                var bc = go.AddComponent<BoxCollider>();
                bc.center = b.center;
                bc.size = b.size;

                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic |
                                                             StaticEditorFlags.OccludeeStatic |
                                                             StaticEditorFlags.ContributeGI |
                                                             StaticEditorFlags.ReflectionProbeStatic);
            }
        }
        buildLog.Add($"{name}: floor tiles {countX} x {countZ}");
    }

    // ------------------------------------------------------------------ ZONES

    // Master coordinates (metres). Comments show the modular logic.
    // Reception: 9 x 8 W01 modules.
    const float RX0 = 0f;
    static float RX1 => 9f * A;
    const float RZ0 = 0f;
    static float RZ1 => 8f * A;

    // Main corridor: 3 W01 modules wide.
    static float CZ0 => RZ1;
    static float CZ1 => RZ1 + 3f * A;
    static float CX0 => 5f * A;
    static float CX1 => SX1;

    // General administration: 11 x 9 W01 modules.
    const float GX0 = 0f;
    static float GX1 => 11f * A;
    static float GZ0 => CZ1;
    static float GZ1 => GZ0 + 9f * A;

    // Archive: 7 x 6 W02 modules.
    static float AX0 => RX1;
    static float AX1 => AX0 + 7f * D;
    static float AZ1 => RZ1;
    static float AZ0 => AZ1 - 6f * D;

    // Private offices: 5 x 5 W03 modules.
    static float OX0 => GX1;
    static float OX1 => OX0 + 5f * B;
    static float OZ0 => GZ0;
    static float OZ1 => OZ0 + 5f * B;
    static float OZ2 => OZ1 + 5f * B;

    // Secondary corridor: 2 W01 modules wide.
    static float SX0 => OX1;
    static float SX1 => SX0 + 2f * A;
    static float SZ0 => GZ0;
    static float SZ1 => OZ2;

    // Third office (east of secondary corridor): 5 x 5 W03 modules.
    static float TX0 => SX1;
    static float TX1 => TX0 + 5f * B;
    static float TZ0 => GZ0;
    static float TZ1 => TZ0 + 5f * B;

    // Director's office: 7 x 6 W03 modules. Its east wall is aligned with the
    // east wall of the secondary corridor so the corridor terminates in a clean
    // return instead of a narrow sliver of wall.
    static float DX0 => GX1 + (SX1 - (GX1 + 7f * B));
    static float DX1 => SX1;
    static float DZ0 => SZ1;
    static float DZ1 => DZ0 + 6f * B;

    static void BuildReception()
    {
        var zone = Group(architecture, "Reception");
        var walls = Group(zone, "Walls");

        var entranceStart = RX0 + 4f * A;
        var entranceEnd = entranceStart + 2f * A;
        BuildWall(walls, "South_Wall_Entrance", W01, 'X', RZ0, RX0, RX1,
            new Opening(entranceStart, entranceEnd, 3));
        BuildWall(walls, "West_Wall", W01, 'Z', RX0, RZ0, RZ1);
        BuildWall(walls, "East_Wall", W01, 'Z', RX1, RZ0, RZ1);
        BuildWall(walls, "North_Wall_Corridor_Link", W01, 'X', RZ1, RX0, RX1,
            new Opening(RX0 + 6f * A, RX0 + 8f * A, 3));

        // Corporate feature wall behind the reception desk area, applied on the
        // reception side of the north wall. Six W04 modules cover the solid part.
        var featureEnd = RX0 + 6f * A;
        var featureStart = featureEnd - 6f * C;
        var featureZ = RZ1 - W01.Thickness * 0.5f - W04.Thickness * 0.5f + 0.005f;
        var feature = Group(zone, "Feature_Wall");
        BuildWall(feature, "Corporate_Backdrop", W04, 'X', featureZ, featureStart, featureEnd);

        BuildFloor(zone, "Floor_Light_Vinyl", F01, RX0, RX1, RZ0, RZ1, 0.000f);
    }

    static void BuildGeneralAdministration()
    {
        var zone = Group(architecture, "General_Administration");
        var walls = Group(zone, "Walls");

        BuildWall(walls, "West_Wall", W01, 'Z', GX0, GZ0, GZ1);
        BuildWall(walls, "East_Wall", W01, 'Z', GX1, GZ0, GZ1);
        BuildWall(walls, "North_Wall", W01, 'X', GZ1, GX0, GX1);
        BuildWall(walls, "South_Wall_Corridor", W01, 'X', GZ0, GX0, GX1,
            new Opening(CX0, CX0 + 2f * A, 3));

        BuildFloor(zone, "Floor_Carpet", F03, GX0, GX1, GZ0, GZ1, 0.0006f);
    }

    static void BuildPrivateOffices()
    {
        var offices = Group(architecture, "Private_Offices");

        // OFFICE 01 (door to main corridor).
        var o1 = Group(offices, "Office_01");
        var o1w = Group(o1, "Walls");
        BuildWall(o1w, "South_Wall_Corridor_Door", W03, 'X', OZ0, OX0, OX1,
            new Opening(OX0 + 2f * B, OX0 + 3f * B, 3));
        BuildWall(o1w, "East_Wall_Secondary_Corridor", W03, 'Z', OX1, OZ0, OZ1);
        BuildWall(o1w, "North_Wall_Shared_Office02", W03, 'X', OZ1, OX0, OX1);
        BuildFloor(o1, "Floor_Carpet", F03, OX0, OX1, OZ0, OZ1, 0.0009f);

        // OFFICE 02 (door to secondary corridor).
        var o2 = Group(offices, "Office_02");
        var o2w = Group(o2, "Walls");
        BuildWall(o2w, "East_Wall_Secondary_Corridor_Door", W03, 'Z', OX1, OZ1, OZ2,
            new Opening(OZ1 + 2f * B, OZ1 + 3f * B, 3));
        BuildWall(o2w, "North_Wall_Shared_Director", W03, 'X', OZ2, OX0, OX1);
        BuildFloor(o2, "Floor_Carpet", F03, OX0, OX1, OZ1, OZ2, 0.0012f);

        // OFFICE 03 (east of secondary corridor).
        var o3 = Group(offices, "Office_03");
        var o3w = Group(o3, "Walls");
        BuildWall(o3w, "West_Wall_Secondary_Corridor_Door", W03, 'Z', TX0, TZ0, TZ1,
            new Opening(TZ0 + 2f * B, TZ0 + 3f * B, 3));
        BuildWall(o3w, "South_Wall", W03, 'X', TZ0, TX0, TX1);
        BuildWall(o3w, "East_Wall", W03, 'Z', TX1, TZ0, TZ1);
        BuildWall(o3w, "North_Wall", W03, 'X', TZ1, TX0, TX1);
        BuildFloor(o3, "Floor_Carpet", F03, TX0, TX1, TZ0, TZ1, 0.0015f);
    }

    static void BuildArchive()
    {
        var zone = Group(architecture, "Archive_Room");
        var walls = Group(zone, "Walls");

        BuildWall(walls, "South_Wall", W02, 'X', AZ0, AX0, AX1);
        BuildWall(walls, "East_Wall", W02, 'Z', AX1, AZ0, AZ1);
        var doorStart = AX0 + 4f * D;
        BuildWall(walls, "North_Wall_Corridor_Door", W02, 'X', AZ1, AX0, AX1,
            new Opening(doorStart, doorStart + D, 3));

        BuildFloor(zone, "Floor_Dark_Vinyl", F02, AX0, AX1, AZ0, AZ1, 0.0003f);
    }

    static void BuildDirectorOffice()
    {
        var zone = Group(architecture, "Director_Office");
        var walls = Group(zone, "Walls");

        // The south wall opens onto the secondary corridor through its last two
        // W03 modules (the 2-module wide access).
        BuildWall(walls, "South_Wall_Corridor_Entry", W03, 'X', DZ0, DX0, DX1,
            new Opening(DX1 - 2f * B, DX1, 3));
        BuildWall(walls, "West_Wall", W03, 'Z', DX0, DZ0, DZ1);
        BuildWall(walls, "East_Wall", W03, 'Z', DX1, DZ0, DZ1);
        BuildWall(walls, "North_Wall", W03, 'X', DZ1, DX0, DX1);

        var featureEnd = DX1;
        var featureStart = featureEnd - 6f * C;
        var featureZ = DZ1 - W03.Thickness * 0.5f - W04.Thickness * 0.5f + 0.005f;
        var feature = Group(zone, "Feature_Wall");
        BuildWall(feature, "Corporate_Backdrop", W04, 'X', featureZ, featureStart, featureEnd);

        BuildFloor(zone, "Floor_Carpet", F03, DX0, DX1, DZ0, DZ1, 0.0018f);
    }

    static void BuildCorridors()
    {
        var corridors = Group(architecture, "Corridors");

        var main = Group(corridors, "Main_Corridor");
        var mainWalls = Group(main, "Walls");
        // End caps and the exposed south wall east of the archive.
        BuildWall(mainWalls, "West_End_Wall", W01, 'Z', CX0, CZ0, CZ1);
        BuildWall(mainWalls, "East_End_Wall", W01, 'Z', CX1, CZ0, CZ1);
        BuildWall(mainWalls, "South_Wall_Service", W01, 'X', CZ0, AX1, CX1);
        BuildFloor(main, "Floor_Dark_Vinyl", F02, CX0, CX1, CZ0, CZ1, 0.0003f);

        var secondary = Group(corridors, "Secondary_Corridors");
        var secWalls = Group(secondary, "Walls");
        // The secondary corridor is closed by the director's office south wall.
        // No extra return is needed: the director wall spans the full corridor end.
        BuildFloor(secondary, "Floor_Dark_Vinyl", F02, SX0, SX1, SZ0, SZ1, 0.0003f);
    }

    // ------------------------------------------------------------------ SCENE HELPERS

    static void BuildNavigationReference(Transform root)
    {
        var nav = Group(root, "Navigation_Reference");
        Marker(nav, "Entry_Point", new Vector3((RX0 + 4.5f * A), 0f, 0.8f));
        Marker(nav, "Reception_Focus", new Vector3(RX1 * 0.5f, 0f, RZ1 * 0.55f));
        Marker(nav, "Main_Corridor_Junction", new Vector3((CX0 + CX1) * 0.5f, 0f, (CZ0 + CZ1) * 0.5f));
        Marker(nav, "Secondary_Corridor_Junction", new Vector3((SX0 + SX1) * 0.5f, 0f, SZ0 + 1.2f));
        Marker(nav, "Director_Office_Marker", new Vector3((DX0 + DX1) * 0.5f, 0f, (DZ0 + DZ1) * 0.5f));
    }

    static void Marker(Transform parent, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
    }

    static void BuildScenePreview(Transform root)
    {
        var preview = Group(root, "Scene_Preview");

        var camGo = new GameObject("Preview_Camera");
        camGo.transform.SetParent(preview, false);
        camGo.transform.position = new Vector3((RX0 + 4.5f * A), 1.65f, 1.2f);
        camGo.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        camGo.tag = "MainCamera";
        camGo.AddComponent<AudioListener>();

        var lightGo = new GameObject("Directional_Light");
        lightGo.transform.SetParent(preview, false);
        lightGo.transform.rotation = Quaternion.Euler(52f, -28f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1f, 0.96f, 0.9f);
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;

        // Soft fill from the opposite direction so the reverse faces of the
        // single-sided modular walls remain readable without flattening the
        // key light.
        var fillGo = new GameObject("Directional_Fill");
        fillGo.transform.SetParent(preview, false);
        fillGo.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(0.72f, 0.8f, 0.95f);
        fill.intensity = 0.42f;
        fill.shadows = LightShadows.None;
    }

    static void ConfigureEnvironment()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.43f, 0.46f);
        RenderSettings.fog = false;
    }

    // ------------------------------------------------------------------ VALIDATION

    [MenuItem("Tools/Administrative Section/Validate Scene")]
    public static void Validate()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            Debug.LogError("[ADMIN] Validation must run on " + ScenePath);
            return;
        }

        var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
        int walls = 0, floors = 0, colliders = 0, missingMaterials = 0;
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        foreach (var t in all)
        {
            if (t.name.StartsWith("W0", StringComparison.Ordinal))
            {
                walls++;
                var mr = t.GetComponent<MeshRenderer>();
                if (mr == null || mr.sharedMaterial == null) missingMaterials++;
            }
            if (t.name.StartsWith("F0", StringComparison.Ordinal))
            {
                floors++;
                var mr = t.GetComponent<MeshRenderer>();
                if (mr == null || mr.sharedMaterial == null) missingMaterials++;
            }
            if (t.GetComponent<Collider>() != null)
                colliders++;
            if (t.name.StartsWith("W0", StringComparison.Ordinal) || t.name.StartsWith("F0", StringComparison.Ordinal))
            {
                var r = t.GetComponent<Renderer>();
                if (r != null)
                {
                    min = Vector3.Min(min, r.bounds.min);
                    max = Vector3.Max(max, r.bounds.max);
                }
            }
        }
        Debug.Log($"[ADMIN] Validation: walls={walls} floors={floors} colliders={colliders} missingMaterials={missingMaterials} boundsMin={min} boundsMax={max}");
    }
}
