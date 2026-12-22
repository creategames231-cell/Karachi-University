// Agent helper: first-person look from a point toward a pitch/yaw.
using UnityEngine;
using KU;
public static class Look
{
    public static string At(float x, float z, float yaw, float pitch, bool fp)
    {
        Object.FindFirstObjectByType<KUPlayer>().Teleport(new Vector3(x, 0.15f, z), yaw, pitch, fp);
        return "ok";
    }
    public static string Player() { var p = Object.FindFirstObjectByType<KUPlayer>().transform.position; return p.ToString(); }
}
