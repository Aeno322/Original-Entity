using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Bodycam.EditorTools;
using Bodycam.Gameplay;
using OriginalEntity.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Batch entrypoint for Phase 4 (dev-grafico):
/// Rebuilds all 4 scenes in one Unity invocation and runs a read-only geometric/graphics self-check
/// without touching Docs/Swarm_Capturas/antes/.
/// Usage: -executeMethod OriginalEntityBatchRebuild.RebuildAllAndVerify
/// </summary>
public static class OriginalEntityBatchRebuild
{
    private const string SelfCheckReportPath = "/Users/arielcortes/.gemini/antigravity/brain/135fbabb-d2e8-4b60-ab81-fdcca9489c9a/scratch/dev_grafico_selfcheck.txt";

    [MenuItem("Tools/Original Entity/Rebuild All 4 Scenes & Self-Check")]
    public static void RebuildAllAndVerify()
    {
        try
        {
            Debug.Log("[BATCH] === Phase 4 Full Rebuild Start ===");
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Rebuild BodycamTest (also validates Player.prefab)
            BodycamPlayerSetup.CreateValidationSceneMenu();
            // 2. Rebuild Gameplay_Test
            GameplayFrameworkSetup.BuildGameplayLab();
            // 3. Rebuild Level 0 (Administration)
            Level0AdminMapBuilder.BuildLevel0();
            // 4. Rebuild Level -1 (Laboratories)
            LevelMinus1LabMapBuilder.BuildLevelMinus1();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 5. Run read-only self-check across all 4 scenes
            RunSelfCheck();
            Debug.Log("[BATCH] === Phase 4 Full Rebuild & Self-Check Complete ===");
        }
        catch (Exception ex)
        {
            Debug.LogError("[BATCH] RebuildAllAndVerify FAILED: " + ex);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw;
        }
    }

    public static void RebuildMainLevelsOnly()
    {
        try
        {
            Debug.Log("[BATCH] === Rebuilding Main Levels Only (Level 0 & Level -1) ===");
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Level0AdminMapBuilder.BuildLevel0();
            LevelMinus1LabMapBuilder.BuildLevelMinus1();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            RunSelfCheck();
            Debug.Log("[BATCH] === Main Levels Rebuild Complete ===");
        }
        catch (Exception ex)
        {
            Debug.LogError("[BATCH] RebuildMainLevelsOnly FAILED: " + ex);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw;
        }
    }

    public static void RunSelfCheck()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SelfCheckReportPath));
        var sb = new StringBuilder(32 * 1024);
        sb.AppendLine("=== DEV-GRAFICO PHASE 4 SELF-CHECK ===");

        string[] scenes =
        {
            "Assets/Scenes/Nivel0_Administracion.unity",
            "Assets/Scenes/Nivel-1_Laboratorios.unity",
            "Assets/Scenes/Gameplay_Test.unity",
            "Assets/Scenes/BodycamTest.unity"
        };

        int totalDoorIssues = 0;

        foreach (string scenePath in scenes)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            string sName = Path.GetFileNameWithoutExtension(scenePath);
            sb.AppendLine($"\n--- SCENE: {sName} ---");

            // Check VolumeProfiles
            var volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
            foreach (var v in volumes)
            {
                var p = v.sharedProfile;
                int nullComps = p != null ? p.components.Count(c => c == null) : -1;
                int validComps = p != null ? p.components.Count(c => c != null) : 0;
                sb.AppendLine($"  Volume '{v.name}': profile={(p != null ? p.name : "NULL")} validComps={validComps} nullComps={nullComps}");
            }

            // Check ReflectionProbes
            var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            int bakedProbes = probes.Count(p => p.customBakedTexture != null || p.bakedTexture != null);
            sb.AppendLine($"  ReflectionProbes: total={probes.Length}, bakedCubemaps={bakedProbes}");

            // Check Materials with _MetallicGlossMap (Roughness packed)
            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            var uniqueMats = new HashSet<Material>();
            int defaultUrpCount = 0;
            foreach (var r in renderers)
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    uniqueMats.Add(m);
                    if (m.name == "Lit") defaultUrpCount++;
                }
            }
            int withMaskMap = uniqueMats.Count(m => m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null);
            int withNormalMap = uniqueMats.Count(m => m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null);
            sb.AppendLine($"  Materials: unique={uniqueMats.Count}, withMaskMap(Roughness)={withMaskMap}, withNormalMap={withNormalMap}, defaultLitRenderers={defaultUrpCount}");

            // Check Lights & Particles
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            int shadowLights = lights.Count(l => l.shadows != LightShadows.None);
            int spotLights = lights.Count(l => l.type == LightType.Spot);
            sb.AppendLine($"  Lights: total={lights.Length}, spot={spotLights}, shadowCasters={shadowLights}, fog={RenderSettings.fog}(dens={RenderSettings.fogDensity:F3})");

            // Check InteractableDoors
            var doors = UnityEngine.Object.FindObjectsByType<InteractableDoor>(FindObjectsSortMode.None)
                .OrderBy(d => d.name, StringComparer.Ordinal).ToArray();
            var hingeDoors = UnityEngine.Object.FindObjectsByType<HingeDoor>(FindObjectsSortMode.None);
            sb.AppendLine($"  Doors: InteractableDoor={doors.Length}, HingeDoor={hingeDoors.Length}");

            // Disable player colliders during sweep
            var player = GameObject.Find("Player");
            var playerCols = player != null ? player.GetComponentsInChildren<Collider>(true) : Array.Empty<Collider>();
            foreach (var c in playerCols) c.enabled = false;

            foreach (var d in doors)
            {
                var so = new SerializedObject(d);
                float openAngle = so.FindProperty("openAngle").floatValue;
                float swingDir = so.FindProperty("swingDirection").floatValue;
                float initAngle = so.FindProperty("initialAngle").floatValue;
                bool locked = so.FindProperty("isLocked").boolValue;
                Quaternion origRot = d.transform.localRotation;
                Quaternion closedRot = origRot * Quaternion.Inverse(Quaternion.Euler(0f, initAngle, 0f));

                var doorCols = d.GetComponentsInChildren<Collider>(true);
                BoxCollider box = doorCols.OfType<BoxCollider>().FirstOrDefault();

                // Closed bounds & opening center
                d.transform.localRotation = closedRot;
                Physics.SyncTransforms();

                Bounds wb = new Bounds(d.transform.position, Vector3.zero);
                bool initB = false;
                foreach (var r in d.GetComponentsInChildren<Renderer>(true))
                {
                    if (!initB) { wb = r.bounds; initB = true; }
                    else wb.Encapsulate(r.bounds);
                }
                Vector3 leafDir = (wb.center - d.transform.position); leafDir.y = 0f;
                leafDir = leafDir.sqrMagnitude > 0.0001f ? leafDir.normalized : -d.transform.right;
                Vector3 openCenter = new Vector3(wb.center.x, d.transform.position.y, wb.center.z);
                Vector3 swingNorm = (Quaternion.Euler(0f, 90f * swingDir, 0f) * leafDir); swingNorm.y = 0f; swingNorm.Normalize();

                // Sweep arc
                float firstHit = -1f;
                var hitsSet = new HashSet<string>();
                if (box != null)
                {
                    Transform bTr = box.transform;
                    Vector3 lossy = bTr.lossyScale;
                    float wx = Mathf.Abs(box.size.x * lossy.x);
                    float wy = Mathf.Abs(box.size.y * lossy.y);
                    float wz = Mathf.Abs(box.size.z * lossy.z);
                    bool alongX = wx >= wz;
                    float trimH = 0.15f, trimT = 0.02f, trimY = 0.06f;
                    Vector3 testSz = new Vector3(
                        alongX ? Mathf.Max(0.05f, wx - trimH - trimT) : Mathf.Max(0.02f, wx - 0.03f),
                        Mathf.Max(0.10f, wy - trimY * 2f),
                        !alongX ? Mathf.Max(0.05f, wz - trimH - trimT) : Mathf.Max(0.02f, wz - 0.03f));
                    float sign = alongX ? Mathf.Sign(box.center.x == 0f ? -1f : box.center.x) : Mathf.Sign(box.center.z == 0f ? -1f : box.center.z);
                    Vector3 loff = Vector3.zero;
                    if (alongX) loff.x = sign * ((trimH - trimT) * 0.5f) / Mathf.Max(0.001f, Mathf.Abs(lossy.x));
                    else loff.z = sign * ((trimH - trimT) * 0.5f) / Mathf.Max(0.001f, Mathf.Abs(lossy.z));

                    for (float a = 15f; a <= openAngle + 0.1f; a += 5f)
                    {
                        float ang = Mathf.Min(a, openAngle);
                        d.transform.localRotation = closedRot * Quaternion.Euler(0f, ang * swingDir, 0f);
                        Physics.SyncTransforms();
                        Vector3 wc = bTr.TransformPoint(box.center + loff);
                        foreach (var h in Physics.OverlapBox(wc, testSz * 0.5f, bTr.rotation, ~0, QueryTriggerInteraction.Ignore))
                        {
                            if (h == null || h.transform.IsChildOf(d.transform) || h.transform == d.transform) continue;
                            if (firstHit < 0f) firstHit = ang;
                            hitsSet.Add(h.name);
                        }
                    }
                }

                // Test standing passage open (-0.85..+0.85m along swingNorm)
                d.transform.localRotation = closedRot * Quaternion.Euler(0f, openAngle * swingDir, 0f);
                Physics.SyncTransforms();

                bool passStand = false;
                string blocker = "";
                float[] latOffsets = { 0f, 0.06f, -0.06f, 0.12f, -0.12f, 0.18f, -0.18f };
                foreach (float lat in latOffsets)
                {
                    bool ok = true;
                    string blk = "";
                    for (float t = -0.85f; t <= 0.86f; t += 0.15f)
                    {
                        Vector3 p = openCenter + swingNorm * t + leafDir * lat;
                        Vector3 p0 = p + Vector3.up * 0.34f;
                        Vector3 p1 = p + Vector3.up * (1.80f - 0.32f);
                        foreach (var c in Physics.OverlapCapsule(p0, p1, 0.31f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            if (c == null) continue;
                            ok = false;
                            blk = c.name;
                            break;
                        }
                        if (!ok) break;
                    }
                    if (ok) { passStand = true; break; }
                    if (string.IsNullOrEmpty(blocker)) blocker = blk;
                }

                // Floor check on both sides
                bool floorSwing = Physics.Raycast(openCenter + swingNorm * 0.7f + Vector3.up * 0.5f, Vector3.down, 2.0f, ~0, QueryTriggerInteraction.Ignore);
                bool floorOpp = Physics.Raycast(openCenter - swingNorm * 0.7f + Vector3.up * 0.5f, Vector3.down, 2.0f, ~0, QueryTriggerInteraction.Ignore);

                d.transform.localRotation = origRot;
                Physics.SyncTransforms();

                if (firstHit >= 0f || !passStand || !floorSwing || !floorOpp || locked)
                {
                    totalDoorIssues++;
                    sb.AppendLine($"  [DOOR ISSUE] {d.name}: swingDir={swingDir:+0;-0} openAngle={openAngle:F0} locked={locked} firstHit={(firstHit < 0 ? "NONE" : firstHit + "deg")} hits=[{string.Join(",", hitsSet)}] passStand={passStand}(blk={blocker}) floorSwing={floorSwing} floorOpp={floorOpp}");
                }
            }

            foreach (var c in playerCols) c.enabled = true;

            // Measure average luminance at QA-flagged views using URP post-processed camera
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                MeasureSceneLuminance(sName, sb);
            }
        }

        sb.AppendLine($"\nTOTAL DOOR ISSUES ACROSS ALL SCENES: {totalDoorIssues}");
        File.WriteAllText(SelfCheckReportPath, sb.ToString());
        Debug.Log($"[SELFCHECK] Complete. Total door issues: {totalDoorIssues}. Report: {SelfCheckReportPath}");
    }

    private static void MeasureSceneLuminance(string sName, StringBuilder sb)
    {
        var shots = new List<(string label, Vector3 pos, Vector3 lookAt)>();
        if (sName == "Nivel0_Administracion")
        {
            shots.Add(("L0_Reception", new Vector3(13.0f, 1.62f, 12.0f), new Vector3(13.0f, 1.5f, 18.0f)));
            shots.Add(("L0_Bullpen", new Vector3(25.0f, 1.62f, 13.5f), new Vector3(31.0f, 1.3f, 13.5f)));
            shots.Add(("L0_AirlockVestibule", new Vector3(-2.4f, 1.62f, 12.8f), new Vector3(0.5f, 1.4f, 12.8f)));
        }
        else if (sName == "Nivel-1_Laboratorios")
        {
            shots.Add(("L1_StairsToL0", new Vector3(22.1f, 1.62f, 19.0f), new Vector3(22.1f, 3.2f, 23.5f)));
            shots.Add(("L1_CentralLab_DoubleDoor", new Vector3(20.6f, 1.62f, 10.5f), new Vector3(20.6f, 1.4f, 7.4f)));
            shots.Add(("L1_SecAirlock_SectorC", new Vector3(36.0f, 1.62f, 4.0f), new Vector3(41.5f, 1.4f, 4.0f)));
            shots.Add(("L1_HidingCloset", new Vector3(19.8f, 1.62f, 4.4f), new Vector3(18.3f, 1.2f, 2.55f)));
        }
        else if (sName == "Gameplay_Test")
        {
            shots.Add(("GP_MainHall_Spawn", new Vector3(0f, 1.62f, -12f), new Vector3(0f, 1.4f, 0f)));
            shots.Add(("GP_ArchiveRoom", new Vector3(-12f, 1.62f, 8f), new Vector3(-12f, 1.2f, 11.5f)));
            var exitPt = GameObject.Find("LAB_HidingCabinet")?.transform.Find("ExitPoint");
            if (exitPt != null)
                sb.AppendLine($"  LAB_HidingCabinet/ExitPoint worldPos={exitPt.position:F3}");
        }
        else if (sName == "BodycamTest")
        {
            shots.Add(("BC_Start", new Vector3(0f, 1.62f, 0f), new Vector3(2f, 1.2f, 8f)));
        }

        if (shots.Count == 0) return;

        var camGo = new GameObject("TempLumProbeCam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 68f;
        cam.allowHDR = true;
        var urpData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        urpData.renderPostProcessing = true;

        var rt = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(128, 128, TextureFormat.RGB24, false);
        cam.targetTexture = rt;

        foreach (var sh in shots)
        {
            camGo.transform.position = sh.pos;
            camGo.transform.LookAt(sh.lookAt);
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
            tex.Apply();
            var cols = tex.GetPixels();
            double sum = 0.0;
            for (int i = 0; i < cols.Length; i++)
                sum += 0.2126 * cols[i].r + 0.7152 * cols[i].g + 0.0722 * cols[i].b;
            double avg = sum / cols.Length;
            sb.AppendLine($"  Lum[{sh.label}] = {avg:F3}");
        }

        RenderTexture.active = null;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(camGo);
    }
}
