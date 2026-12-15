using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Shared Unity 6 (URP 17.7.0) graphics, PBR material, Roughness->MetallicGlossMap packer,
/// VolumeProfile sub-asset serializer, ReflectionProbe baker, and non-destructive FBX mesh
/// carve/material-split helper used across all 4 scenes of Original Entity.
/// </summary>
public static class OriginalEntityGfxPipeline
{
    public const string Assets3DRoot = "Assets/RESOURCES/3D models/Assets";
    public const string Level0TexRoot = "Assets/RESOURCES/3D models/Maps/Nivel0/Texturas";
    public const string LevelMinus1TexRoot = "Assets/RESOURCES/3D models/Maps/Nivel-1/Texturas";

    private static readonly HashSet<string> AlphaTransparencyTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "T_B_Watcher_Wall.png",
        "T_B_BloodDry.png",
        "T_B_Contam_Slime.png",
        "T_PlantaHoja_Albedo.png"
    };

    public enum NormalFilter
    {
        Any,
        OnlyXWall, // |normal.x| > 0.65 (north-south partition wall)
        OnlyZWall, // |normal.z| > 0.65 (east-west partition wall)
        NonFloor   // |normal.y| < 0.70 (walls/vertical faces only, never floors/ceilings)
    }

    public struct MeshCarveBox
    {
        public Bounds WorldBounds;
        public NormalFilter Filter;
        public string[] SourceMaterialContains;

        public MeshCarveBox(Vector3 min, Vector3 max, NormalFilter filter = NormalFilter.Any, string[] sourceMaterialContains = null)
        {
            WorldBounds = new Bounds((min + max) * 0.5f, max - min);
            Filter = filter;
            SourceMaterialContains = sourceMaterialContains;
        }
    }

    public struct MeshMaterialSplitRule
    {
        public Bounds WorldBounds;
        public NormalFilter Filter;
        public string[] SourceMaterialContains;
        public Material TargetMaterial;
    }

    // ------------------------- TEXTURE IMPORT CONFIG -------------------------
    public static void ConfigureProjectTextures()
    {
        string[] folders =
        {
            Assets3DRoot + "/Texturas",
            Level0TexRoot,
            LevelMinus1TexRoot
        };

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string folder in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    string fileName = Path.GetFileName(path);
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp == null) continue;

                    bool dirty = false;

                    if (fileName.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase))
                    {
                        if (imp.textureType != TextureImporterType.NormalMap)
                        {
                            imp.textureType = TextureImporterType.NormalMap;
                            dirty = true;
                        }
                    }
                    else if (fileName.EndsWith("_Roughness.png", StringComparison.OrdinalIgnoreCase))
                    {
                        if (imp.sRGBTexture)
                        {
                            imp.sRGBTexture = false;
                            dirty = true;
                        }
                    }
                    else if (AlphaTransparencyTextures.Contains(fileName))
                    {
                        if (!imp.alphaIsTransparency)
                        {
                            imp.alphaIsTransparency = true;
                            dirty = true;
                        }
                        if (imp.wrapMode != TextureWrapMode.Clamp && !fileName.Contains("Slime"))
                        {
                            imp.wrapMode = TextureWrapMode.Clamp;
                            dirty = true;
                        }
                    }

                    if (dirty)
                        imp.SaveAndReimport();
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
    }

    // ------------------------- ROUGHNESS -> METALLICGLOSSMAP PACKER -------------------------
    public static string FindSiblingRoughnessPath(string albPath, string explicitRoughPath = null)
    {
        if (!string.IsNullOrEmpty(explicitRoughPath) && File.Exists(explicitRoughPath))
            return explicitRoughPath;
        if (string.IsNullOrEmpty(albPath))
            return null;

        string candidate1 = albPath.EndsWith("_Albedo.png", StringComparison.OrdinalIgnoreCase)
            ? albPath.Substring(0, albPath.Length - "_Albedo.png".Length) + "_Roughness.png"
            : null;
        if (!string.IsNullOrEmpty(candidate1) && File.Exists(candidate1))
            return candidate1;

        string candidate2 = Path.ChangeExtension(albPath, null) + "_Roughness.png";
        if (File.Exists(candidate2))
            return candidate2;

        return null;
    }

    public static string FindSiblingNormalPath(string albPath, string explicitNormalPath = null)
    {
        if (!string.IsNullOrEmpty(explicitNormalPath) && File.Exists(explicitNormalPath))
            return explicitNormalPath;
        if (string.IsNullOrEmpty(albPath))
            return null;

        string candidate1 = albPath.EndsWith("_Albedo.png", StringComparison.OrdinalIgnoreCase)
            ? albPath.Substring(0, albPath.Length - "_Albedo.png".Length) + "_Normal.png"
            : null;
        if (!string.IsNullOrEmpty(candidate1) && File.Exists(candidate1))
            return candidate1;

        string candidate2 = Path.ChangeExtension(albPath, null) + "_Normal.png";
        if (File.Exists(candidate2))
            return candidate2;

        return null;
    }

    public static string FindSiblingEmissivePath(string albPath)
    {
        if (string.IsNullOrEmpty(albPath))
            return null;

        string candidate1 = albPath.EndsWith("_Albedo.png", StringComparison.OrdinalIgnoreCase)
            ? albPath.Substring(0, albPath.Length - "_Albedo.png".Length) + "_Emissive.png"
            : null;
        if (!string.IsNullOrEmpty(candidate1) && File.Exists(candidate1))
            return candidate1;

        string candidate2 = Path.ChangeExtension(albPath, null) + "_Emissive.png";
        if (File.Exists(candidate2))
            return candidate2;

        return null;
    }

    /// <summary>
    /// Packs scalar metallic into RGB and (1 - roughness) into Alpha for URP/Lit _MetallicGlossMap.
    /// Reads raw PNG bytes directly from disk so source textures do not need CPU Read/Write enabled.
    /// </summary>
    public static Texture2D GetOrCreateMaskMap(string roughAssetPath, float metallicScalar, string maskFolder)
    {
        if (string.IsNullOrEmpty(roughAssetPath) || !File.Exists(roughAssetPath))
            return null;

        EnsureDir(maskFolder);
        int mBucket = Mathf.RoundToInt(Mathf.Clamp01(metallicScalar) * 100f);
        string baseName = Path.GetFileNameWithoutExtension(roughAssetPath).Replace("_Roughness", "");
        string outPath = $"{maskFolder}/Mask_{baseName}_m{mBucket:D3}.png";

        bool needsBuild = !File.Exists(outPath) ||
                          File.GetLastWriteTimeUtc(roughAssetPath) > File.GetLastWriteTimeUtc(outPath);

        if (needsBuild)
        {
            byte[] srcBytes = File.ReadAllBytes(roughAssetPath);
            Texture2D srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!srcTex.LoadImage(srcBytes))
            {
                UnityEngine.Object.DestroyImmediate(srcTex);
                return null;
            }

            Color32[] pixels = srcTex.GetPixels32();
            byte metByte = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(metallicScalar) * 255f), 0, 255);
            for (int i = 0; i < pixels.Length; i++)
            {
                // Roughness is grayscale; invert to Smoothness in Alpha channel
                byte r = pixels[i].r;
                byte smooth = (byte)(255 - r);
                pixels[i] = new Color32(metByte, metByte, metByte, smooth);
            }

            Texture2D outTex = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false, true);
            outTex.SetPixels32(pixels);
            outTex.Apply(false, false);

            File.WriteAllBytes(outPath, outTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(srcTex);
            UnityEngine.Object.DestroyImmediate(outTex);

            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(outPath) as TextureImporter;
            if (imp != null)
            {
                imp.sRGBTexture = false;
                imp.alphaIsTransparency = false;
                imp.mipmapEnabled = true;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
    }

    // ------------------------- URP/LIT MATERIAL BUILDER -------------------------
    public static Material CreateOrUpdateUrpMaterial(
        string path,
        string name,
        Color baseCol,
        float metallic,
        float smoothness,
        float alpha,
        Color emission,
        string albPath,
        string nrmPath,
        string maskFolder,
        string roughPath = null,
        bool isTransparentDecal = false,
        bool isAlphaCutout = false,
        float cutoff = 0.45f)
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
        mat.SetColor("_BaseColor", new Color(baseCol.r, baseCol.g, baseCol.b, isTransparentDecal ? 1f : alpha));

        // Base map
        Texture2D albTex = !string.IsNullOrEmpty(albPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(albPath) : null;
        mat.SetTexture("_BaseMap", albTex);

        // Normal map (explicit or sibling auto-detect)
        string resolvedNrm = FindSiblingNormalPath(albPath, nrmPath);
        Texture2D nrmTex = !string.IsNullOrEmpty(resolvedNrm) ? AssetDatabase.LoadAssetAtPath<Texture2D>(resolvedNrm) : null;
        if (nrmTex != null)
        {
            mat.SetTexture("_BumpMap", nrmTex);
            mat.SetFloat("_BumpScale", 0.78f);
            mat.EnableKeyword("_NORMALMAP");
        }
        else
        {
            mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
        }

        // Roughness -> _MetallicGlossMap packer
        string resolvedRough = FindSiblingRoughnessPath(albPath, roughPath);
        Texture2D maskTex = !string.IsNullOrEmpty(resolvedRough)
            ? GetOrCreateMaskMap(resolvedRough, metallic, maskFolder)
            : null;
        if (maskTex != null)
        {
            mat.SetTexture("_MetallicGlossMap", maskTex);
            mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            mat.SetFloat("_Smoothness", 1.0f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        else
        {
            mat.SetTexture("_MetallicGlossMap", null);
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
        }

        // Surface mode: Cutout vs Transparent vs Opaque
        if (isAlphaCutout)
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", cutoff);
            mat.SetFloat("_Cull", 0f); // Double-sided for foliage leaves
            mat.SetInt("_SrcBlend", (int)BlendMode.One);
            mat.SetInt("_DstBlend", (int)BlendMode.Zero);
            mat.SetInt("_ZWrite", 1);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else if (isTransparentDecal || alpha < 0.99f)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (isTransparentDecal)
            {
                // Disable URP PreserveSpecular & Premultiply & IBL reflections so alpha=0 pixels are 100% invisible (zero grey/bright box)
                mat.SetFloat("_BlendModePreserveSpecular", 0f);
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.SetFloat("_EnvironmentReflections", 0f);
                mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        else
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.One);
            mat.SetInt("_DstBlend", (int)BlendMode.Zero);
            mat.SetInt("_ZWrite", 1);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = -1;
        }

        // Emission + clean sibling _Emissive.png mask detection
        string emissiveMaskPath = FindSiblingEmissivePath(albPath);
        Texture2D emissiveTex = !string.IsNullOrEmpty(emissiveMaskPath)
            ? AssetDatabase.LoadAssetAtPath<Texture2D>(emissiveMaskPath)
            : null;

        if (emission.maxColorComponent > 0.01f || emissiveTex != null)
        {
            mat.EnableKeyword("_EMISSION");
            Color finalEmit = emission.maxColorComponent > 0.01f ? emission : new Color(0.85f, 0.92f, 0.92f);
            mat.SetColor("_EmissionColor", finalEmit);
            mat.SetTexture("_EmissionMap", emissiveTex != null ? emissiveTex : albTex);
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.SetTexture("_EmissionMap", null);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------- MTL PARSER WITH PBR + CUTOUT -------------------------
    public static Dictionary<string, Material> BuildMaterialsFromMtl(string mtlAssetPath, string matFolder, string maskFolder)
    {
        var result = new Dictionary<string, Material>();
        if (!File.Exists(mtlAssetPath)) return result;

        string mtlDir = Path.GetDirectoryName(mtlAssetPath);
        string curMat = null;
        Color kd = Color.white, ke = Color.black;
        float metallic = 0f, rough = 0.55f, alpha = 1f;
        string mapKd = null, mapBump = null, mapPr = null;

        void Commit()
        {
            if (string.IsNullOrEmpty(curMat)) return;
            string matPath = $"{matFolder}/{curMat}.mat";
            bool isFoliageCutout = curMat.IndexOf("HojasCutout", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   (!string.IsNullOrEmpty(mapKd) && mapKd.EndsWith("T_PlantaHoja_Albedo.png", StringComparison.OrdinalIgnoreCase));
            result[curMat] = CreateOrUpdateUrpMaterial(
                matPath, curMat, kd, metallic, 1f - rough,
                isFoliageCutout ? 1f : alpha,
                ke, mapKd, mapBump, maskFolder,
                roughPath: mapPr,
                isTransparentDecal: false,
                isAlphaCutout: isFoliageCutout,
                cutoff: 0.45f);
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
                    mapKd = null; mapBump = null; mapPr = null;
                    break;
                case "Kd": if (parts.Length >= 4) kd = new Color(PF(parts[1]), PF(parts[2]), PF(parts[3]), 1f); break;
                case "Ke": if (parts.Length >= 4) ke = new Color(PF(parts[1]), PF(parts[2]), PF(parts[3]), 1f); break;
                case "Pm": metallic = PF(parts[1]); break;
                case "Pr": rough = PF(parts[1]); break;
                case "d": alpha = PF(parts[1]); break;
                case "map_Kd": mapKd = NormalizeAssetPath(Path.Combine(mtlDir, parts[parts.Length - 1])); break;
                case "map_Bump":
                case "bump":
                    mapBump = NormalizeAssetPath(Path.Combine(mtlDir, parts[parts.Length - 1]));
                    break;
                case "map_Pr":
                case "map_Roughness":
                    mapPr = NormalizeAssetPath(Path.Combine(mtlDir, parts[parts.Length - 1]));
                    break;
            }
        }
        Commit();
        return result;
    }

    // ------------------------- VALID URP VOLUME PROFILE SERIALIZER -------------------------
    public static VolumeProfile CreateOrUpdateVolumeProfile(
        string profilePath,
        float saturation,
        float contrast,
        float bloomThreshold,
        float bloomIntensity,
        float filmGrainIntensity,
        float vignetteIntensity,
        float postExposure = 1.1f)
    {
        EnsureDir(Path.GetDirectoryName(profilePath).Replace("\\", "/"));

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }
        else
        {
            // Clean up any orphaned sub-assets and broken null references
            profile.components.Clear();
            var allSub = AssetDatabase.LoadAllAssetsAtPath(profilePath);
            for (int i = 0; i < allSub.Length; i++)
            {
                if (allSub[i] != null && allSub[i] != profile)
                    UnityEngine.Object.DestroyImmediate(allSub[i], true);
            }
        }

        T AddComp<T>() where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        var tm = AddComp<Tonemapping>();
        tm.mode.Override(TonemappingMode.ACES);

        var ca = AddComp<ColorAdjustments>();
        ca.postExposure.Override(postExposure);
        ca.saturation.Override(saturation);
        ca.contrast.Override(contrast);

        var bloom = AddComp<Bloom>();
        bloom.threshold.Override(bloomThreshold);
        bloom.intensity.Override(bloomIntensity);
        bloom.scatter.Override(0.62f);

        var fg = AddComp<FilmGrain>();
        fg.type.Override(FilmGrainLookup.Thin1);
        fg.intensity.Override(filmGrainIntensity);
        fg.response.Override(0.8f);

        var vig = AddComp<Vignette>();
        vig.color.Override(Hex("#101315"));
        vig.intensity.Override(vignetteIntensity);
        vig.smoothness.Override(0.45f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    // ------------------------- REFLECTION PROBES -------------------------
    public static ReflectionProbe CreateReflectionProbe(
        Transform parent,
        string name,
        Vector3 position,
        Vector3 boxSize,
        int resolution = 128)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;

        var probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.boxProjection = true;
        probe.size = boxSize;
        probe.resolution = resolution;
        probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = Hex("#151B1E");
        probe.nearClipPlane = 0.2f;
        probe.farClipPlane = 30f;
        probe.intensity = 1.0f;
        probe.blendDistance = 1.2f;
        return probe;
    }

    /// <summary>
    /// Bakes all ReflectionProbes under probesRoot into static Cubemap EXRs when a real GPU
    /// device is active (Metal/DirectX), switching them to Custom baked mode so Edit-mode
    /// captures AND PlayMode immediately display real room reflections with zero runtime cost.
    /// Falls back gracefully to Realtime-OnAwake if running with -nographics.
    /// </summary>
    public static void BakeProbesIfPossible(Transform probesRoot, string probeFolder)
    {
        if (probesRoot == null) return;
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Debug.Log("[GFX] Null graphics device — leaving ReflectionProbes in Realtime OnAwake mode.");
            return;
        }

        EnsureDir(probeFolder);
        var probes = probesRoot.GetComponentsInChildren<ReflectionProbe>(true);
        int bakedCount = 0;
        for (int i = 0; i < probes.Length; i++)
        {
            var p = probes[i];
            if (p == null) continue;
            string exrPath = $"{probeFolder}/{p.name}.exr";
            p.mode = ReflectionProbeMode.Baked;
            bool ok = Lightmapping.BakeReflectionProbe(p, exrPath);
            if (ok)
            {
                AssetDatabase.ImportAsset(exrPath, ImportAssetOptions.ForceUpdate);
                var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(exrPath);
                if (cubemap != null)
                {
                    p.mode = ReflectionProbeMode.Custom;
                    p.customBakedTexture = cubemap;
                    bakedCount++;
                    continue;
                }
            }
            // Fallback
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        }
        Debug.Log($"[GFX] ReflectionProbes baked: {bakedCount}/{probes.Length} -> {probeFolder}");
    }

    // ------------------------- WAYFINDING ATLAS & PC SCREEN VARIANTS -------------------------
    public static void ApplyWayfindingCell(GameObject inst, string cellCode, bool isLevelMinus1, string matFolder, string maskFolder)
    {
        if (inst == null || string.IsNullOrEmpty(cellCode)) return;

        int col = 0, row = 0;
        int cols = isLevelMinus1 ? 3 : 2;
        int rows = isLevelMinus1 ? 3 : 4;

        // Parse A-01..A-08 or B-01..B-09
        string digits = cellCode.Length >= 2 ? cellCode.Substring(cellCode.Length - 2) : "01";
        if (int.TryParse(digits, out int idx) && idx >= 1)
        {
            int zero = idx - 1;
            row = Mathf.Clamp(zero / cols, 0, rows - 1);
            col = Mathf.Clamp(zero % cols, 0, cols - 1);
        }

        string atlasPath = isLevelMinus1
            ? $"{LevelMinus1TexRoot}/T_Sign_Wayfinding_L1_Atlas.png"
            : $"{Level0TexRoot}/T_Sign_Wayfinding_Atlas.png";

        string matName = $"Mat_Wayfinding_{cellCode.Replace('-', '_')}";
        string matPath = $"{matFolder}/{matName}.mat";
        Material mat = CreateOrUpdateUrpMaterial(
            matPath, matName, Color.white, 0.12f, 0.62f, 1.0f,
            new Color(0.14f, 0.17f, 0.17f), atlasPath, null, maskFolder);

        float sx = 1f / cols;
        float sy = 1f / rows;
        float ox = col * sx;
        float oy = 1f - (row + 1) * sy;
        Vector2 scale = new Vector2(sx, sy);
        Vector2 offset = new Vector2(ox, oy);
        mat.SetTextureScale("_BaseMap", scale);
        mat.SetTextureOffset("_BaseMap", offset);
        mat.SetTextureScale("_EmissionMap", scale);
        mat.SetTextureOffset("_EmissionMap", offset);
        EditorUtility.SetDirty(mat);

        foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = mr.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name.IndexOf("Wayfinding_Face", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    mats[i] = mat;
                    changed = true;
                }
            }
            if (changed) mr.sharedMaterials = mats;
        }
    }

    public static void ApplyScreenVariant(GameObject inst, string variant, string matFolder, string maskFolder)
    {
        if (inst == null || string.IsNullOrEmpty(variant)) return;

        string propTex = Assets3DRoot + "/Texturas/Props";
        string texPath = $"{propTex}/T_PComputadora_Screen_{variant}.png";
        if (!File.Exists(texPath)) return;

        string matName = $"Mat_PC_Screen_{variant}";
        string matPath = $"{matFolder}/{matName}.mat";
        Material mat = CreateOrUpdateUrpMaterial(
            matPath, matName, Color.white, 0.05f, 0.78f, 1.0f,
            new Color(0.75f, 0.85f, 0.86f), texPath, null, maskFolder);

        foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = mr.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string mn = mats[i].name;
                if (mn.IndexOf("Pantalla", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    mn.IndexOf("Screen", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    mats[i] = mat;
                    changed = true;
                }
            }
            if (changed) mr.sharedMaterials = mats;
        }
    }

    // ------------------------- NON-DESTRUCTIVE FBX MESH CARVE & MATERIAL SPLIT -------------------------
    private struct ClipVert
    {
        public Vector3 PosLocal;
        public Vector3 PosWorld;
        public Vector3 Normal;
        public Vector4 Tangent;
        public Vector2 Uv;
        public Vector2 Uv2;
        public Color Color;

        public static ClipVert Lerp(ClipVert a, ClipVert b, float t) => new ClipVert
        {
            PosLocal = Vector3.Lerp(a.PosLocal, b.PosLocal, t),
            PosWorld = Vector3.Lerp(a.PosWorld, b.PosWorld, t),
            Normal = Vector3.Slerp(a.Normal, b.Normal, t).normalized,
            Tangent = Vector4.Lerp(a.Tangent, b.Tangent, t),
            Uv = Vector2.Lerp(a.Uv, b.Uv, t),
            Uv2 = Vector2.Lerp(a.Uv2, b.Uv2, t),
            Color = Color.Lerp(a.Color, b.Color, t)
        };
    }

    private static bool TriBoundsIntersects(Vector3 a, Vector3 b, Vector3 c, Bounds box)
    {
        Vector3 tMin = Vector3.Min(a, Vector3.Min(b, c));
        Vector3 tMax = Vector3.Max(a, Vector3.Max(b, c));
        Vector3 bMin = box.min;
        Vector3 bMax = box.max;
        return tMax.x >= bMin.x && tMin.x <= bMax.x &&
               tMax.y >= bMin.y && tMin.y <= bMax.y &&
               tMax.z >= bMin.z && tMin.z <= bMax.z;
    }

    /// <summary>
    /// Exact 6-plane AABB subtraction on a polygon: returns the sub-polygons strictly OUTSIDE box,
    /// discarding only the exact slice inside box (handles arbitrarily large FBX wall/counter triangles!).
    /// </summary>
    private static void SubtractBoxFromPolygon(List<ClipVert> poly, Bounds box, List<List<ClipVert>> keptPolys)
    {
        Vector3 bMin = box.min;
        Vector3 bMax = box.max;
        // 6 clipping planes pointing OUTWARD from the box
        (int axis, float val, float sign)[] planes =
        {
            (0, bMin.x, -1f), // outside is x <= bMin.x
            (0, bMax.x, +1f), // outside is x >= bMax.x
            (1, bMin.y, -1f), // outside is y <= bMin.y
            (1, bMax.y, +1f), // outside is y >= bMax.y
            (2, bMin.z, -1f), // outside is z <= bMin.z
            (2, bMax.z, +1f), // outside is z >= bMax.z
        };

        List<ClipVert> remaining = poly;
        for (int p = 0; p < planes.Length; p++)
        {
            if (remaining.Count < 3) return;
            var (axis, val, sign) = planes[p];
            var outside = new List<ClipVert>(remaining.Count + 2);
            var inside = new List<ClipVert>(remaining.Count + 2);

            for (int i = 0; i < remaining.Count; i++)
            {
                ClipVert cur = remaining[i];
                ClipVert nxt = remaining[(i + 1) % remaining.Count];
                float dCur = (cur.PosWorld[axis] - val) * sign; // >= 0 means OUTSIDE
                float dNxt = (nxt.PosWorld[axis] - val) * sign;
                bool curOut = dCur >= -1e-5f;
                bool nxtOut = dNxt >= -1e-5f;

                if (curOut) outside.Add(cur);
                else inside.Add(cur);

                if (curOut != nxtOut)
                {
                    float denom = dCur - dNxt;
                    float t = Mathf.Abs(denom) > 1e-7f ? Mathf.Clamp01(dCur / denom) : 0.5f;
                    ClipVert mid = ClipVert.Lerp(cur, nxt, t);
                    outside.Add(mid);
                    inside.Add(mid);
                }
            }

            if (outside.Count >= 3)
                keptPolys.Add(outside);
            remaining = inside;
        }
        // Any piece still in `remaining` is strictly inside all 6 planes -> discarded!
    }

    /// <summary>
    /// Clones a zone mesh, performs exact 6-plane AABB subtraction for carveBoxes (matching NormalFilter),
    /// and optionally reassigns triangles matching splitRules to new submesh materials.
    /// Never modifies binary .fbx files; saves clean Mesh .asset in meshFolder.
    /// </summary>
    public static void ProcessZoneMesh(
        GameObject zoneGo,
        string meshFolder,
        List<MeshCarveBox> carveBoxes,
        List<MeshMaterialSplitRule> splitRules)
    {
        if (zoneGo == null) return;
        bool hasCarve = carveBoxes != null && carveBoxes.Count > 0;
        bool hasSplit = splitRules != null && splitRules.Count > 0;
        if (!hasCarve && !hasSplit) return;

        var mf = zoneGo.GetComponent<MeshFilter>();
        var mr = zoneGo.GetComponent<MeshRenderer>();
        if (mf == null || mr == null || mf.sharedMesh == null) return;

        Mesh src = mf.sharedMesh;
        Vector3[] srcVerts = src.vertices;
        Vector3[] srcNorms = src.normals != null && src.normals.Length == srcVerts.Length ? src.normals : new Vector3[srcVerts.Length];
        Vector4[] srcTans = src.tangents != null && src.tangents.Length == srcVerts.Length ? src.tangents : null;
        Vector2[] srcUvs = src.uv != null && src.uv.Length == srcVerts.Length ? src.uv : new Vector2[srcVerts.Length];
        Vector2[] srcUv2s = src.uv2 != null && src.uv2.Length == srcVerts.Length ? src.uv2 : null;
        Color[] srcCols = src.colors != null && src.colors.Length == srcVerts.Length ? src.colors : null;
        Matrix4x4 l2w = zoneGo.transform.localToWorldMatrix;

        var outVerts = new List<Vector3>(srcVerts);
        var outNorms = new List<Vector3>(srcNorms);
        var outTans = srcTans != null ? new List<Vector4>(srcTans) : null;
        var outUvs = new List<Vector2>(srcUvs);
        var outUv2s = srcUv2s != null ? new List<Vector2>(srcUv2s) : null;
        var outCols = srcCols != null ? new List<Color>(srcCols) : null;

        ClipVert MakeClipVert(int idx) => new ClipVert
        {
            PosLocal = srcVerts[idx],
            PosWorld = l2w.MultiplyPoint3x4(srcVerts[idx]),
            Normal = srcNorms[idx],
            Tangent = srcTans != null ? srcTans[idx] : new Vector4(1, 0, 0, 1),
            Uv = srcUvs[idx],
            Uv2 = srcUv2s != null ? srcUv2s[idx] : Vector2.zero,
            Color = srcCols != null ? srcCols[idx] : Color.white
        };

        int AddClipVert(ClipVert cv)
        {
            int idx = outVerts.Count;
            outVerts.Add(cv.PosLocal);
            outNorms.Add(cv.Normal);
            outTans?.Add(cv.Tangent);
            outUvs.Add(cv.Uv);
            outUv2s?.Add(cv.Uv2);
            outCols?.Add(cv.Color);
            return idx;
        }

        var origMats = mr.sharedMaterials;
        var outMats = new List<Material>(origMats);
        var outSubTris = new List<List<int>>();
        for (int s = 0; s < src.subMeshCount; s++)
            outSubTris.Add(new List<int>());

        var splitSubIndex = new Dictionary<Material, int>();
        int carvedCount = 0;
        int movedCount = 0;

        for (int s = 0; s < src.subMeshCount; s++)
        {
            int[] tris = src.GetTriangles(s);
            string srcMatName = (s < origMats.Length && origMats[s] != null) ? origMats[s].name : "";

            for (int i = 0; i < tris.Length; i += 3)
            {
                int i0 = tris[i], i1 = tris[i + 1], i2 = tris[i + 2];
                Vector3 w0 = l2w.MultiplyPoint3x4(srcVerts[i0]);
                Vector3 w1 = l2w.MultiplyPoint3x4(srcVerts[i1]);
                Vector3 w2 = l2w.MultiplyPoint3x4(srcVerts[i2]);
                Vector3 nrm = Vector3.Cross(w1 - w0, w2 - w0).normalized;

                // 1. Check if triangle intersects any carve box (with matching NormalFilter & optional SourceMaterialContains)
                bool CarveBoxMatchesMat(MeshCarveBox box)
                {
                    if (box.SourceMaterialContains == null || box.SourceMaterialContains.Length == 0)
                        return true;
                    for (int k = 0; k < box.SourceMaterialContains.Length; k++)
                    {
                        if (srcMatName.IndexOf(box.SourceMaterialContains[k], StringComparison.OrdinalIgnoreCase) >= 0)
                            return true;
                    }
                    return false;
                }

                bool anyCarveHit = false;
                if (hasCarve)
                {
                    for (int b = 0; b < carveBoxes.Count; b++)
                    {
                        if (CarveBoxMatchesMat(carveBoxes[b]) && MatchesNormal(nrm, carveBoxes[b].Filter) && TriBoundsIntersects(w0, w1, w2, carveBoxes[b].WorldBounds))
                        {
                            anyCarveHit = true;
                            break;
                        }
                    }
                }

                // Determine target submesh (for split rules)
                int ResolveTargetSub(Vector3 triCenter)
                {
                    if (!hasSplit) return s;
                    for (int r = 0; r < splitRules.Count; r++)
                    {
                        var rule = splitRules[r];
                        if (rule.TargetMaterial == null) continue;
                        if (!rule.WorldBounds.Contains(triCenter) || !MatchesNormal(nrm, rule.Filter)) continue;
                        if (rule.SourceMaterialContains != null && rule.SourceMaterialContains.Length > 0)
                        {
                            bool matMatch = false;
                            for (int k = 0; k < rule.SourceMaterialContains.Length; k++)
                            {
                                if (srcMatName.IndexOf(rule.SourceMaterialContains[k], StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    matMatch = true;
                                    break;
                                }
                            }
                            if (!matMatch) continue;
                        }

                        if (!splitSubIndex.TryGetValue(rule.TargetMaterial, out int newIdx))
                        {
                            newIdx = outMats.Count;
                            outMats.Add(rule.TargetMaterial);
                            outSubTris.Add(new List<int>());
                            splitSubIndex[rule.TargetMaterial] = newIdx;
                        }
                        movedCount++;
                        return newIdx;
                    }
                    return s;
                }

                if (!anyCarveHit)
                {
                    int targetSub = ResolveTargetSub((w0 + w1 + w2) / 3f);
                    outSubTris[targetSub].Add(i0);
                    outSubTris[targetSub].Add(i1);
                    outSubTris[targetSub].Add(i2);
                    continue;
                }

                // Exact CSG-style subtraction against all matching carve boxes
                carvedCount++;
                var activePolys = new List<List<ClipVert>> { new List<ClipVert> { MakeClipVert(i0), MakeClipVert(i1), MakeClipVert(i2) } };
                for (int b = 0; b < carveBoxes.Count; b++)
                {
                    if (!CarveBoxMatchesMat(carveBoxes[b]) || !MatchesNormal(nrm, carveBoxes[b].Filter)) continue;
                    var nextPolys = new List<List<ClipVert>>();
                    for (int p = 0; p < activePolys.Count; p++)
                        SubtractBoxFromPolygon(activePolys[p], carveBoxes[b].WorldBounds, nextPolys);
                    activePolys = nextPolys;
                    if (activePolys.Count == 0) break;
                }

                // Fan-triangulate surviving exterior pieces
                for (int p = 0; p < activePolys.Count; p++)
                {
                    var poly = activePolys[p];
                    if (poly.Count < 3) continue;
                    int baseIdx = AddClipVert(poly[0]);
                    for (int k = 1; k < poly.Count - 1; k++)
                    {
                        // Skip degenerate slivers
                        Vector3 e1 = poly[k].PosWorld - poly[0].PosWorld;
                        Vector3 e2 = poly[k + 1].PosWorld - poly[0].PosWorld;
                        if (Vector3.Cross(e1, e2).sqrMagnitude < 1e-8f) continue;

                        int k1 = AddClipVert(poly[k]);
                        int k2 = AddClipVert(poly[k + 1]);
                        Vector3 cPos = (poly[0].PosWorld + poly[k].PosWorld + poly[k + 1].PosWorld) / 3f;
                        int targetSub = ResolveTargetSub(cPos);
                        outSubTris[targetSub].Add(baseIdx);
                        outSubTris[targetSub].Add(k1);
                        outSubTris[targetSub].Add(k2);
                    }
                }
            }
        }

        if (carvedCount == 0 && movedCount == 0)
            return;

        EnsureDir(meshFolder);
        string meshPath = $"{meshFolder}/{zoneGo.name}_Patched.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        Mesh dst = existing != null ? existing : new Mesh();
        dst.Clear();
        dst.name = zoneGo.name + "_Patched";
        if (outVerts.Count > 65000)
            dst.indexFormat = IndexFormat.UInt32;
        dst.SetVertices(outVerts);
        dst.SetNormals(outNorms);
        if (outTans != null) dst.SetTangents(outTans);
        dst.SetUVs(0, outUvs);
        if (outUv2s != null) dst.SetUVs(1, outUv2s);
        if (outCols != null) dst.SetColors(outCols);

        dst.subMeshCount = outSubTris.Count;
        for (int s = 0; s < outSubTris.Count; s++)
            dst.SetTriangles(outSubTris[s], s, false);
        dst.RecalculateBounds();

        if (existing == null)
            AssetDatabase.CreateAsset(dst, meshPath);
        else
            EditorUtility.SetDirty(dst);

        mf.sharedMesh = dst;
        mr.sharedMaterials = outMats.ToArray();

        var mc = zoneGo.GetComponent<MeshCollider>();
        if (mc != null)
            mc.sharedMesh = dst;

        Debug.Log($"[GFX] Patched zone mesh '{zoneGo.name}': carvedTris={carvedCount}, remappedTris={movedCount}, totalVerts={outVerts.Count}");
    }

    private static bool MatchesNormal(Vector3 n, NormalFilter filter)
    {
        switch (filter)
        {
            case NormalFilter.OnlyXWall: return Mathf.Abs(n.x) > 0.65f;
            case NormalFilter.OnlyZWall: return Mathf.Abs(n.z) > 0.65f;
            case NormalFilter.NonFloor: return Mathf.Abs(n.y) < 0.70f;
            default: return true;
        }
    }

    // ------------------------- COMMON HELPERS -------------------------
    public static void EnsureDir(string assetFolder)
    {
        if (string.IsNullOrEmpty(assetFolder) || AssetDatabase.IsValidFolder(assetFolder)) return;
        string parent = Path.GetDirectoryName(assetFolder).Replace("\\", "/");
        string name = Path.GetFileName(assetFolder);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureDir(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    public static string NormalizeAssetPath(string combined)
    {
        string norm = Path.GetFullPath(combined).Replace("\\", "/");
        string proj = Path.GetFullPath(Application.dataPath + "/..").Replace("\\", "/");
        if (norm.StartsWith(proj + "/", StringComparison.OrdinalIgnoreCase))
            return norm.Substring(proj.Length + 1);
        return combined.Replace("\\", "/");
    }

    public static float PF(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
    public static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;
}
