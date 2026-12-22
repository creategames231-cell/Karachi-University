using UnityEngine;
// Agent helper: checks which lanes of the main gate a player can walk through (capsule casts along each lane).
public static class GateWalk
{
    public static string Check()
    {
        var g = GameObject.Find(KU.EditorTools.KUMainGate.Name);
        if (g == null) return "gate not found";
        var sb = new System.Text.StringBuilder();
        foreach (float x in new[] { -9f, -6.5f, -4f, 0f, 4f, 6.5f, 9f })
        {
            var a = g.transform.TransformPoint(new Vector3(x, 0.65f, -12f));
            var b = g.transform.TransformPoint(new Vector3(x, 0.65f, 12f));
            var dir = (b - a).normalized;
            bool hit = Physics.CapsuleCast(a, a + Vector3.up * 1.1f, 0.3f, dir, out var h, (b - a).magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore);
            sb.Append($"x={x}: {(hit ? "blocked by " + h.collider.name + " at z=" + g.transform.InverseTransformPoint(h.point).z.ToString("0.0") : "open")}; ");
        }
        var p = GameObject.Find("KU_Player");
        if (p) sb.Append($"player local={g.transform.InverseTransformPoint(p.transform.position)}");
        return sb.ToString();
    }
}
