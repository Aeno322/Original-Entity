using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AdministrativeSectionPreview
{
    const string ScenePath = "Assets/Scenes/Administrative_Section.unity";
    const string OutDir = "/tmp/opencode/admin_preview";

    [MenuItem("Tools/Administrative Section/Render Preview")]
    public static void Render()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.OpenScene(ScenePath);

        // Top-down floor plan
        RenderView("01_top_plan", new Vector3(10.5f, 42f, 12.2f), Quaternion.Euler(90f, 0f, 0f), true, 15.5f, 70f);

        // Entrance / reception
        RenderView("02_entrance", new Vector3(4.79f, 1.65f, 0.6f), Quaternion.Euler(0f, 0f, 0f), false, 0f, 68f);
        RenderView("03_reception", new Vector3(2.0f, 1.65f, 2.0f), Quaternion.Euler(0f, -28f, 0f), false, 0f, 70f);

        // Main corridor looking east
        RenderView("04_main_corridor", new Vector3(5.4f, 1.65f, 9.1f), Quaternion.Euler(0f, 90f, 0f), false, 0f, 72f);

        // General administration
        RenderView("05_general_admin", new Vector3(1.0f, 1.65f, 11.2f), Quaternion.Euler(0f, 25f, 0f), false, 0f, 72f);

        // Secondary corridor looking north
        RenderView("06_secondary_corridor", new Vector3(15.72f, 1.65f, 10.9f), Quaternion.Euler(0f, 0f, 0f), false, 0f, 72f);

        // Director office
        RenderView("07_director", new Vector3(15.9f, 1.65f, 19.4f), Quaternion.Euler(0f, -155f, 0f), false, 0f, 72f);

        // Archive room
        RenderView("08_archive", new Vector3(13.6f, 1.65f, 3.0f), Quaternion.Euler(0f, 145f, 0f), false, 0f, 72f);
    }

    static void RenderView(string name, Vector3 pos, Quaternion rot, bool ortho, float orthoSize, float fov)
    {
        var camGo = new GameObject("_PreviewCamera_" + name);
        var cam = camGo.AddComponent<Camera>();
        cam.transform.position = pos;
        cam.transform.rotation = rot;
        cam.orthographic = ortho;
        if (ortho) cam.orthographicSize = orthoSize;
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 120f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.07f);
        cam.allowHDR = false;
        cam.allowMSAA = true;

        var rt = new RenderTexture(1280, 960, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.Create();
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;

        var bytes = tex.EncodeToPNG();
        File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), bytes);

        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(camGo);
    }
}
