using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AdminDebugRender
{
    public static void Render()
    {
        Directory.CreateDirectory("/tmp/opencode/admin_debug");
        EditorSceneManager.OpenScene("Assets/Scenes/Administrative_Section.unity");
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        var mat = new Material(shader);
        mat.SetColor("_BaseColor", new Color(0.1f, 0.9f, 0.2f, 1f));
        mat.SetFloat("_Cull", 0f);
        mat.renderQueue = 2000;

        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.name.StartsWith("W0"))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.name.StartsWith("F0"))
            {
                var fmat = new Material(shader);
                fmat.SetColor("_BaseColor", new Color(0.25f, 0.25f, 0.3f, 1f));
                r.sharedMaterial = fmat;
            }
        }

        RenderView("debug_top", new Vector3(10.5f, 42f, 12.2f), Quaternion.Euler(90f, 0f, 0f), true, 15.5f, 70f);
        RenderView("debug_entrance", new Vector3(4.79f, 1.65f, 0.6f), Quaternion.Euler(0f, 0f, 0f), false, 0f, 68f);
        RenderView("debug_reception", new Vector3(2.0f, 1.65f, 2.0f), Quaternion.Euler(0f, -28f, 0f), false, 0f, 70f);
        RenderView("debug_corridor", new Vector3(5.4f, 1.65f, 9.1f), Quaternion.Euler(0f, 90f, 0f), false, 0f, 72f);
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
        cam.backgroundColor = new Color(0.12f, 0.1f, 0.18f);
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

        File.WriteAllBytes(Path.Combine("/tmp/opencode/admin_debug", name + ".png"), tex.EncodeToPNG());
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
    }
}
