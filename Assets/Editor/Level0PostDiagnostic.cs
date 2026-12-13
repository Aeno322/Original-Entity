using System.Text;
using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Level0PostDiagnostic
{
    private static double _started;
    private static int _stage;
    private static readonly StringBuilder Log = new StringBuilder();

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Nivel0_Administracion.unity");
        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _started;
        if (elapsed < 3.0) return;
        int wanted = (int)((elapsed - 3.0) / 1.2);
        if (wanted <= _stage) return;
        _stage = wanted;

        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        var data = camera != null ? camera.GetUniversalAdditionalCameraData() : null;

        if (_stage == 1)
        {
            Log.AppendLine("camera=" + camera.name + " post=" + (data != null && data.renderPostProcessing) +
                           " stack=" + (data != null ? data.cameraStack.Count : -1) +
                           " clearFlags=" + camera.clearFlags + " bg=" + camera.backgroundColor);
            Log.AppendLine("ambientMode=" + RenderSettings.ambientMode + " ambient=" + RenderSettings.ambientLight +
                           " fog=" + RenderSettings.fog + " skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "none") +
                           " defaultExposure=" + RenderSettings.reflectionIntensity);
            Volume[] volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
            Log.AppendLine("volumes=" + volumes.Length);
            foreach (Volume v in volumes)
            {
                Log.AppendLine(" volume " + v.name + " global=" + v.isGlobal + " weight=" + v.weight +
                               " profile=" + (v.profile != null ? v.profile.name : "none") +
                               " components=" + (v.profile != null ? v.profile.components.Count : -1));
            }
            Save(camera, "/tmp/opencode/post_a.png");
        }
        else if (_stage == 2)
        {
            if (data != null) data.renderPostProcessing = false;
            foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None)) v.enabled = false;
            Save(camera, "/tmp/opencode/post_b.png");
            Log.AppendLine("post disabled");
        }
        else if (_stage == 3)
        {
            GameObject go = new GameObject("BigPoint");
            go.transform.position = camera.transform.position + camera.transform.forward * 1.0f;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 300f;
            l.range = 20f;
            l.shadows = LightShadows.None;
            l.color = Color.white;
            Save(camera, "/tmp/opencode/post_c.png");
            Log.AppendLine("big point added");
        }
        else if (_stage == 4)
        {
            Save(camera, "/tmp/opencode/post_d.png");
            Debug.Log("POST\n" + Log);
        }
        else if (_stage == 5)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static void Save(Camera camera, string path)
    {
        if (camera == null) return;
        const int w = 640, h = 360;
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousTarget = camera.targetTexture;
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        camera.targetTexture = previousTarget;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        Object.DestroyImmediate(tex);
        Debug.Log("POST saved " + path);
    }
}
