using System.Text;
using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0LightingDiagnostic
{
    private static double _started;
    private static int _stage;
    private static readonly StringBuilder Log = new StringBuilder();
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
        if (elapsed < 3.0 || _stage > 6) return;

        float step = 1.0f;
        int wanted = (int)((elapsed - 3.0) / step);
        if (wanted <= _stage) return;
        _stage = wanted;

        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        switch (_stage)
        {
            case 1:
                Log.AppendLine("baseline=" + Capture(camera).ToString("F4"));
                break;
            case 2:
                _testLight = MakeLight(camera, LightType.Point, 8f, 12f, 0f);
                break;
            case 3:
                Log.AppendLine("point8=" + Capture(camera).ToString("F4"));
                Object.DestroyImmediate(_testLight);
                _testLight = MakeLight(camera, LightType.Spot, 8f, 14f, 55f);
                break;
            case 4:
                Log.AppendLine("spot8=" + Capture(camera).ToString("F4"));
                _testLight.GetComponent<Light>().intensity = 80f;
                break;
            case 5:
                Log.AppendLine("spot80=" + Capture(camera).ToString("F4"));
                _testLight.GetComponent<Light>().intensity = 800f;
                break;
            case 6:
                Log.AppendLine("spot800=" + Capture(camera).ToString("F4"));
                Object.DestroyImmediate(_testLight);
                Debug.Log("LDIAG\n" + Log);
                EditorApplication.isPlaying = false;
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
                break;
        }
    }

    private static GameObject MakeLight(Camera camera, LightType type, float intensity, float range, float angle)
    {
        GameObject go = new GameObject("TestLight");
        go.transform.SetPositionAndRotation(camera.transform.position + camera.transform.forward * 0.3f,
            camera.transform.rotation);
        Light light = go.AddComponent<Light>();
        light.type = type;
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = angle > 0 ? angle : 60f;
        light.color = Color.white;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;
        return go;
    }

    private static float Capture(Camera camera)
    {
        if (camera == null) return -1f;
        const int size = 128;
        RenderTexture rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousTarget = camera.targetTexture;
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        camera.targetTexture = previousTarget;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] pixels = tex.GetPixels32();
        float sum = 0f; int count = 0;
        for (int y = size / 4; y < size * 3 / 4; y++)
            for (int x = size / 4; x < size * 3 / 4; x++)
            {
                Color32 c = pixels[y * size + x];
                sum += (c.r + c.g + c.b) / (3f * 255f);
                count++;
            }
        Object.DestroyImmediate(tex);
        return count > 0 ? sum / count : -1f;
    }
}
