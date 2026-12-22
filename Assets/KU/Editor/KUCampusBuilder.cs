// Builds a block-out of the University of Karachi campus from OpenStreetMap data.
// Map data © OpenStreetMap contributors (ODbL). Units: metres, x = east, z = north.
// Menu: KU > Build Campus Blockout
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace KU.EditorTools
{
    public static class KUCampusBuilder
    {
        const string DataPath = "Assets/KU/Data/ku_layout_unity.json";
        const string MaterialDir = "Assets/KU/Materials";
        const string ScenePath = "Assets/Scenes/KUCampus.unity";
        const float StoreyHeight = 3.6f;

        [Serializable] class Feature { public string name; public string kind; public int levels; public float[] pts; }
        [Serializable] class Place { public string name; public string kind; public float x; public float z; }
        [Serializable] class Layout { public float[] boundary; public Feature[] buildings; public Feature[] roads; public Feature[] areas; public Place[] places; }

        [MenuItem("KU/Build Campus Blockout")]
        public static void Build()
        {
            var json = File.ReadAllText(DataPath);
            var layout = JsonUtility.FromJson<Layout>(json);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var root = new GameObject("KU_Campus");

            var mGround = Mat("Ground", new Color(0.80f, 0.74f, 0.60f));
            var mOutside = Mat("Outside", new Color(0.55f, 0.52f, 0.46f));
            var mMainRoad = Mat("Road_Main", new Color(0.22f, 0.22f, 0.24f));
            var mRoad = Mat("Road", new Color(0.33f, 0.33f, 0.35f));
            var mPath = Mat("Footpath", new Color(0.70f, 0.62f, 0.48f));
            var mGreen = Mat("Green", new Color(0.42f, 0.62f, 0.30f));
            var mField = Mat("SportsField", new Color(0.36f, 0.58f, 0.28f));
            var mBuilding = Mat("Building", new Color(0.86f, 0.80f, 0.68f));
            var mNamed = Mat("Building_Named", new Color(0.80f, 0.45f, 0.32f));
            var mMarker = Mat("Marker", new Color(0.15f, 0.45f, 0.85f));

            // Ground: the campus boundary polygon, plus a wide plain around it.
            var boundary = ToPoints(layout.boundary);
            var ground = MakeGameObject("Ground", root.transform, FlatMesh(boundary, 0f), mGround, true);
            var outside = GameObject.CreatePrimitive(PrimitiveType.Plane);
            outside.name = "Surroundings";
            outside.transform.SetParent(root.transform);
            outside.transform.position = new Vector3(0, -0.05f, 0);
            outside.transform.localScale = new Vector3(600, 1, 600);
            outside.GetComponent<MeshRenderer>().sharedMaterial = mOutside;
            MakeGameObject("Boundary_Wall", root.transform, WallLoop(boundary, 2.5f, 0.4f), mOutside, true);

            var areasRoot = Child(root, "Areas");
            foreach (var a in layout.areas)
            {
                var k = a.kind ?? "";
                var mat = (k.Contains("pitch") || k.Contains("bleachers") || k.Contains("sports")) ? mField : mGreen;
                MakeGameObject(Label(a.name, k), areasRoot, FlatMesh(ToPoints(a.pts), 0.03f), mat, false);
            }

            var roadsRoot = Child(root, "Roads");
            foreach (var r in layout.roads)
            {
                float w; Material mat; float y;
                switch (r.kind)
                {
                    case "secondary": case "secondary_link": case "primary_link": w = 14f; mat = mMainRoad; y = 0.08f; break;
                    case "tertiary": w = 10f; mat = mMainRoad; y = 0.075f; break;
                    case "residential": w = 7f; mat = mRoad; y = 0.07f; break;
                    case "service": w = 5f; mat = mRoad; y = 0.065f; break;
                    case "pedestrian": w = 4f; mat = mPath; y = 0.06f; break;
                    default: w = 2f; mat = mPath; y = 0.055f; break; // footway
                }
                var pts = ToPoints(r.pts);
                if (pts.Count < 2) continue;
                MakeGameObject(Label(r.name, r.kind), roadsRoot, StripMesh(pts, w, y), mat, false);
            }

            var buildingsRoot = Child(root, "Buildings");
            foreach (var b in layout.buildings)
            {
                var pts = ToPoints(b.pts);
                if (pts.Count < 3) continue;
                float h = Mathf.Max(1, b.levels) * StoreyHeight;
                bool named = !string.IsNullOrEmpty(b.name);
                var go = MakeGameObject(named ? b.name : "Building_" + b.kind, buildingsRoot, Extrude(pts, h), named ? mNamed : mBuilding, true);
                go.isStatic = true;
                if (named) AddLabel(go.transform, b.name, Centroid(pts), h + 6f);
            }

            var placesRoot = Child(root, "Places");
            foreach (var p in layout.places)
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = p.name;
                marker.transform.SetParent(placesRoot);
                marker.transform.position = new Vector3(p.x, 6f, p.z);
                marker.transform.localScale = new Vector3(3f, 6f, 3f);
                marker.GetComponent<MeshRenderer>().sharedMaterial = mMarker;
                UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
                AddLabel(marker.transform, p.name, new Vector2(p.x, p.z), 20f);
            }

            // Overhead camera so the whole campus is visible when the scene opens.
            var cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = new Vector3(0, 2600f, -1200f);
                cam.transform.rotation = Quaternion.Euler(65f, 0f, 0f);
                cam.farClipPlane = 8000f;
            }
            var sun = UnityEngine.Object.FindFirstObjectByType<Light>();
            if (sun != null) sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"KU campus built: {layout.buildings.Length} buildings, {layout.roads.Length} roads, {layout.areas.Length} areas, {layout.places.Length} places -> {ScenePath}");
        }

        // ---------- helpers ----------
        static string Label(string name, string kind) => string.IsNullOrEmpty(name) ? kind : name;

        static Transform Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform);
            return go.transform;
        }

        static Material Mat(string name, Color c)
        {
            Directory.CreateDirectory(MaterialDir);
            var path = $"{MaterialDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = GraphicsSettings.currentRenderPipeline != null
                    ? GraphicsSettings.currentRenderPipeline.defaultShader
                    : Shader.Find("Standard");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject MakeGameObject(string name, Transform parent, Mesh mesh, Material mat, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static void AddLabel(Transform parent, string text, Vector2 xz, float y)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, true);
            go.transform.position = new Vector3(xz.x, y, xz.y);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // readable from above
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = 1.2f;
            tm.fontSize = 48;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = Color.white;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) { tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
        }

        static List<Vector2> ToPoints(float[] f)
        {
            var list = new List<Vector2>();
            if (f == null) return list;
            for (int i = 0; i + 1 < f.Length; i += 2)
            {
                var p = new Vector2(f[i], f[i + 1]);
                if (list.Count == 0 || (list[list.Count - 1] - p).sqrMagnitude > 0.0001f) list.Add(p);
            }
            return list;
        }

        static Vector2 Centroid(List<Vector2> p)
        {
            var s = Vector2.zero; foreach (var v in p) s += v; return s / p.Count;
        }

        static float SignedArea(List<Vector2> p)
        {
            float a = 0;
            for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.x * v.y - v.x * u.y; }
            return a * 0.5f;
        }

        // Ear-clipping triangulation; returns indices into p.
        static List<int> Triangulate(List<Vector2> p)
        {
            var tris = new List<int>();
            int n = p.Count;
            if (n < 3) return tris;
            var idx = new List<int>();
            bool ccw = SignedArea(p) > 0;
            for (int i = 0; i < n; i++) idx.Add(ccw ? i : n - 1 - i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 a = p[ia], b = p[ib], c = p[ic];
                    float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (cross <= 1e-6f) continue; // reflex or degenerate
                    bool inside = false;
                    foreach (var j in idx)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        if (PointInTri(p[j], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    tris.Add(ia); tris.Add(ib); tris.Add(ic);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break; // self-intersecting outline: fall back to a fan below
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            else for (int i = 1; i + 1 < idx.Count; i++) { tris.Add(idx[0]); tris.Add(idx[i]); tris.Add(idx[i + 1]); }
            return tris;
        }

        static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        // Adds triangle (a,b,c) so that its face normal points along `wanted`.
        static void AddTri(List<int> t, List<Vector3> v, int a, int b, int c, Vector3 wanted)
        {
            var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(n, wanted) >= 0) { t.Add(a); t.Add(b); t.Add(c); } else { t.Add(a); t.Add(c); t.Add(b); }
        }

        static Mesh NewMesh(List<Vector3> v, List<int> t)
        {
            var m = new Mesh { indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh FlatMesh(List<Vector2> p, float y)
        {
            var v = new List<Vector3>(); foreach (var q in p) v.Add(new Vector3(q.x, y, q.y));
            var t = new List<int>(); var tri = Triangulate(p);
            for (int i = 0; i < tri.Count; i += 3) AddTri(t, v, tri[i], tri[i + 1], tri[i + 2], Vector3.up);
            return NewMesh(v, t);
        }

        static Mesh Extrude(List<Vector2> p, float h)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            bool ccw = SignedArea(p) > 0;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                var d = b - a;
                var outward = ccw ? new Vector3(d.y, 0, -d.x) : new Vector3(-d.y, 0, d.x);
                int s = v.Count;
                v.Add(new Vector3(a.x, 0, a.y)); v.Add(new Vector3(b.x, 0, b.y));
                v.Add(new Vector3(b.x, h, b.y)); v.Add(new Vector3(a.x, h, a.y));
                AddTri(t, v, s, s + 1, s + 2, outward); AddTri(t, v, s, s + 2, s + 3, outward);
            }
            int roof = v.Count; foreach (var q in p) v.Add(new Vector3(q.x, h, q.y));
            var tri = Triangulate(p);
            for (int i = 0; i < tri.Count; i += 3) AddTri(t, v, roof + tri[i], roof + tri[i + 1], roof + tri[i + 2], Vector3.up);
            return NewMesh(v, t);
        }

        static Mesh StripMesh(List<Vector2> p, float width, float y)
        {
            var v = new List<Vector3>(); var t = new List<int>(); float hw = width * 0.5f;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 dir = i == 0 ? p[1] - p[0] : i == p.Count - 1 ? p[i] - p[i - 1] : (p[i + 1] - p[i - 1]);
                dir.Normalize(); var side = new Vector2(-dir.y, dir.x) * hw;
                v.Add(new Vector3(p[i].x + side.x, y, p[i].y + side.y));
                v.Add(new Vector3(p[i].x - side.x, y, p[i].y - side.y));
                if (i > 0) { int s = (i - 1) * 2; AddTri(t, v, s, s + 1, s + 3, Vector3.up); AddTri(t, v, s, s + 3, s + 2, Vector3.up); }
            }
            return NewMesh(v, t);
        }

        static Mesh WallLoop(List<Vector2> p, float h, float thick)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count]; var d = (b - a).normalized; var s2 = new Vector2(-d.y, d.x) * thick * 0.5f;
                int s = v.Count;
                v.Add(new Vector3(a.x + s2.x, 0, a.y + s2.y)); v.Add(new Vector3(b.x + s2.x, 0, b.y + s2.y));
                v.Add(new Vector3(b.x + s2.x, h, b.y + s2.y)); v.Add(new Vector3(a.x + s2.x, h, a.y + s2.y));
                v.Add(new Vector3(a.x - s2.x, 0, a.y - s2.y)); v.Add(new Vector3(b.x - s2.x, 0, b.y - s2.y));
                v.Add(new Vector3(b.x - s2.x, h, b.y - s2.y)); v.Add(new Vector3(a.x - s2.x, h, a.y - s2.y));
                var o = new Vector3(s2.x, 0, s2.y);
                AddTri(t, v, s, s + 1, s + 2, o); AddTri(t, v, s, s + 2, s + 3, o);
                AddTri(t, v, s + 4, s + 5, s + 6, -o); AddTri(t, v, s + 4, s + 6, s + 7, -o);
                AddTri(t, v, s + 3, s + 2, s + 6, Vector3.up); AddTri(t, v, s + 3, s + 6, s + 7, Vector3.up);
            }
            return NewMesh(v, t);
        }
    }
}
