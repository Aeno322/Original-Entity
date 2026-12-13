using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FreshFlashlightTest
{
    private static double _started;
    private static int _stage;
    private static Camera _cam;
    private static Flashlight _flashlight;

    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camGo = new GameObject("Cam");
        _cam = camGo.AddComponent<Camera>();
        camGo.transform.position = new Vector3(0f, 1.2f, -3f);
        camGo.transform.rotation = Quaternion.identity;
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = Color.black;

        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.transform.position = new Vector3(0f, 0f, 4f);
        plane.transform.localScale = new Vector3(2f, 1f, 2f);
        Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.color = Color.white;
        plane.GetComponent<Renderer>().sharedMaterial = mat;

        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.transform.position = new Vector3(0f, 0.5f, 3f);
        cube.GetComponent<Renderer>().sharedMaterial = mat;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.skybox = null;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay_Flashlight.prefab");
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, camGo.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        _flashlight = instance.GetComponentInChildren<Flashlight>(true);
        Debug.Log("FFLASH prefab=" + (prefab != null) + " flashlight=" + (_flashlight != null));

        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _started;
        if (elapsed < 2.0) return;
        if (_stage == 0)
        {
            _stage = 1;
            Debug.Log("FFLASH off average=" + Capture().ToString("F4"));
            if (_flashlight != null)
            {
                _flashlight.ConfigureLight(300f, 25f, 65f, false);
                _flashlight.UseItem(null);
                Debug.Log("FFLASH toggled isOn=" + _flashlight.IsOn);
            }
        }
        else if (_stage == 1)
        {
            _stage = 2;
            Debug.Log("FFLASH on average=" + Capture().ToString("F4"));
        }
        else if (_stage == 2)
        {
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static float Capture()
    {
        const int w = 128, h = 72;
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousTarget = _cam.targetTexture;
        _cam.targetTexture = rt;
        _cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        _cam.targetTexture = previousTarget;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] px = tex.GetPixels32();
        float sum = 0f;
        for (int i = 0; i < px.Length; i++) sum += (px[i].r + px[i].g + px[i].b) / (3f * 255f);
        Object.DestroyImmediate(tex);
        return sum / px.Length;
    }
}
