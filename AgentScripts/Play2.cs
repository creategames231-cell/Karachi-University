// Agent helper: stand near a placed furniture prop, looking the way it faces.
using System.Linq;
using KU;
using UnityEngine;

public static class Play2
{
    public static string Near(string prefix, float back, float side, float turn, int index)
    {
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Where(t => t.name.StartsWith(prefix)).ToArray();
        if (all.Length == 0) return "none";
        var t = all[Mathf.Min(index, all.Length - 1)];
        var f = t.right; f.y = 0; f.Normalize();
        var s = new Vector3(-f.z, 0, f.x);
        var p = t.position - f * back + s * side;
        var dir = Quaternion.Euler(0, turn, 0) * f;
        Object.FindFirstObjectByType<KUPlayer>().Teleport(new Vector3(p.x, 0.15f, p.z), Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 12f, true);
        return $"{all.Length} found; at {p}";
    }
}

public static class Lineup
{
    // Puts one of each prop in a row in the open (facing +X of the row), camera looking at them from the front-left.
    public static string Show()
    {
        var s = Object.FindFirstObjectByType<KUInteriorStreamer>();
        var player = Object.FindFirstObjectByType<KUPlayer>();
        var old = GameObject.Find("Lineup"); if (old) Object.Destroy(old);
        var root = new GameObject("Lineup");
        var basePos = new Vector3(60f, 0f, -700f);
        for (int i = 0; i < s.props.Length; i++)
        {
            var g = Object.Instantiate(s.props[i], basePos + new Vector3(0, 0, i * 2.2f), Quaternion.identity, root.transform);
            g.layer = 0; foreach (Transform t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = 0;
        }
        // stand in front (+X side), look back at the row (-X) slightly from the left
        var cam = basePos + new Vector3(3.6f, 0.15f, 4.4f);
        var dir = (basePos + new Vector3(0, 0, 4.4f)) - cam;
        player.Teleport(cam, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 15f, true);
        return "ok";
    }
}
