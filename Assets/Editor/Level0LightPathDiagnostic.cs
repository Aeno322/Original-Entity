using System.Text;
using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Level0LightPathDiagnostic
{
    private static double _started;
    private static int _stage;
    private static readonly StringBuilder Log = new StringBuilder();
    private static GameObject _quad;
    private static GameObject _light;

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
        int wanted = (int)((elapsed - 3.0) / 1.0);
        if (wanted <= _stage) return;
        _stage = wanted;

        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        if (_stage == 1)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Log.AppendLine("quality=" + QualitySettings.GetQualityLevel() + "/" + QualitySettings.names.Length +
                           " pipeline=" + (urp != null ? urp.name : "none") +
                           " ambientMode=" + RenderSettings.ambientMode +
                           " ambient=" + RenderSettings.ambientLight +
                           " ambientIntensity=" + RenderSettings.ambientIntensity);
            int total = 0, enabled = 0, shadows = 0;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                total++;
                if (l.enabled && l.gameObject.activeInHierarchy) enabled++;
                if (l.enabled && l.shadows != LightShadows.None) shadows++;
            }
            Log.AppendLine("lights total=" + total + " enabled=" + enabled + " shadowed=" + shadows);
            Log.AppendLine("baseline=" + Capture(camera).ToString("F4"));

            _quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _quad.transform.position = camera.transform.position + camera.transform.forward * 2.5f;
            _quad.transform.rotation = Quaternion.LookRotation(-camera.transform.forward);
            _quad.transform.localScale = new Vector3(3f, 3f, 1f);
            Material mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.color = Color.red;
            _quad.GetComponent<Renderer>().sharedMaterial = mat;
            Log.AppendLine("emissiveQuad=" + Capture(camera).ToString("F4"));
        }
        else if (_stage == 2)
        {
            Material mat = _quad.GetComponent<Renderer>().sharedMaterial;
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            mat.color = Color.white;
            Log.AppendLine("litQuadNoLight=" + Capture(camera).ToString("F4"));

            _light = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(_light.GetComponent<Collider>());
            _light.transform.position = camera.transform.position + camera.transform.forward * 1.2f + Vector3.up * 0.3f;
            Light l = _light.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 50f;
            l.range = 8f;
            l.shadows = LightShadows.None;
            l.color = Color.white;
            Log.AppendLine("litQuadPoint=" + Capture(camera).ToString("F4"));
        }
        else if (_stage == 3)
        {
            Light l = _light.GetComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 80f;
            l.intensity = 200f;
            l.transform.rotation = Quaternion.LookRotation((_quad.transform.position - l.transform.position).normalized);
            Log.AppendLine("litQuadSpot=" + Capture(camera).ToString("F4"));
        }
        else if (_stage == 4)
        {
            Light l = _light.GetComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 2f;
            l.transform.rotation = Quaternion.LookRotation(-camera.transform.forward);
            Log.AppendLine("litQuadDirectional=" + Capture(camera).ToString("F4"));
        }
        else if (_stage == 5)
        {
            Log.AppendLine("camera=" + camera.transform.position.ToString("F2") +
                           " forward=" + camera.transform.forward.ToString("F2") +
                           " quad=" + _quad.transform.position.ToString("F2"));
            Debug.Log("LPATH\n" + Log);
        }
        else if (_stage == 6)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static float Capture(Camera camera)
    {
        if (camera == null) return -1f;
        const int size = 64;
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
        Color32[] px = tex.GetPixels32();
        float sum = 0f;
        for (int i = 0; i < px.Length; i++) sum += (px[i].r + px[i].g + px[i].b) / (3f * 255f);
        Object.DestroyImmediate(tex);
        return sum / px.Length;
    }
}
