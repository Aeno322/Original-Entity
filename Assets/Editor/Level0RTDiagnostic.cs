using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0RTDiagnostic
{
    private static double _started;
    private static int _stage;
    private static RenderTexture _rt;
    private static Texture2D _tex;
    private static Camera _cam;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Nivel0_Administracion.unity");
        _rt = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32);
        _tex = new Texture2D(320, 180, TextureFormat.RGB24, false);
        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _started;
        if (elapsed < 3.0) return;
        int wanted = (int)((elapsed - 3.0) / 1.5);
        if (wanted <= _stage) return;
        _stage = wanted;

        PlayerContext player = PlayerContext.Instance;
        if (player != null && player.Camera != null && _cam == null)
        {
            _cam = player.Camera;
            _cam.targetTexture = _rt;
            Debug.Log("RTDIAG camera attached to RT");
        }
        Flashlight flashlight = player != null && player.Equipment != null && player.Equipment.SpawnedObject != null
            ? player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true) : null;

        if (_stage == 1)
        {
            Save("/tmp/opencode/rt_before.png");
            Debug.Log("RTDIAG before");
        }
        else if (_stage == 2)
        {
            if (flashlight != null && !flashlight.IsOn) flashlight.UseItem(player);
            Debug.Log("RTDIAG toggled isOn=" + (flashlight != null && flashlight.IsOn));
        }
        else if (_stage == 3)
        {
            Save("/tmp/opencode/rt_flash8.png");
            if (flashlight != null) flashlight.ConfigureLight(500f, 35f, 70f, false);
            Debug.Log("RTDIAG raised to 500");
        }
        else if (_stage == 4)
        {
            Save("/tmp/opencode/rt_flash500.png");
            Debug.Log("RTDIAG saved 500");
        }
        else if (_stage == 5)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static void Save(string path)
    {
        if (_cam == null || _rt == null) { Debug.Log("RTDIAG no cam"); return; }
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = _rt;
        _tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0);
        _tex.Apply();
        System.IO.File.WriteAllBytes(path, _tex.EncodeToPNG());
        RenderTexture.active = previous;
        Debug.Log("RTDIAG saved " + path);
    }
}
