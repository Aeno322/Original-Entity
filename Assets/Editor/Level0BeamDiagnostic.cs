using System.Text;
using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0BeamDiagnostic
{
    private static double _started;
    private static int _stage;
    private static readonly StringBuilder Log = new StringBuilder();
    private static GameObject _tempCam;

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
        if (elapsed < 3.0) return;
        int wanted = (int)((elapsed - 3.0) / 1.0);
        if (wanted <= _stage) return;
        _stage = wanted;

        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        Flashlight flashlight = player != null && player.Equipment != null && player.Equipment.SpawnedObject != null
            ? player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true) : null;

        if (_stage == 1)
        {
            if (flashlight != null && !flashlight.IsOn) flashlight.UseItem(player);
            Save(camera, "/tmp/opencode/beam_8.png");
            Log.AppendLine("stage1 flashlight=" + (flashlight != null) + " isOn=" + (flashlight != null && flashlight.IsOn));
        }
        else if (_stage == 2)
        {
            Save(camera, "/tmp/opencode/beam_8b.png");
            if (flashlight != null) flashlight.ConfigureLight(600f, 30f, 65f, true);
            Log.AppendLine("stage2 intensity raised to 600");
        }
        else if (_stage == 3)
        {
            Save(camera, "/tmp/opencode/beam_600.png");
            if (flashlight != null) flashlight.ConfigureLight(2000f, 34f, 70f, false);
            Log.AppendLine("stage3 intensity raised to 2000 no shadows");
        }
        else if (_stage == 4)
        {
            Save(camera, "/tmp/opencode/beam_2000.png");
            if (flashlight != null && flashlight.IsOn) flashlight.UseItem(player);
            GameObject card = GameObject.Find("Keycard_Reception");
            Shoot(card, "card", 1.1f);
            GameObject key = GameObject.Find("Key_Security");
            Shoot(key, "key", 1.1f);
            Log.AppendLine("stage4 shots done");
        }
        else if (_stage == 5)
        {
            Debug.Log("BEAM\n" + Log);
        }
        else if (_stage == 6)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static void Shoot(GameObject target, string label, float distance)
    {
        if (target == null) { Log.AppendLine(label + " not found"); return; }
        GameObject camGo = new GameObject("TempCam_" + label);
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.fieldOfView = 55f;
        Vector3 center = target.transform.position;
        Vector3 pos = center + new Vector3(0.55f, 0.28f, -0.75f).normalized * distance;
        camGo.transform.position = pos;
        camGo.transform.LookAt(center);
        _tempCam = camGo;
        Save(cam, "/tmp/opencode/pickup_" + label + ".png");
        Object.DestroyImmediate(camGo);
        Log.AppendLine(label + " pos=" + center.ToString("F2") + " camPos=" + pos.ToString("F2"));
    }

    private static void Save(Camera camera, string path)
    {
        if (camera == null) { Debug.Log("BEAM no camera " + path); return; }
        const int w = 640, h = 360;
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousTarget = camera.targetTexture;
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        camera.targetTexture = previousTarget;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        Object.DestroyImmediate(tex);
        Debug.Log("BEAM saved " + path);
    }
}
