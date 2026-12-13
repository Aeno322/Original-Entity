using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0RenderDiagnostic
{
    private static double _started;
    private static int _stage;
    private static float _offLum;
    private static float _onLum;
    private static Vector3 _offPos;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Nivel0_Administracion.unity");
        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying)
            return;
        double elapsed = EditorApplication.timeSinceStartup - _started;
        if (_stage == 0 && elapsed > 3.0)
        {
            _stage = 1;
            _offLum = Capture();
            _offPos = PlayerContext.Instance != null ? PlayerContext.Instance.transform.position : Vector3.zero;
            Debug.Log("RDIAG off luminance=" + _offLum.ToString("F2") + " player=" + _offPos.ToString("F2"));
        }
        else if (_stage == 1 && elapsed > 4.2)
        {
            _stage = 2;
            PlayerContext player = PlayerContext.Instance;
            Flashlight flashlight = player != null && player.Equipment != null && player.Equipment.SpawnedObject != null
                ? player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true) : null;
            if (flashlight != null)
            {
                flashlight.UseItem(player);
                Debug.Log("RDIAG turned on isOn=" + flashlight.IsOn);
            }
            else
            {
                Debug.Log("RDIAG no flashlight");
            }
        }
        else if (_stage == 2 && elapsed > 5.4)
        {
            _stage = 3;
            _onLum = Capture();
            PlayerContext player = PlayerContext.Instance;
            Flashlight flashlight = player != null && player.Equipment != null && player.Equipment.SpawnedObject != null
                ? player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true) : null;
            Debug.Log("RDIAG on luminance=" + _onLum.ToString("F2") +
                      " delta=" + (_onLum - _offLum).ToString("F2") +
                      " isOn=" + (flashlight != null && flashlight.IsOn));
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(_onLum > _offLum + 0.5f ? 0 : 3);
        }
    }

    private static float Capture()
    {
        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        if (camera == null)
        {
            Debug.Log("RDIAG no camera");
            return -1f;
        }
        const int size = 128;
        RenderTexture rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousTarget = camera.targetTexture;
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        camera.targetTexture = previousTarget;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        Color32[] pixels = tex.GetPixels32();
        float sum = 0f;
        int count = 0;
        for (int y = size / 4; y < size * 3 / 4; y++)
        {
            for (int x = size / 4; x < size * 3 / 4; x++)
            {
                Color32 c = pixels[y * size + x];
                sum += (c.r + c.g + c.b) / (3f * 255f);
                count++;
            }
        }
        Object.DestroyImmediate(tex);
        return count > 0 ? sum / count : -1f;
    }
}
