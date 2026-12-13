using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class FreshLightTest
{
    public static void Run()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);

        GameObject camGo = new GameObject("Cam");
        Camera cam = camGo.AddComponent<Camera>();
        camGo.transform.position = new Vector3(0f, 1f, -3f);
        camGo.transform.rotation = Quaternion.identity;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;

        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.transform.position = new Vector3(0f, 0f, 4f);
        plane.transform.localScale = new Vector3(2f, 1f, 2f);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.color = Color.white;
        plane.GetComponent<Renderer>().sharedMaterial = mat;

        GameObject lightGo = new GameObject("Point");
        lightGo.transform.position = new Vector3(0f, 2.5f, 3f);
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.intensity = 20f;
        light.range = 15f;
        light.color = Color.white;
        light.shadows = LightShadows.None;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;

        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        Debug.Log("FLT pipeline=" + (urp != null ? urp.name : "none") +
                  " name=" + (urp != null ? urp.name : "?"));

        const int w = 128, h = 64;
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        Color32[] px = tex.GetPixels32();
        float sum = 0f;
        for (int i = 0; i < px.Length; i++) sum += (px[i].r + px[i].g + px[i].b) / (3f * 255f);
        Debug.Log("FLT average=" + (sum / px.Length).ToString("F4"));
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(mat);
        EditorApplication.Exit(0);
    }
}
