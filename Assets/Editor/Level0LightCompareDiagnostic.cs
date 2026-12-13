using System.Text;
using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0LightCompareDiagnostic
{
    private static double _started;
    private static int _stage;
    private static readonly StringBuilder Log = new StringBuilder();
    private static GameObject _point;
    private static GameObject _newSpot;
    private static Light _flashLight;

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
        int wanted = (int)((elapsed - 3.0) / 1.2);
        if (wanted <= _stage) return;
        _stage = wanted;

        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        Flashlight flashlight = player != null && player.Equipment != null && player.Equipment.SpawnedObject != null
            ? player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true) : null;
        _flashLight = flashlight != null ? FindLight(flashlight.gameObject) : null;

        if (_stage == 1)
        {
            Dump("initial");
            if (flashlight != null)
            {
                if (!flashlight.IsOn) flashlight.UseItem(player);
                flashlight.ConfigureLight(2000f, 40f, 70f, false);
            }
            _point = MakeLight(camera, LightType.Point, 50f, 12f, 0f, "PointTest");
            Debug.Log("LCOMP stage1 point added");
            Save(camera, "/tmp/opencode/cmp_point.png");
        }
        else if (_stage == 2)
        {
            Dump("after frame");
            if (_point != null) _point.SetActive(false);
            if (_flashLight != null) _flashLight.gameObject.SetActive(true);
            Save(camera, "/tmp/opencode/cmp_flash.png");
            Debug.Log("LCOMP stage2 flash saved");
        }
        else if (_stage == 3)
        {
            Dump("stage3");
            _newSpot = MakeLight(camera, LightType.Spot, 2000f, 40f, 70f, "SpotTest");
            Save(camera, "/tmp/opencode/cmp_newspot.png");
            Debug.Log("LCOMP stage3 newspot saved");
        }
        else if (_stage == 4)
        {
            Dump("stage4");
            Log.AppendLine("player renderers=" + CountRenderers(player));
            Debug.Log("LCOMP\n" + Log);
        }
        else if (_stage == 5)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static int CountRenderers(PlayerContext player)
    {
        if (player == null) return -1;
        return player.GetComponentsInChildren<Renderer>(true).Length;
    }

    private static void Dump(string tag)
    {
        if (_flashLight == null) { Log.AppendLine(tag + ": no flashlight light"); return; }
        Log.AppendLine(tag + ": flash enabled=" + _flashLight.enabled +
                       " active=" + _flashLight.isActiveAndEnabled +
                       " type=" + _flashLight.type + " int=" + _flashLight.intensity +
                       " range=" + _flashLight.range + " angle=" + _flashLight.spotAngle +
                       " shadows=" + _flashLight.shadows +
                       " pos=" + _flashLight.transform.position.ToString("F2") +
                       " fwd=" + _flashLight.transform.forward.ToString("F2") +
                       " cull=" + _flashLight.cullingMask +
                       " rlm=" + _flashLight.renderingLayerMask +
                       " layer=" + _flashLight.gameObject.layer);
    }

    private static Light FindLight(GameObject root)
    {
        Light[] lights = root.GetComponentsInChildren<Light>(true);
        return lights.Length > 0 ? lights[0] : null;
    }

    private static GameObject MakeLight(Camera camera, LightType type, float intensity, float range, float angle, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetPositionAndRotation(camera.transform.position + camera.transform.forward * 1.0f,
            camera.transform.rotation);
        Light light = go.AddComponent<Light>();
        light.type = type;
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = angle > 0 ? angle : 60f;
        light.color = Color.white;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;
        Log.AppendLine(name + " added int=" + light.intensity + " pos=" + go.transform.position.ToString("F2"));
        return go;
    }

    private static void Save(Camera camera, string path)
    {
        if (camera == null) { Debug.Log("LCOMP no camera " + path); return; }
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
        Debug.Log("LCOMP saved " + path);
    }
}
