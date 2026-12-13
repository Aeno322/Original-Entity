using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class Level0CubeLightDiagnostic
{
    private static double _started;
    private static int _stage;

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

        if (_stage == 1)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = camera.transform.position + camera.transform.forward * 2.2f;
            cube.transform.localScale = Vector3.one * 0.6f;
            Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = Color.white;
            cube.GetComponent<Renderer>().sharedMaterial = mat;

            GameObject go = new GameObject("CubeLight");
            go.transform.position = camera.transform.position + camera.transform.forward * 1.2f + Vector3.up * 0.4f;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 100f;
            l.range = 10f;
            l.shadows = LightShadows.None;
            Save(camera, "/tmp/opencode/cube_added.png");
            Debug.Log("CUBE added cube+light");
        }
        else if (_stage == 2)
        {
            Save(camera, "/tmp/opencode/cube_next.png");
            GameObject dirGo = new GameObject("DirLight");
            Light l = dirGo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.5f;
            l.shadows = LightShadows.None;
            dirGo.transform.rotation = Quaternion.LookRotation(-camera.transform.forward);
            Save(camera, "/tmp/opencode/cube_dir.png");
            Debug.Log("CUBE dir added");
        }
        else if (_stage == 3)
        {
            Save(camera, "/tmp/opencode/cube_dir_next.png");
            Debug.Log("CUBE done");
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
        Debug.Log("CUBE saved " + path);
    }
}
