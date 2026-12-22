// Agent helper: reports size, orientation and materials of the imported real-world models.
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class Inspect
{
    public static string Models()
    {
        var sb = new StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/KU/Real/Models" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var inst = (GameObject)Object.Instantiate(go);
            var rs = inst.GetComponentsInChildren<MeshRenderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            int tris = 0, sub = 0; Vector3 hi = Vector3.zero; int nHi = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; tris += m.triangles.Length / 3; sub += m.subMeshCount;
                foreach (var v in m.vertices) { var w = mf.transform.TransformPoint(v); if (w.y > b.min.y + b.size.y * 0.7f) { hi += w; nHi++; } }
            }
            hi /= Mathf.Max(1, nHi);
            var mats = string.Join(",", rs.SelectMany(r => r.sharedMaterials).Select(m => m ? m.name + "(" + m.shader.name + ")" : "null").Distinct());
            sb.AppendLine($"{System.IO.Path.GetFileNameWithoutExtension(path)}: size {b.size.ToString("F3")} centre {b.center.ToString("F3")} min {b.min.ToString("F3")} tris {tris} renderers {rs.Length} submeshes {sub} highCentroid-centre {(hi - b.center).ToString("F3")} mats {mats}");
            Object.DestroyImmediate(inst);
        }
        return sb.ToString();
    }
}
