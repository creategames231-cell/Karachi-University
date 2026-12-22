// Agent helper (not part of the game): renders views of the open scene to PNG files in Screenshots/.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Shots
{
    public static string Open(string scene)
    {
        EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
        return EditorSceneManager.GetActiveScene().name;
    }

    // views: "name:x,y,z:lookx,looky,lookz;..."
    public static string Render(string views, int w, int h)
    {
        Directory.CreateDirectory("Screenshots");
        var go = new GameObject("__AgentCam");
        go.hideFlags = HideFlags.HideAndDontSave;
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 60; cam.nearClipPlane = 0.1f; cam.farClipPlane = 4000;
        var main = Camera.main;
        if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
        var urp = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        urp.renderPostProcessing = true; urp.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var outList = "";
        foreach (var v in views.Split(';'))
        {
            if (string.IsNullOrWhiteSpace(v)) continue;
            var p = v.Split(':');
            var a = Vec(p[1]); var b = Vec(p[2]);
            go.transform.position = a; go.transform.LookAt(b);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
            var path = "Screenshots/" + p[0] + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            outList += path + " ";
        }
        cam.targetTexture = null; Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        return outList;
    }

    static Vector3 Vec(string s) { var c = s.Split(','); return new Vector3(float.Parse(c[0]), float.Parse(c[1]), float.Parse(c[2])); }
}
