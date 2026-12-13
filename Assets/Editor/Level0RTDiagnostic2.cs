using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0RTDiagnostic2
{
    private static double _started;
    private static int _stage;
    private static RenderTexture _rt;
    private static Texture2D _tex;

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

        if (_stage == 1)
        {
            _rt = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32);
            _tex = new Texture2D(320, 180, TextureFormat.RGB24, false);
            Camera cam = Cam();
            if (cam != null) cam.targetTexture = _rt;
            Debug.Log("RT2 attached rt=" + (_rt != null) + " tex=" + (_tex != null) + " cam=" + (cam != null));
        }
        else if (_stage == 2)
        {
            Save("/tmp/opencode/rt2_before.png");
        }
        else if (_stage == 3)
        {
            PlayerContext player = PlayerContext.Instance;
            Flashlight flashlight = player != null && player.Equipment != null && player.Equipment.SpawnedObject != null
                ? player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true) : null;
            if (flashlight != null && !flashlight.IsOn) flashlight.UseItem(player);
            Debug.Log("RT2 toggled isOn=" + (flashlight != null && flashlight.IsOn));
        }
        else if (_stage == 4)
        {
            Save("/tmp/opencode/rt2_on8.png");
            PlayerContext player = PlayerContext.Instance;
            Flashlight flashlight = player != null && player.Equipment != null && player.Equipment.SpawnedObject != null
                ? player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true) : null;
            if (flashlight != null) flashlight.ConfigureLight(500f, 35f, 70f, false);
            Debug.Log("RT2 raised");
        }
        else if (_stage == 5)
        {
            Save("/tmp/opencode/rt2_on500.png");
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
        if (cam == null || _rt == null || _tex == null)
        {
            Debug.Log("RT2 save failed cam=" + (cam != null) + " rt=" + (_rt != null) + " tex=" + (_tex != null));
            return;
        }
        cam.targetTexture = _rt;
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = _rt;
        _tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0);
        _tex.Apply();
        System.IO.File.WriteAllBytes(path, _tex.EncodeToPNG());
        RenderTexture.active = previous;
        Debug.Log("RT2 saved " + path);
    }
}
