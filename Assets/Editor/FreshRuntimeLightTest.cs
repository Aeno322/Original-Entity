using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class FreshRuntimeLightTest
{
    private static double _started;
    private static int _stage;
    private static Camera _cam;
    private static GameObject _lightGo;

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject camGo = new GameObject("Cam");
        _cam = camGo.AddComponent<Camera>();
        camGo.transform.position = new Vector3(0f, 1.2f, -3f);
        camGo.transform.rotation = Quaternion.identity;
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = Color.black;

        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.transform.position = new Vector3(0f, 0f, 4f);
        plane.transform.localScale = new Vector3(2f, 1f, 2f);
        Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.color = Color.white;
        plane.GetComponent<Renderer>().sharedMaterial = mat;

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
            Debug.Log("FRT before=" + Capture().ToString("F4"));
            _lightGo = new GameObject("RuntimePoint");
            _lightGo.transform.position = new Vector3(0f, 2.5f, 3f);
            Light l = _lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 300f;
            l.range = 15f;
            l.shadows = LightShadows.None;
            Debug.Log("FRT light created");
        }
        else if (_stage == 1)
        {
            _stage = 2;
            Debug.Log("FRT after1=" + Capture().ToString("F4"));
        }
        else if (_stage == 2)
        {
            _stage = 3;
            Debug.Log("FRT after2=" + Capture().ToString("F4"));
        }
        else if (_stage == 3)
        {
            _cam.enabled = false;
            _stage = 4;
            Debug.Log("FRT camdisabled=" + Capture().ToString("F4"));
        }
        else if (_stage == 4)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static float Capture()
    {
        const int w = 128, h = 72;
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
        Color32[] px = tex.GetPixels32();
        float sum = 0f;
        for (int i = 0; i < px.Length; i++) sum += (px[i].r + px[i].g + px[i].b) / (3f * 255f);
        Object.DestroyImmediate(tex);
        return sum / px.Length;
    }
}
