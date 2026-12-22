// Agent helper: where the main gate stands relative to the boundary wall and roads.
using System.IO;
using System.Linq;
using UnityEngine;
public static class GateInfo
{
    [System.Serializable] class Feature { public string name; public string kind; public float[] pts; }
    [System.Serializable] class Layout { public float[] boundary; public Feature[] roads; }
    public static string Run()
    {
        var g = GameObject.Find("Main Gate (University Road)");
        if (g == null) return "no gate";
        var l = JsonUtility.FromJson<Layout>(File.ReadAllText("Assets/KU/Data/ku_layout_unity.json"));
        var b = l.boundary; var p = new Vector2(g.transform.position.x, g.transform.position.z);
        float best = 1e9f; Vector2 bp = default; Vector2 bdir = default;
        for (int i = 0; i < b.Length / 2; i++)
        {
            int j = (i + 1) % (b.Length / 2);
            var a = new Vector2(b[i * 2], b[i * 2 + 1]); var c = new Vector2(b[j * 2], b[j * 2 + 1]);
            var ab = c - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); var q = a + ab * t;
            if ((q - p).magnitude < best) { best = (q - p).magnitude; bp = q; bdir = ab.normalized; }
        }
        var near = l.roads.Where(r => r.pts != null && r.pts.Length >= 4).Select(r => {
            float d = 1e9f; for (int i = 0; i < r.pts.Length / 2; i++) d = Mathf.Min(d, (new Vector2(r.pts[i*2], r.pts[i*2+1]) - p).magnitude);
            return (r, d); }).OrderBy(x => x.d).Take(6).Select(x => $"{x.r.name}/{x.r.kind}@{x.d:F0}m first({x.r.pts[0]:F0},{x.r.pts[1]:F0}) last({x.r.pts[x.r.pts.Length-2]:F0},{x.r.pts[x.r.pts.Length-1]:F0})");
        return $"gate pos {g.transform.position} fwd {g.transform.forward}; boundary nearest {best:F1} m at {bp} dir {bdir}; roads: {string.Join(" | ", near)}";
    }
}
