using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Level0CrossDiagnostic
{
    private static double _started;
    private static int _stage;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Nivel0_Administracion.unity");
        GameObject go = new GameObject("EditPoint");
        go.transform.position = new Vector3(2.0f, 2.2f, 14.2f);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.intensity = 300f;
        l.range = 18f;
        l.shadows = LightShadows.None;
        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _started;
        if (elapsed < 3.0) return;
        int wanted = (int)((elapsed - 3.0) / 1.2);
        if (wanted <= _stage) return;
        _stage = wanted;

        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        var data = camera != null ? camera.GetUniversalAdditionalCameraData() : null;
        Flashlight flashlight = player != null && player.Equipment != null && player.Equipment.SpawnedObject != null
            ? player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true) : null;

        if (_stage == 1)
        {
            Save(camera, "/tmp/opencode/x_on.png");
            Debug.Log("XCROSS on=" + Mean("/tmp/opencode/x_on.png"));
        }
        else if (_stage == 2)
        {
            if (data != null) data.renderPostProcessing = false;
            foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None)) v.enabled = false;
            Save(camera, "/tmp/opencode/x_off.png");
            Debug.Log("XCROSS off=" + Mean("/tmp/opencode/x_off.png"));
        }
        else if (_stage == 3)
        {
            if (flashlight != null)
            {
                if (!flashlight.IsOn) flashlight.UseItem(player);
                flashlight.ConfigureLight(3000f, 40f, 70f, false);
            }
            Save(camera, "/tmp/opencode/x_flash_postoff.png");
            Debug.Log("XCROSS flash_postoff=" + Mean("/tmp/opencode/x_flash_postoff.png") +
                      " isOn=" + (flashlight != null && flashlight.IsOn));
        }
        else if (_stage == 4)
        {
            if (data != null) data.renderPostProcessing = true;
            Save(camera, "/tmp/opencode/x_flash_poston.png");
            Debug.Log("XCROSS flash_poston=" + Mean("/tmp/opencode/x_flash_poston.png"));
        }
        else if (_stage == 5)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static string Mean(string path) => System.IO.File.Exists(path) ? new System.IO.FileInfo(path).Length.ToString() : "missing";

    private static void Save(Camera camera, string path)
    {
        if (camera == null) return;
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
        Debug.Log("XCROSS saved " + path);
    }
}
