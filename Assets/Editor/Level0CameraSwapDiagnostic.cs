using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0CameraSwapDiagnostic
{
    private static double _started;
    private static int _stage;
    private static Camera _newCam;
    private static GameObject _cube;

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

        if (_stage == 1)
        {
            GameObject go = new GameObject("FreshCam");
            _newCam = go.AddComponent<Camera>();
            _newCam.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            _newCam.clearFlags = CameraClearFlags.SolidColor;
            _newCam.backgroundColor = Color.black;
            _newCam.fieldOfView = camera.fieldOfView;
            _newCam.cullingMask = camera.cullingMask;
            _newCam.depth = camera.depth + 10;
            _cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube.transform.position = camera.transform.position + camera.transform.forward * 2.2f;
            _cube.transform.localScale = Vector3.one * 0.6f;
            Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = Color.white;
            _cube.GetComponent<Renderer>().sharedMaterial = mat;
            GameObject lightGo = new GameObject("FreshLight");
            lightGo.transform.position = camera.transform.position + camera.transform.forward * 1.2f + Vector3.up * 0.4f;
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 100f;
            l.range = 10f;
            l.shadows = LightShadows.None;
            Save(camera, "/tmp/opencode/swap_old.png");
            Save(_newCam, "/tmp/opencode/swap_new_immediate.png");
            Debug.Log("SWAP created");
        }
        else if (_stage == 2)
        {
            Save(camera, "/tmp/opencode/swap_old2.png");
            Save(_newCam, "/tmp/opencode/swap_new2.png");
            Debug.Log("SWAP second");
        }
        else if (_stage == 3)
        {
            camera.enabled = false;
            Save(_newCam, "/tmp/opencode/swap_new_only.png");
            Debug.Log("SWAP new only");
        }
        else if (_stage == 4)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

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
        Debug.Log("SWAP saved " + path);
    }
}
