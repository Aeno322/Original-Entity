using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AdminDebug
{
    public static void Dump()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Administrative_Section.unity");
        var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
            .Where(r => r.name.StartsWith("W0") || r.name.StartsWith("F0"))
            .ToArray();
        Debug.Log($"[DBG] renderers={renderers.Length}");
        foreach (var g in renderers.GroupBy(r => GetZone(r.transform)))
        {
            var b = new Bounds();
            bool first = true;
            foreach (var r in g)
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            Debug.Log($"[DBG] {g.Key} count={g.Count()} bounds center={b.center} size={b.size}");
            foreach (var r in g.Take(3))
                Debug.Log($"[DBG]   {r.name} pos={r.transform.position} scale={r.transform.localScale} rot={r.transform.rotation.eulerAngles} bounds={r.bounds} mat={r.sharedMaterial?.name} cull={(r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Cull") ? r.sharedMaterial.GetFloat("_Cull") : -1)}");
        }
    }

    static string GetZone(Transform t)
    {
        string s = "";
        while (t != null)
        {
            if (t.name == "Architecture") break;
            s = t.name + "/" + s;
            t = t.parent;
        }
        return s;
    }
}
