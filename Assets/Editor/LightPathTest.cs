using Bodycam.Gameplay;
using Bodycam.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class LightPathTest
{
    private static double _started;
    private static int _stage;
    private static RenderTexture _rt;
    private static Texture2D _tex;
    private static Camera _cam;
    private static GameObject _dir;
    private static GameObject _point;
    private static GameObject _quad;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Nivel0_Administracion.unity");
        foreach (var pc in Object.FindObjectsByType<PlayerCamera>(FindObjectsSortMode.None)) pc.enabled = false;
        foreach (var bc in Object.FindObjectsByType<BodycamController>(FindObjectsSortMode.None)) bc.enabled = false;
        var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        Debug.Log("LP pipeline=" + (rp != null ? rp.name : "null") + " addMode=" + (rp != null ? rp.additionalLightsRenderingMode.ToString() : "-"));
        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        double e = EditorApplication.timeSinceStartup - _started;
        if (e < 3.0) return;
        int want = (int)((e - 3.0) / 1.2);
        if (want <= _stage) return;
        _stage = want;

        PlayerContext p = PlayerContext.Instance;
        if (_cam == null && p != null && p.Camera != null)
        {
            _cam = p.Camera;
            _rt = new RenderTexture(480, 270, 24, RenderTextureFormat.ARGB32);
            _tex = new Texture2D(480, 270, TextureFormat.RGB24, false);
            _cam.targetTexture = _rt;
            Debug.Log("LP cam pos=" + _cam.transform.position.ToString("F2") + " fwd=" + _cam.transform.forward.ToString("F2"));
        }

        switch (_stage)
        {
            case 1:
                Save("/tmp/opencode/lp_base.png");
                break;
            case 2:
                _dir = new GameObject("TestDir");
                Light dl = _dir.AddComponent<Light>();
                dl.type = LightType.Directional;
                dl.intensity = 3f;
                dl.color = Color.white;
                dl.shadows = LightShadows.None;
                _dir.transform.rotation = Quaternion.Euler(35f, 140f, 0f);
                Debug.Log("LP dir added");
                break;
            case 3:
                Save("/tmp/opencode/lp_dir.png");
                if (_dir != null) _dir.SetActive(false);
                _point = new GameObject("TestPoint");
                _point.transform.SetPositionAndRotation(_cam.transform.position + _cam.transform.forward * 2f, Quaternion.identity);
                Light pl = _point.AddComponent<Light>();
                pl.type = LightType.Point;
                pl.intensity = 2000f;
                pl.range = 20f;
                pl.shadows = LightShadows.None;
                pl.renderMode = LightRenderMode.ForcePixel;
                Debug.Log("LP point added at " + _point.transform.position.ToString("F2"));
                break;
            case 4:
                Save("/tmp/opencode/lp_point.png");
                if (_point != null) _point.SetActive(false);
                _quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _quad.transform.position = _cam.transform.position + _cam.transform.forward * 1.5f;
                _quad.transform.rotation = _cam.transform.rotation;
                _quad.transform.localScale = new Vector3(1f, 0.6f, 1f);
                Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetColor("_BaseColor", Color.white);
                _quad.GetComponent<Renderer>().sharedMaterial = mat;
                _point.SetActive(true);
                _point.transform.position = _cam.transform.position + _cam.transform.forward * 1.0f;
                Debug.Log("LP quad+point");
                break;
            case 5:
                Save("/tmp/opencode/lp_quad.png");
                EditorApplication.isPlaying = false;
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
                break;
        }
    }

    private static void Save(string path)
    {
        if (_cam == null || _rt == null || _tex == null) { Debug.Log("LP no cam"); return; }
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = _rt;
        _tex.ReadPixels(new Rect(0, 0, 480, 270), 0, 0);
        _tex.Apply();
        System.IO.File.WriteAllBytes(path, _tex.EncodeToPNG());
        RenderTexture.active = prev;
        Debug.Log("LP saved " + path);
    }
}
