using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0LightTimingDiagnostic
{
    private static double _started;
    private static int _stage;
    private static bool _editLightCreated;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Nivel0_Administracion.unity");
        // Add the light before entering play mode, so it is a scene-authored light.
        GameObject go = new GameObject("EditTimePoint");
        go.transform.position = new Vector3(2.0f, 2.2f, 14.2f);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.intensity = 150f;
        l.range = 16f;
        l.shadows = LightShadows.None;
        l.color = Color.white;
        _editLightCreated = true;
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
        if (_stage == 1)
        {
            Debug.Log("LTIME editLight=" + _editLightCreated);
            Save(camera, "/tmp/opencode/time_editscene.png");
        }
        else if (_stage == 2)
        {
            GameObject go = new GameObject("RuntimePoint");
            go.transform.position = new Vector3(2.0f, 2.2f, 11.5f);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 150f;
            l.range = 16f;
            l.shadows = LightShadows.None;
            Save(camera, "/tmp/opencode/time_runtime_immediate.png");
            Debug.Log("LTIME runtime light added");
        }
        else if (_stage == 3)
        {
            Save(camera, "/tmp/opencode/time_runtime_next.png");
        }
        else if (_stage == 4)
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
        Debug.Log("LTIME saved " + path);
    }
}
