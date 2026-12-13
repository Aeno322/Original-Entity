using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0RTDiagnostic3
{
    private static double _started;
    private static int _stage;
    private static RenderTexture _rt;
    private static Texture2D _tex;
    private static GameObject _point;
    private static GameObject _spot;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Nivel0_Administracion.unity");
        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static Camera Cam()
    {
        PlayerContext player = PlayerContext.Instance;
        return player != null ? player.Camera : Camera.main;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _started;
        if (elapsed < 3.0) return;
        int wanted = (int)((elapsed - 3.0) / 1.1);
        if (wanted <= _stage) return;
        _stage = wanted;

        Camera cam = Cam();
        if (_stage == 1)
        {
            _rt = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32);
            _tex = new Texture2D(320, 180, TextureFormat.RGB24, false);
            if (cam != null) cam.targetTexture = _rt;
            Debug.Log("RT3 attached");
        }
        else if (_stage == 2)
        {
            Save("/tmp/opencode/rt3_base.png");
        }
        else if (_stage == 3)
        {
            _point = new GameObject("Point300");
            _point.transform.SetPositionAndRotation(cam.transform.position + cam.transform.forward * 1.5f, cam.transform.rotation);
            Light l = _point.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 300f;
            l.range = 15f;
            l.shadows = LightShadows.None;
            Debug.Log("RT3 point added pos=" + _point.transform.position.ToString("F2"));
        }
        else if (_stage == 4)
        {
            Save("/tmp/opencode/rt3_point.png");
            if (_point != null) _point.SetActive(false);
            _spot = new GameObject("Spot500");
            _spot.transform.SetPositionAndRotation(cam.transform.position + cam.transform.forward * 0.5f, cam.transform.rotation);
            Light l = _spot.AddComponent<Light>();
            l.type = LightType.Spot;
            l.intensity = 500f;
            l.range = 20f;
            l.spotAngle = 65f;
            l.shadows = LightShadows.None;
            Debug.Log("RT3 spot added");
        }
        else if (_stage == 5)
        {
            Save("/tmp/opencode/rt3_spot.png");
        }
        else if (_stage == 6)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static void Save(string path)
    {
        Camera cam = Cam();
        if (cam == null || _rt == null || _tex == null) { Debug.Log("RT3 save failed"); return; }
        cam.targetTexture = _rt;
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = _rt;
        _tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0);
        _tex.Apply();
        System.IO.File.WriteAllBytes(path, _tex.EncodeToPNG());
        RenderTexture.active = previous;
        Debug.Log("RT3 saved " + path);
    }
}
