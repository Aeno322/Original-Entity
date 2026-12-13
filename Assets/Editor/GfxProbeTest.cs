using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class GfxProbeTest
{
    private static double _started;
    private static int _stage;
    private static Camera _cam;
    private static GameObject _lightGo;

    public static void Run()
    {
        Debug.Log("GFX device=" + SystemInfo.graphicsDeviceType + " name=" + SystemInfo.graphicsDeviceName
            + " api=" + SystemInfo.graphicsDeviceVersion + " shaderLevel=" + SystemInfo.graphicsShaderLevel
            + " maxTex=" + SystemInfo.maxTextureSize);

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject camGo = new GameObject("Cam");
        _cam = camGo.AddComponent<Camera>();
        camGo.transform.position = new Vector3(0f, 1.2f, -3f);
        camGo.transform.rotation = Quaternion.identity;
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = Color.black;

        // Lit floor + cube against the wall
        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.transform.position = new Vector3(0f, 0f, 4f);
        plane.transform.localScale = new Vector3(2f, 1f, 2f);
        Material lit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        lit.color = Color.white;
        plane.GetComponent<Renderer>().sharedMaterial = lit;

        // Unlit magenta panel straight ahead
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.transform.position = new Vector3(0f, 1.2f, 2f);
        quad.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        quad.transform.localScale = new Vector3(1.5f, 1.5f, 1f);
        Material unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        unlit.color = new Color(1f, 0f, 1f, 1f);
        unlit.SetColor("_BaseColor", new Color(1f, 0f, 1f, 1f));
        quad.GetComponent<Renderer>().sharedMaterial = unlit;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.skybox = null;

        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _started;
        if (elapsed < 2.0) return;
        if (_stage == 0)
        {
            _stage = 1;
            var px = Capture();
            Debug.Log("GFX capture0 avg=" + px.Item1.ToString("F4") + " magenta=" + px.Item2.ToString("F3") + " white=" + px.Item3.ToString("F3"));
        }
        else if (_stage == 1)
        {
            _stage = 2;
            _lightGo = new GameObject("Point300");
            _lightGo.transform.position = new Vector3(0f, 2.5f, 3f);
            Light l = _lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 300f;
            l.range = 15f;
            l.shadows = LightShadows.None;
            Debug.Log("GFX light added");
        }
        else if (_stage == 2)
        {
            _stage = 3;
            var px = Capture();
            Debug.Log("GFX capture1 avg=" + px.Item1.ToString("F4") + " magenta=" + px.Item2.ToString("F3") + " white=" + px.Item3.ToString("F3"));
        }
        else
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static (float, float, float) Capture()
    {
        const int w = 160, h = 90;
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousTarget = _cam.targetTexture;
        _cam.targetTexture = rt;
        _cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        _cam.targetTexture = previousTarget;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] p = tex.GetPixels32();
        float sum = 0f; float mag = 0f; float white = 0f;
        for (int i = 0; i < p.Length; i++)
        {
            float v = (p[i].r + p[i].g + p[i].b) / (3f * 255f);
            sum += v;
            if (i == (h / 2) * w + w / 2) mag = p[i].r / 255f;
            white += p[i].g / 255f;
        }
        Object.DestroyImmediate(tex);
        return (sum / p.Length, mag, white / p.Length);
    }
}
