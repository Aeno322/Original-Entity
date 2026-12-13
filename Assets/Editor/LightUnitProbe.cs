using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class LightUnitProbe
{
    public static void Run()
    {
        Type t = typeof(Light);
        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .Where(p => p.Name.ToLowerInvariant().Contains("unit") || p.Name.ToLowerInvariant().Contains("lux") || p.Name.ToLowerInvariant().Contains("reflect")))
            Debug.Log("LU prop " + p.Name + " : " + p.PropertyType.FullName + " = " + p.GetValue(new GameObject("x").AddComponent<Light>()));
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type lu;
            try { lu = asm.GetType("UnityEngine.LightUnit"); } catch { lu = null; }
            if (lu != null)
            {
                Debug.Log("LU type " + lu.AssemblyQualifiedName + " names=" + string.Join(",", Enum.GetNames(lu)));
                foreach (var v in Enum.GetValues(lu)) Debug.Log("LU val " + v + "=" + Convert.ToInt32(v));
            }
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay_Flashlight.prefab");
        Light pl = prefab != null ? prefab.GetComponentInChildren<Light>(true) : null;
        if (pl != null)
        {
            Debug.Log("LU prefab intensity=" + pl.intensity + " range=" + pl.range + " spot=" + pl.spotAngle
                + " inner=" + pl.innerSpotAngle + " shadows=" + pl.shadows);
            var so = new SerializedObject(pl);
            SerializedProperty it = so.GetIterator();
            while (it.NextVisible(true))
                if (it.name.ToLowerInvariant().Contains("unit") || it.name.ToLowerInvariant().Contains("lux") || it.name.ToLowerInvariant().Contains("reflect"))
                    Debug.Log("LU serialized " + it.name + "=" + it.intValue + " (" + it.propertyType + ")");
        }
        EditorApplication.Exit(0);
    }
}
