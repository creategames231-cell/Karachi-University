// Agent helper (Play Mode): finds buildings, teleports the player to a door or inside, reports what opened.
using System.Linq;
using KU;
using UnityEngine;

public static class Play
{
    public static string Find(string contains)
    {
        var bs = Object.FindObjectsByType<KUBuilding>(FindObjectsSortMode.None)
            .Where(b => (b.displayName ?? "").ToLowerInvariant().Contains(contains.ToLowerInvariant())).Take(8);
        return string.Join("\n", bs.Select(b => $"{b.displayName} | {b.theme} | h={b.height} | c={b.Centroid} | area={Mathf.Abs(KUGeo.SignedArea(b.footprint)):F0} | doors={KUInteriorBuilder.PlanDoors(b.footprint).Count}"));
    }

    // where: "door" = 6 m outside the first door looking in; "in" = just inside the door; "deep" = building centre
    public static string Go(string contains, string where, bool firstPerson)
    {
        var b = Object.FindObjectsByType<KUBuilding>(FindObjectsSortMode.None)
            .FirstOrDefault(x => (x.displayName ?? "").ToLowerInvariant().Contains(contains.ToLowerInvariant()) && x.enterable);
        if (b == null) return "not found";
        var d = KUInteriorBuilder.PlanDoors(b.footprint)[0];
        var pl = Object.FindFirstObjectByType<KUPlayer>();
        Vector2 p = where == "door" ? d.pos + d.outward * 6f : where == "in" ? d.pos - d.outward * 2.5f : b.Centroid;
        float yaw = Mathf.Atan2(-d.outward.x, -d.outward.y) * Mathf.Rad2Deg;
        pl.Teleport(new Vector3(p.x, 0.15f, p.y), yaw, firstPerson ? 2f : 12f, firstPerson);
        return $"{b.displayName} at {p}, yaw {yaw:F0}, opened={(b.opened != null)}";
    }

    // Stand at local (u, v) of the building's frame (u along the long side), looking along `lookDeg` from +U.
    public static string GoLocal(string contains, float u, float v, float lookDeg, bool firstPerson)
    {
        var b = Object.FindObjectsByType<KUBuilding>(FindObjectsSortMode.None)
            .FirstOrDefault(x => (x.displayName ?? "").ToLowerInvariant().Contains(contains.ToLowerInvariant()) && x.enterable);
        if (b == null) return "not found";
        KUInteriorBuilder.Frame(KUGeo.CCW(b.footprint), out var c, out var U, out var V, out var hl, out var hw);
        var p = c + U * u + V * v;
        var dir = Quaternion.Euler(0, -lookDeg, 0) * new Vector3(U.x, 0, U.y);
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        Object.FindFirstObjectByType<KUPlayer>().Teleport(new Vector3(p.x, 0.15f, p.y), yaw, firstPerson ? 4f : 15f, firstPerson);
        return $"{b.displayName} hl={hl:F1} hw={hw:F1} at {p}";
    }

    public static string Turn(float yawDelta, float pitch)
    {
        var pl = Object.FindFirstObjectByType<KUPlayer>();
        var t = pl.GetType();
        var fy = t.GetField("yaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var fp = t.GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        fy.SetValue(pl, (float)fy.GetValue(pl) + yawDelta); fp.SetValue(pl, pitch);
        return "ok";
    }

    public static string Status()
    {
        var s = Object.FindFirstObjectByType<KUInteriorStreamer>();
        var pl = Object.FindFirstObjectByType<KUPlayer>();
        int open = s.transform.childCount;
        return $"player {pl.transform.position} inside={(s.Inside ? s.Inside.displayName : "-")} nearest={(s.Nearest ? s.Nearest.displayName : "-")} open={open} fps={1f / Time.smoothDeltaTime:F0}";
    }
}
