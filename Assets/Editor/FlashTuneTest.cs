using Bodycam.Gameplay;
using Bodycam.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FlashTuneTest
{
    private static double _started;
    private static int _stage;
    private static RenderTexture _rt;
    private static Texture2D _tex;
    private static Camera _cam;
    private static Flashlight _flash;

    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Nivel0_Administracion.unity");
        foreach (var pc in Object.FindObjectsByType<PlayerCamera>(FindObjectsSortMode.None)) pc.enabled = false;
        foreach (var bc in Object.FindObjectsByType<BodycamController>(FindObjectsSortMode.None)) bc.enabled = false;
        foreach (var cs in Object.FindObjectsByType<CameraShake>(FindObjectsSortMode.None)) cs.enabled = false;
        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static Flashlight Flash()
    {
        PlayerContext p = PlayerContext.Instance;
        if (p == null || p.Equipment == null || p.Equipment.SpawnedObject == null) return null;
        return p.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true);
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        double e = EditorApplication.timeSinceStartup - _started;
        if (e < 3.0) return;
        int want = (int)((e - 3.0) / 1.3);
        if (want <= _stage) return;
        _stage = want;

        PlayerContext p = PlayerContext.Instance;
        if (_cam == null && p != null && p.Camera != null)
        {
            _cam = p.Camera;
            _rt = new RenderTexture(480, 270, 24, RenderTextureFormat.ARGB32);
            _tex = new Texture2D(480, 270, TextureFormat.RGB24, false);
            _cam.targetTexture = _rt;
            Debug.Log("FT cam=" + _cam.name + " pos=" + _cam.transform.position.ToString("F2") + " fwd=" + _cam.transform.forward.ToString("F2"));
        }

        switch (_stage)
        {
            case 1:
                Save("/tmp/opencode/ft_off.png");
                break;
            case 2:
                _flash = Flash();
                if (_flash != null) _flash.UseItem(p);
                Debug.Log("FT toggled flash=" + (_flash != null) + " isOn=" + (_flash != null && _flash.IsOn));
                break;
            case 3:
                Save("/tmp/opencode/ft_on8.png");
                ReportLight();
                if (_flash != null) _flash.ConfigureLight(300f, 25f, 60f, true);
                break;
            case 4:
                Save("/tmp/opencode/ft_on300.png");
                ReportLight();
                if (_flash != null) _flash.ConfigureLight(1500f, 30f, 60f, true);
                break;
            case 5:
                Save("/tmp/opencode/ft_on1500.png");
                ReportLight();
                if (_flash != null) _flash.ConfigureLight(6000f, 35f, 65f, true);
                break;
            default:
                if (_stage == 6)
                {
                    Save("/tmp/opencode/ft_on6000.png");
                    ReportLight();
                    EditorApplication.isPlaying = false;
                    EditorApplication.update -= Tick;
                    EditorApplication.Exit(0);
                }
                break;
        }
    }

    private static void ReportLight()
    {
        if (_flash == null) { Debug.Log("FT no flashlight"); return; }
        var lights = _flash.GetComponentsInChildren<Light>(true);
        Debug.Log("FT lights=" + lights.Length);
        foreach (var l in lights)
            Debug.Log("FT light " + l.name + " type=" + l.type + " on=" + l.IsOn() + " intensity=" + l.intensity
                + " range=" + l.range + " unit=" + l.lightUnit + " pos=" + l.transform.position.ToString("F2")
                + " fwd=" + l.transform.forward.ToString("F2") + " enabled=" + l.enabled
                + " active=" + l.gameObject.activeInHierarchy);
    }

    private static bool IsOn(this Light l) => l.enabled;

    private static void Save(string path)
    {
        if (_cam == null || _rt == null || _tex == null) { Debug.Log("FT no cam"); return; }
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = _rt;
        _tex.ReadPixels(new Rect(0, 0, 480, 270), 0, 0);
        _tex.Apply();
        System.IO.File.WriteAllBytes(path, _tex.EncodeToPNG());
        RenderTexture.active = prev;
        Debug.Log("FT saved " + path);
    }
}
