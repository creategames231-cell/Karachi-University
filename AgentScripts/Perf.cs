// Agent helper: toggles heavy features in Play Mode to see what costs frame time.
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Perf
{
    public static async System.Threading.Tasks.Task<string> Fps()
    {
        int frames = 0; float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 2f) { await System.Threading.Tasks.Task.Yield(); frames = Time.frameCount; }
        int f0 = frames; t0 = Time.realtimeSinceStartup; float start = Time.frameCount;
        while (Time.realtimeSinceStartup - t0 < 3f) await System.Threading.Tasks.Task.Yield();
        return $"{(Time.frameCount - start) / 3f:F1} fps, screen {Screen.width}x{Screen.height}";
    }

    public static string Trees(bool on)
    {
        int n = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.transform.parent != null && r.transform.parent.name.Contains("Trees")) { r.enabled = on; n++; }
        return $"tree renderers {n} -> {on}";
    }

    public static string Shadows(float dist)
    {
        var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        urp.shadowDistance = dist; return "shadow distance " + dist;
    }

    public static string Info()
    {
        var rs = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        long tris = 0; foreach (var r in rs) { var f = r.GetComponent<MeshFilter>(); if (f && f.sharedMesh) tris += f.sharedMesh.triangles.LongLength / 3; }
        var groups = rs.GroupBy(r => r.transform.parent ? r.transform.parent.name : "(root)").OrderByDescending(g => g.Count()).Take(8).Select(g => $"{g.Key}:{g.Count()}");
        return $"renderers {rs.Length}, tris {tris}; " + string.Join(", ", groups);
    }
}
public static class Perf2
{
    public static string Gpu() => $"{SystemInfo.graphicsDeviceName} | {SystemInfo.graphicsMemorySize} MB | {SystemInfo.graphicsDeviceType} | CPU {SystemInfo.processorType} | RAM {SystemInfo.systemMemorySize}";
    public static string Scale(float s) { var urp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; urp.renderScale = s; return "scale " + s; }
    public static string Ssao(bool on)
    {
        var urp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        var data = urp.rendererDataList[0];
        foreach (var f in data.rendererFeatures) if (f != null && f.GetType().Name.Contains("Ambient")) f.SetActive(on);
        return "ssao " + on;
    }
}
