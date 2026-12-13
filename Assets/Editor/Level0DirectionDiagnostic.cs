using System.Text;
using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0DirectionDiagnostic
{
    private static double _started;
    private static int _stage;
    private static readonly StringBuilder Log = new StringBuilder();
    private static int _yawIndex;
    private static readonly int[] Yaws = { 0, 90, 180, 270 };
    private static float _offLum;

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
        if (elapsed < 3.0)
            return;

        if (_stage == 0)
        {
            _stage = 1;
            PlayerContext player = PlayerContext.Instance;
            Flashlight light = FlashlightOf(player);
            if (light != null && light.IsOn) light.UseItem(player);
            SetYaw(0);
            return;
        }

        if (_stage == 1)
        {
            _stage = 2;
            _offLum = Capture();
            RaycastReport();
            Flashlight light = FlashlightOf(PlayerContext.Instance);
            if (light != null) light.UseItem(PlayerContext.Instance);
            return;
        }

        if (_stage == 2 && elapsed > 4.2 + _yawIndex * 1.2)
        {
            _stage = 3;
            float onLum = Capture();
            Log.AppendLine("yaw=" + Yaws[_yawIndex] + " off=" + _offLum.ToString("F3") +
                           " on=" + onLum.ToString("F3") + " delta=" + (onLum - _offLum).ToString("F3"));
            Flashlight light = FlashlightOf(PlayerContext.Instance);
            if (light != null && light.IsOn) light.UseItem(PlayerContext.Instance);

            _yawIndex++;
            if (_yawIndex >= Yaws.Length)
            {
                Debug.Log("DDIAG\n" + Log);
                EditorApplication.isPlaying = false;
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
                return;
            }
            SetYaw(Yaws[_yawIndex]);
            _stage = 1;
        }
    }

    private static void SetYaw(int yaw)
    {
        PlayerContext player = PlayerContext.Instance;
        if (player == null) return;
        player.Teleport(player.transform.position, Quaternion.Euler(0f, yaw, 0f));
    }

    private static Flashlight FlashlightOf(PlayerContext player)
    {
        return player != null && player.Equipment != null && player.Equipment.SpawnedObject != null
            ? player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true)
            : null;
    }

    private static void RaycastReport()
    {
        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        if (camera == null) return;
        Ray ray = new Ray(camera.transform.position, camera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, 20f))
            Log.AppendLine("ray hit=" + hit.collider.name + " distance=" + hit.distance.ToString("F2") +
                           " point=" + hit.point.ToString("F2"));
        else
            Log.AppendLine("ray no hit");
        Log.AppendLine("camera=" + camera.transform.position.ToString("F2") +
                       " forward=" + camera.transform.forward.ToString("F2"));
    }

    private static float Capture()
    {
        PlayerContext player = PlayerContext.Instance;
        Camera camera = player != null ? player.Camera : Camera.main;
        if (camera == null) return -1f;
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
            for (int x = size / 4; x < size * 3 / 4; x++)
            {
                Color32 c = pixels[y * size + x];
                sum += (c.r + c.g + c.b) / (3f * 255f);
                count++;
            }
        Object.DestroyImmediate(tex);
        return count > 0 ? sum / count : -1f;
    }
}
