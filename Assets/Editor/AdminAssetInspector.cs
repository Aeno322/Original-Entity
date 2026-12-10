using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class AdminAssetInspector
{
    const string BaseDir = "Assets/RESOURCES/3D models/Assets/paredes/administracion";

    public static void Inspect()
    {
        foreach (var dir in Directory.GetDirectories(BaseDir).OrderBy(d => d))
        {
            var path = Path.Combine(dir, "Untitled.obj").Replace('\\', '/');
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Debug.Log($"[ADMIN] PATH={path}");
            if (go == null)
            {
                Debug.LogError($"[ADMIN] FAILED TO LOAD {path}");
                continue;
            }
            var mf = go.GetComponentInChildren<MeshFilter>();
            var mr = go.GetComponentInChildren<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null)
            {
                Debug.LogError($"[ADMIN] NO MESH {path}");
                continue;
            }
            var mesh = mf.sharedMesh;
            var b = mesh.bounds;
            Debug.Log($"[ADMIN] {Path.GetFileName(dir)} verts={mesh.vertexCount} tris={mesh.triangles.Length / 3} boundsCenter={b.center} boundsSize={b.size} localScale={go.transform.localScale} materials={(mr != null && mr.sharedMaterials != null ? string.Join(",", mr.sharedMaterials.Select(m => m != null ? m.name : "NULL")) : "NONE")}");
            if (mr != null && mr.sharedMaterials != null)
            {
                foreach (var m in mr.sharedMaterials)
                {
                    if (m == null) continue;
                    Debug.Log($"[ADMIN]   MAT {m.name} shader={m.shader.name} mainTex={(m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "none")}");
                    var assetPath = AssetDatabase.GetAssetPath(m);
                    Debug.Log($"[ADMIN]   MATPATH {assetPath}");
                }
            }
        }
    }
}
