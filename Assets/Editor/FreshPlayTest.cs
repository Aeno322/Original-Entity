using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class FreshPlayTest
{
    private static double _started;
    private static int _stage;
    private static Camera _cam;

    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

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

        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.transform.position = new Vector3(0f, 0.5f, 3f);
        cube.GetComponent<Renderer>().sharedMaterial = mat;

        GameObject lightGo = new GameObject("Point");
        lightGo.transform.position = new Vector3(0f, 2.5f, 3f);
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.intensity = 200f;
        light.range = 15f;
        light.color = Color.white;
        light.shadows = LightShadows.None;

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
            Debug.Log("FPLAY average=" + Capture().ToString("F4") +
                      " pipeline=" + (GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "none") +
                      " quality=" + QualitySettings.GetQualityLevel() + "/" + QualitySettings.names.Length +
                      " name=" + QualitySettings.names[QualitySettings.GetQualityLevel()]);
        }
        else if (_stage == 1)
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
