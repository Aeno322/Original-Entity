using Bodycam.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Level0FlashlightDiagnostic
{
    private static double _started;
    private static int _stage;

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
            DumpPickups();
            PlayerContext player = PlayerContext.Instance;
            EquipmentController equipment = player != null ? player.Equipment : null;
            Flashlight flashlight = equipment != null && equipment.SpawnedObject != null
                ? equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true)
                : null;
            if (flashlight != null)
            {
                flashlight.UseItem(player);
                Debug.Log("DIAG toggled on: isOn=" + flashlight.IsOn + " battery=" + flashlight.Battery +
                          " device=" + flashlight.DeviceName);
                DumpLights(equipment, "immediately");
            }
            else
            {
                Debug.Log("DIAG no flashlight component; equipment=" + (equipment != null) +
                          " spawned=" + (equipment != null && equipment.SpawnedObject != null));
            }
        }
        else if (_stage == 1 && elapsed > 4.6)
        {
            _stage = 2;
            PlayerContext player = PlayerContext.Instance;
            EquipmentController equipment = player != null ? player.Equipment : null;
            Flashlight flashlight = equipment != null && equipment.SpawnedObject != null
                ? equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true)
                : null;
            Debug.Log("DIAG after 1.6s: isOn=" + (flashlight != null && flashlight.IsOn) +
                      " battery=" + (flashlight != null ? flashlight.Battery : -1f));
            DumpLights(equipment, "after 1.6s");
            if (flashlight != null)
                flashlight.UseItem(player);
            Debug.Log("DIAG toggled off");
            EditorApplication.isPlaying = false;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    private static void DumpLights(EquipmentController equipment, string label)
    {
        if (equipment == null || equipment.SpawnedObject == null)
        {
            Debug.Log("DIAG [" + label + "] no spawned object");
            return;
        }
        Transform root = equipment.SpawnedObject.transform;
        Debug.Log("DIAG [" + label + "] root=" + root.name + " activeSelf=" + root.gameObject.activeSelf +
                  " activeInHierarchy=" + root.gameObject.activeInHierarchy +
                  " pos=" + root.position.ToString("F2") + " parent=" + (root.parent != null ? root.parent.name : "none"));
        Light[] lights = root.GetComponentsInChildren<Light>(true);
        Debug.Log("DIAG [" + label + "] light count=" + lights.Length);
        for (int i = 0; i < lights.Length; i++)
        {
            Light light = lights[i];
            Debug.Log("DIAG [" + label + "] light " + i + ": type=" + light.type +
                      " enabled=" + light.enabled + " activeInHierarchy=" + light.gameObject.activeInHierarchy +
                      " intensity=" + light.intensity + " range=" + light.range +
                      " spotAngle=" + light.spotAngle + " shadows=" + light.shadows +
                      " renderMode=" + light.renderMode +
                      " pos=" + light.transform.position.ToString("F2") +
                      " forward=" + light.transform.forward.ToString("F2"));
        }
    }

    private static void DumpPickups()
    {
        PlayerContext player = PlayerContext.Instance;
        Vector3 spawn = player != null ? player.transform.position : Vector3.zero;
        Debug.Log("DIAG spawn=" + spawn.ToString("F2"));
        DumpPickup("Key_Security", spawn);
        DumpPickup("Keycard_Reception", spawn);
    }

    private static void DumpPickup(string name, Vector3 spawn)
    {
        GameObject target = GameObject.Find(name);
        if (target == null)
        {
            Debug.Log("DIAG pickup " + name + " NOT FOUND");
            return;
        }
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        int enabled = 0;
        Bounds bounds = new Bounds(target.transform.position, Vector3.zero);
        bool hasBounds = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            if (renderers[i].enabled) enabled++;
            if (!hasBounds) { bounds = renderers[i].bounds; hasBounds = true; }
            else bounds.Encapsulate(renderers[i].bounds);
        }
        Debug.Log("DIAG pickup " + name + " found=true pos=" + target.transform.position.ToString("F2") +
                  " distance=" + Vector3.Distance(target.transform.position, spawn).ToString("F1") +
                  " activeSelf=" + target.activeSelf + " activeInHierarchy=" + target.activeInHierarchy +
                  " renderers=" + renderers.Length + " enabledRenderers=" + enabled +
                  " boundsSize=" + (hasBounds ? bounds.size.ToString("F3") : "none") +
                  " pickup=" + (target.GetComponent<ItemPickup>() != null) +
                  " uniqueId=" + (target.GetComponent<UniqueId>() != null) +
                  " collider=" + (target.GetComponent<Collider>() != null));
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Material material = renderers[i].sharedMaterial;
            Debug.Log("DIAG pickup " + name + " renderer " + i + ": enabled=" + renderers[i].enabled +
                      " material=" + (material != null ? material.name : "none") +
                      " layer=" + target.layer);
        }
    }
}
