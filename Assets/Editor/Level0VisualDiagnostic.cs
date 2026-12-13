using System.Text;
using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0VisualDiagnostic
{
    private static double _started;
    private static int _stage;
    private static GameObject _testLight;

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
        if (elapsed < 3.0 || _stage > 2) return;
        int wanted = (int)((elapsed - 3.0) / 1.2);
        if (wanted <= _stage) return;
        _stage = wanted;

        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        if (_stage == 1)
        {
            Save(camera, "/tmp/opencode/l0_baseline.png");
            DumpView(camera);
            _testLight = MakeLight(camera);
        }
        else if (_stage == 2)
        {
            Save(camera, "/tmp/opencode/l0_lit.png");
            Object.DestroyImmediate(_testLight);
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static GameObject MakeLight(Camera camera)
    {
        GameObject go = new GameObject("TestLight");
        go.transform.SetPositionAndRotation(camera.transform.position + camera.transform.forward * 0.3f,
            camera.transform.rotation);
        Light light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.intensity = 80f;
        light.range = 30f;
        light.spotAngle = 70f;
        light.color = Color.white;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;
        return go;
    }

    private static void DumpView(Camera camera)
    {
        StringBuilder sb = new StringBuilder();
        Camera cam = camera;
        for (int gy = -2; gy <= 2; gy++)
        {
            for (int gx = -2; gx <= 2; gx++)
            {
                Ray ray = cam.ViewportPointToRay(new Vector3(0.5f + gx * 0.15f, 0.5f + gy * 0.15f, 0f));
                if (Physics.Raycast(ray, out RaycastHit hit, 60f))
                {
                    Renderer renderer = hit.collider.GetComponent<Renderer>();
                    Material m = renderer != null ? renderer.sharedMaterial : null;
                    sb.AppendLine("(" + gx + "," + gy + ") hit=" + hit.collider.name + " d=" + hit.distance.ToString("F1") +
                                  " mat=" + (m != null ? m.name : "none") +
                                  " shader=" + (m != null && m.shader != null ? m.shader.name : "none") +
                                  " layer=" + hit.collider.gameObject.layer);
                }
                else
                {
                    sb.AppendLine("(" + gx + "," + gy + ") no hit");
                }
            }
        }
        Debug.Log("VDIAG view\n" + sb);
    }

    private static void Save(Camera camera, string path)
    {
        if (camera == null) return;
        const int w = 512, h = 288;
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
        Debug.Log("VDIAG saved " + path);
    }
}
