// KU > Build Playable Campus
// Takes the dressed campus and makes it walkable: every building gets its data for walk-in interiors,
// entrances (steps, canopy, glass doors, department name board), street lamps and benches along the roads,
// a Karachi sky, post-processing, and the student player with HUD.  -> Assets/Scenes/KUCampus_Game.unity
using System;
using System.Collections.Generic;
using System.IO;
using KU;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace KU.EditorTools
{
    public static class KUGameBuilder
    {
        const string Source = "Assets/Scenes/KUCampus_Dressed.unity";
        const string Target = "Assets/Scenes/KUCampus_Game.unity";
        const string Gen = "Assets/KU/Generated/Game";
        const string DataPath = "Assets/KU/Data/ku_layout_unity.json";

        [Serializable] class Feature { public string name; public string kind; public int levels; public float[] pts; }
        [Serializable] class Place { public string name; public string kind; public float x; public float z; }
        [Serializable] class Layout { public float[] boundary; public Feature[] buildings; public Feature[] roads; public Feature[] areas; public Place[] places; }

        static Material textMat;
        static Font font;

        [MenuItem("KU/Build Playable Campus")]
        public static string Build()
        {
            try
            {
                EditorUtility.DisplayProgressBar("KU playable campus", "Opening dressed campus", 0.05f);
                Directory.CreateDirectory(Gen);
                var scene = EditorSceneManager.OpenScene(Source, OpenSceneMode.Single);
                var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(DataPath));
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                textMat = Mat("Text3D", Shader.Find("KU/Text3D"), Color.white);
                textMat.mainTexture = font.material.mainTexture;
                var kit = Kit();

                // The floating map labels were for planning only.
                var labels = GameObject.Find("KU_Labels"); if (labels) Object.DestroyImmediate(labels);
                foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None)) tm.GetComponent<MeshRenderer>().sharedMaterial = textMat;

                EditorUtility.DisplayProgressBar("KU playable campus", "Buildings and entrances", 0.2f);
                var buildings = GameObject.Find("KU_Campus/Buildings").transform;
                int count = 0, enterable = 0;
                var footprints = new List<Vector2[]>();
                foreach (Transform t in buildings)
                {
                    var b = Setup(t.gameObject, kit);
                    if (b == null) continue;
                    footprints.Add(b.footprint);
                    count++;
                    if (b.enterable) { enterable++; Entrances(b, kit); }
                }

                EditorUtility.DisplayProgressBar("KU playable campus", "Street lamps and benches", 0.5f);
                StreetProps(layout, footprints, kit);

                EditorUtility.DisplayProgressBar("KU playable campus", "Sky and light", 0.7f);
                Atmosphere();

                EditorUtility.DisplayProgressBar("KU playable campus", "Player", 0.85f);
                var player = Player(layout, footprints);
                var streamer = new GameObject("KU_Interiors").AddComponent<KUInteriorStreamer>();
                streamer.kit = kit; streamer.player = player.transform; streamer.plateFont = font; streamer.textMaterial = textMat;
                var hud = new GameObject("KU_HUD").AddComponent<KUHud>();
                hud.player = player; hud.streamer = streamer;

                EditorUtility.DisplayProgressBar("KU playable campus", "Real-world textures, sky and furniture", 0.92f);
                Debug.Log(KURealAssets.Apply());
                streamer.props = KURealAssets.Props();

                EditorSceneManager.SaveScene(scene, Target);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Target, true) };
                AssetDatabase.SaveAssets();
                var msg = $"KU playable campus: {count} buildings ({enterable} walk-in) -> {Target}";
                Debug.Log(msg);
                return msg;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        // ---------------- buildings ----------------

        static KUBuilding Setup(GameObject go, Material[] kit)
        {
            var mf = go.GetComponent<MeshFilter>(); var mr = go.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return null;
            var verts = mf.sharedMesh.vertices;
            if (verts.Length < 27 || verts.Length % 9 != 0) return null;
            int n = verts.Length / 9;                     // dresser layout: 8 wall/parapet verts per edge, then n roof verts
            var fp = new Vector2[n];
            for (int i = 0; i < n; i++) { var v = verts[verts.Length - n + i]; fp[i] = new Vector2(v.x, v.z); }
            var b = go.GetComponent<KUBuilding>();
            if (b == null) b = go.AddComponent<KUBuilding>();
            b.footprint = fp;
            b.height = verts[verts.Length - 1].y - 0.05f;
            b.displayName = go.name == "Building" ? "" : go.name;
            b.theme = KUBuilding.ThemeFor(b.displayName);
            b.facade = mr.sharedMaterials[0];
            b.roof = mr.sharedMaterials.Length > 1 ? mr.sharedMaterials[1] : kit[(int)Slot.Roof];
            float area = Mathf.Abs(KUGeo.SignedArea(fp));
            b.enterable = area >= 60f && area <= 12000f;
            return b;
        }

        static void Entrances(KUBuilding b, Material[] kit)
        {
            var stale = new List<GameObject>();
            foreach (Transform c in b.transform) if (c.name == "Entrance" || c.name == "DoorPanel") stale.Add(c.gameObject);
            foreach (var g in stale) Object.DestroyImmediate(g);
            var doors = KUInteriorBuilder.PlanDoors(b.footprint);
            var solid = new KUMeshBuilder((int)Slot.Count);
            var panel = new KUMeshBuilder((int)Slot.Count);
            foreach (var d in doors)
            {
                var q = KUGeo.Yaw(d.along);
                Vector3 At(float along, float y, float out_) { var p = d.pos + d.along * along + d.outward * out_; return new Vector3(p.x, y, p.y); }
                float w = KUInteriorBuilder.DoorW, h = KUInteriorBuilder.DoorH;
                solid.Box((int)Slot.Floor, At(0, 0.08f, 0.9f), new Vector3(w + 1.4f, 0.16f, 1.8f), q);           // landing
                solid.Box((int)Slot.Floor, At(0, 0.04f, 2.05f), new Vector3(w + 1.4f, 0.08f, 0.5f), q);          // step
                solid.Box((int)Slot.Plaster, At(0, h + 0.32f, 1.0f), new Vector3(w + 1.6f, 0.18f, 2.0f), q);      // canopy
                foreach (float s in new[] { -1f, 1f })
                    solid.Box((int)Slot.Plaster, At(s * (w * 0.5f + 0.6f), (h + 0.23f) * 0.5f, 1.85f), new Vector3(0.22f, h + 0.23f, 0.22f), q); // columns
                // closed glass doors shown from afar; hidden when the building is opened
                panel.Box((int)Slot.DarkWood, At(0, h * 0.5f, -0.02f), new Vector3(w, h, 0.06f), q);
                panel.Box((int)Slot.Glass, At(-w * 0.25f, h * 0.55f, 0.02f), new Vector3(w * 0.4f, h * 0.7f, 0.02f), q);
                panel.Box((int)Slot.Glass, At(w * 0.25f, h * 0.55f, 0.02f), new Vector3(w * 0.4f, h * 0.7f, 0.02f), q);

                if (!string.IsNullOrEmpty(b.displayName))
                {
                    string label = b.displayName.ToUpperInvariant();
                    float bw = Mathf.Clamp(label.Length * 0.24f + 0.8f, 3f, 11f);
                    solid.Box((int)Slot.Green, At(0, h + 0.95f, 1.95f), new Vector3(bw, 0.95f, 0.08f), q); // KU green board
                    var t = new GameObject("Entrance").transform; // text holder
                    t.SetParent(b.transform, false);
                    var tm = new GameObject("Sign").AddComponent<TextMesh>();
                    tm.transform.SetParent(t, false);
                    var face = d.pos + d.outward * 2.0f;
                    tm.transform.position = new Vector3(face.x, h + 0.95f, face.y);
                    tm.transform.rotation = Quaternion.LookRotation(new Vector3(-d.outward.x, 0, -d.outward.y));
                    tm.text = Wrap(label, 34); tm.font = font; tm.fontSize = 64; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                    tm.characterSize = label.Length > 34 ? 0.022f : 0.03f; tm.color = Color.white;
                    tm.GetComponent<MeshRenderer>().sharedMaterial = textMat;
                }
            }
            Attach(b.transform, "Entrance", solid.ToMesh(b.name + "_Entrance"), kit, true);
            Attach(b.transform, "DoorPanel", panel.ToMesh(b.name + "_Doors"), kit, false);
        }

        static string Wrap(string s, int max)
        {
            if (s.Length <= max) return s;
            int cut = s.LastIndexOf(' ', Mathf.Min(s.Length - 1, s.Length / 2 + 6));
            return cut > 0 ? s.Substring(0, cut) + "\n" + s.Substring(cut + 1) : s;
        }

        static void Attach(Transform parent, string name, Mesh mesh, Material[] kit, bool collider)
        {
            mesh.name = parent.name + "_" + name;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = kit;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
        }


        // ---------------- street lamps, benches, dustbins ----------------

        static void StreetProps(Layout l, List<Vector2[]> footprints, Material[] kit)
        {
            var old = GameObject.Find("KU_StreetProps"); if (old) Object.DestroyImmediate(old);
            var root = new GameObject("KU_StreetProps").transform;
            var chunks = new Dictionary<Vector2Int, KUMeshBuilder>();
            KUMeshBuilder Chunk(Vector2 p)
            {
                var k = new Vector2Int(Mathf.FloorToInt(p.x / 300f), Mathf.FloorToInt(p.y / 300f));
                if (!chunks.TryGetValue(k, out var m)) chunks[k] = m = new KUMeshBuilder((int)Slot.Count);
                return m;
            }
            var gateGo = GameObject.Find(KUMainGate.Name);
            Vector2 gateAt = gateGo ? new Vector2(gateGo.transform.position.x, gateGo.transform.position.z) : new Vector2(1e6f, 1e6f);
            bool Blocked(Vector2 p)
            {
                if ((p - gateAt).sqrMagnitude < 45f * 45f) return true; // keep the gate and its forecourt clear
                foreach (var f in footprints) if (KUGeo.Inside(p, f) || KUGeo.DistToEdges(p, f) < 1.5f) return true;
                return false;
            }
            var rng = new System.Random(1951);
            int lamps = 0, benches = 0;
            foreach (var r in l.roads)
            {
                float w;
                switch (r.kind)
                {
                    case "secondary": case "secondary_link": case "primary_link": w = 14f; break;
                    case "tertiary": w = 10f; break;
                    case "residential": w = 7f; break;
                    default: continue;
                }
                var pts = new List<Vector2>();
                for (int i = 0; i + 1 < r.pts.Length; i += 2) pts.Add(new Vector2(r.pts[i], r.pts[i + 1]));
                float carry = 0;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[i + 1]; float len = (b - a).magnitude; if (len < 0.1f) continue;
                    var d = (b - a) / len; var nrm = new Vector2(-d.y, d.x);
                    float spacing = w >= 10f ? 32f : 40f;
                    for (float s = spacing - carry; s < len; s += spacing)
                    {
                        var side = ((int)(s / spacing) % 2 == 0) ? 1f : -1f;
                        var p = a + d * s + nrm * side * (w * 0.5f + 1.3f);
                        if (Blocked(p)) continue;
                        Lamp(Chunk(p), p, -nrm * side); lamps++;
                        if (rng.NextDouble() < 0.25)
                        {
                            var bp = p + d * 4f + nrm * side * 0.6f;
                            if (!Blocked(bp)) { Bench(Chunk(bp), bp, d); benches++; }
                        }
                        if (rng.NextDouble() < 0.2)
                        {
                            var dp = p - d * 2.5f;
                            if (!Blocked(dp)) Chunk(dp).Box((int)Slot.Green, new Vector3(dp.x, 0.45f, dp.y), new Vector3(0.5f, 0.9f, 0.5f), KUGeo.Yaw(d));
                        }
                    }
                    carry = (carry + len) % spacing;
                }
            }
            foreach (var kv in chunks)
            {
                var mesh = kv.Value.ToMesh($"Props_{kv.Key.x}_{kv.Key.y}");
                var go = new GameObject($"Props {kv.Key}");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = kit;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
            }
            Debug.Log($"KU street props: {lamps} lamps, {benches} benches");
        }

        static void Lamp(KUMeshBuilder m, Vector2 p, Vector2 toRoad)
        {
            var q = KUGeo.Yaw(toRoad);
            Vector3 At(float f, float y) { var w = p + toRoad * f; return new Vector3(w.x, y, w.y); }
            m.Box((int)Slot.Plaster, At(0, 0.25f), new Vector3(0.35f, 0.5f, 0.35f), q);
            m.Box((int)Slot.Metal, At(0, 4.5f), new Vector3(0.12f, 9f, 0.12f), q);
            m.Box((int)Slot.Metal, At(0.8f, 8.95f), new Vector3(1.7f, 0.08f, 0.08f), q);
            m.Box((int)Slot.Metal, At(1.65f, 8.85f), new Vector3(0.6f, 0.14f, 0.28f), q);
            m.Box((int)Slot.Light, At(1.65f, 8.77f), new Vector3(0.5f, 0.03f, 0.22f), q);
        }

        static void Bench(KUMeshBuilder m, Vector2 p, Vector2 along)
        {
            var q = KUGeo.Yaw(along);
            m.Box((int)Slot.Plaster, new Vector3(p.x, 0.22f, p.y), new Vector3(1.9f, 0.44f, 0.5f), q, (int)Slot.Plaster);
            m.Box((int)Slot.Wood, new Vector3(p.x, 0.47f, p.y), new Vector3(1.9f, 0.06f, 0.5f), q);
        }

        // ---------------- sky, sun, post-processing ----------------

        static void Atmosphere()
        {
            var sky = Mat("Sky_Karachi", Shader.Find("Skybox/Procedural"), Color.white);
            sky.SetFloat("_SunDisk", 2); sky.DisableKeyword("_SUNDISK_NONE"); sky.DisableKeyword("_SUNDISK_SIMPLE"); sky.EnableKeyword("_SUNDISK_HIGH_QUALITY"); sky.SetFloat("_SunSize", 0.035f); sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 1.0f); sky.SetColor("_SkyTint", new Color(0.5f, 0.55f, 0.62f));
            sky.SetColor("_GroundColor", new Color(0.66f, 0.64f, 0.6f)); sky.SetFloat("_Exposure", 1.15f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.reflectionIntensity = 0.8f;

            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) sun = l;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(44f, -32f, 0f);
                sun.color = new Color(1f, 0.93f, 0.82f);
                sun.intensity = 2.1f;
                sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.88f;
                RenderSettings.sun = sun;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0011f;
            RenderSettings.fogColor = new Color(0.76f, 0.77f, 0.76f);

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = 140f;
                urp.shadowCascadeCount = 3;
                EditorUtility.SetDirty(urp);
                // Half-resolution, low-sample SSAO: keeps the soft corner shadows at a third of the cost.
                foreach (var feat in urp.rendererDataList[0].rendererFeatures)
                {
                    if (feat == null || !feat.GetType().Name.Contains("AmbientOcclusion")) continue;
                    var so = new SerializedObject(feat);
                    so.FindProperty("m_Settings.Downsample").boolValue = true;
                    var smp = so.FindProperty("m_Settings.Samples");
                    int low = Array.IndexOf(smp.enumNames, "Low"); if (low >= 0) smp.enumValueIndex = low;
                    var blur = so.FindProperty("m_Settings.BlurQuality");
                    int bl = Array.IndexOf(blur.enumNames, "Medium"); if (bl >= 0) blur.enumValueIndex = bl;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(feat);
                }
            }

            var old = GameObject.Find("KU_PostFX"); if (old) Object.DestroyImmediate(old);
            var vol = new GameObject("KU_PostFX").AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10;
            var profPath = $"{Gen}/KU_PostFX.asset";
            AssetDatabase.DeleteAsset(profPath);
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, profPath);
            var tone = prof.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.Override(0.2f); ca.contrast.Override(12f); ca.saturation.Override(-4f);
            var wb = prof.Add<WhiteBalance>(true); wb.temperature.Override(2f);
            var bloom = prof.Add<Bloom>(true); bloom.threshold.Override(1.05f); bloom.intensity.Override(0.35f); bloom.scatter.Override(0.6f);
            var vig = prof.Add<Vignette>(true); vig.intensity.Override(0.2f); vig.smoothness.Override(0.45f);
            foreach (var c in prof.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, prof); }
            EditorUtility.SetDirty(prof);
            vol.sharedProfile = prof;
            DynamicGI.UpdateEnvironment();
        }

        // ---------------- player ----------------

        static KUPlayer Player(Layout l, List<Vector2[]> footprints)
        {
            var old = GameObject.Find("KU_Player"); if (old) Object.DestroyImmediate(old);
            Vector2 spawn = new Vector2(42, -656);
            foreach (var p in l.places) if (p.name != null && p.name.Contains("Arts Lobby")) spawn = new Vector2(p.x, p.z);
            spawn = FreeSpot(spawn, footprints);

            var go = new GameObject("KU_Player") { layer = 2 };
            go.transform.position = new Vector3(spawn.x, 0.1f, spawn.y);
            // Start outside the main gate on the forecourt, looking at the gate (like arriving from University Road).
            var gate = GameObject.Find(KUMainGate.Name);
            if (gate != null)
            {
                go.transform.position = gate.transform.TransformPoint(new Vector3(-2f, 0.35f, -44f));
                go.transform.rotation = Quaternion.LookRotation(gate.transform.forward, Vector3.up);
            }
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.875f, 0); cc.stepOffset = 0.35f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f;
            var pl = go.AddComponent<KUPlayer>();
            pl.skin = Mat("P_Skin", null, new Color(0.62f, 0.45f, 0.33f));
            pl.shirt = Mat("P_Shirt", null, new Color(0.86f, 0.88f, 0.92f));
            pl.jeans = Mat("P_Jeans", null, new Color(0.18f, 0.24f, 0.38f));
            pl.hair = Mat("P_Hair", null, new Color(0.06f, 0.05f, 0.05f));
            pl.bag = Mat("P_Bag", null, new Color(0.2f, 0.22f, 0.2f));
            pl.shoes = Mat("P_Shoes", null, new Color(0.12f, 0.1f, 0.09f));

            var cam = Camera.main;
            if (cam == null) { var cgo = new GameObject("Main Camera") { tag = "MainCamera" }; cam = cgo.AddComponent<Camera>(); cgo.AddComponent<AudioListener>(); }
            cam.nearClipPlane = 0.08f; cam.farClipPlane = 3500f; cam.fieldOfView = 62f;
            cam.transform.position = go.transform.position + go.transform.rotation * new Vector3(0, 2.2f, -3.5f);
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            pl.cam = cam;
            if (cam.GetComponent<KUQuality>() == null) cam.gameObject.AddComponent<KUQuality>();
            return pl;
        }

        static Vector2 FreeSpot(Vector2 near, List<Vector2[]> footprints)
        {
            for (float r = 0; r < 60f; r += 2f)
                for (int a = 0; a < 16; a++)
                {
                    var p = near + new Vector2(Mathf.Cos(a * Mathf.PI / 8f), Mathf.Sin(a * Mathf.PI / 8f)) * r;
                    bool ok = true;
                    foreach (var f in footprints) if (KUGeo.Inside(p, f) || KUGeo.DistToEdges(p, f) < 3f) { ok = false; break; }
                    if (ok) return p;
                }
            return near;
        }

        // ---------------- interior kit materials ----------------

        static Material[] Kit()
        {
            var k = new Material[(int)Slot.Count];
            k[(int)Slot.Plaster] = TexMat("I_Plaster", Noise(new Color(0.93f, 0.9f, 0.8f), 0.04f, 1), 0.05f);
            k[(int)Slot.Dado] = TexMat("I_Dado", Noise(new Color(0.6f, 0.7f, 0.64f), 0.04f, 4), 0.45f);
            k[(int)Slot.Floor] = TexMat("I_Terrazzo", Terrazzo(), 0.45f);
            k[(int)Slot.Ceiling] = TexMat("I_Ceiling", Noise(new Color(0.93f, 0.92f, 0.89f), 0.03f, 2), 0.02f);
            k[(int)Slot.Wood] = TexMat("I_Wood", WoodTex(new Color(0.62f, 0.44f, 0.27f)), 0.3f);
            k[(int)Slot.Metal] = Mat("I_Metal", null, new Color(0.55f, 0.57f, 0.6f), 0.55f, 0.6f);
            k[(int)Slot.Whiteboard] = Mat("I_Whiteboard", null, new Color(0.96f, 0.96f, 0.95f), 0.8f);
            k[(int)Slot.Plastic] = Mat("I_Plastic", null, new Color(0.16f, 0.28f, 0.55f), 0.35f);
            k[(int)Slot.Books] = TexMat("I_Books", BooksTex(), 0.15f);
            k[(int)Slot.Screen] = Mat("I_Screen", null, new Color(0.03f, 0.04f, 0.06f), 0.9f, 0, new Color(0.08f, 0.22f, 0.45f) * 1.4f);
            k[(int)Slot.Glass] = Mat("I_Daylight", null, new Color(0.75f, 0.85f, 0.95f), 0.9f, 0, new Color(0.85f, 0.92f, 1f) * 1.6f);
            k[(int)Slot.Light] = Mat("I_TubeLight", null, Color.white, 0.5f, 0, Color.white * 3.5f);
            k[(int)Slot.Cork] = TexMat("I_Cork", Noise(new Color(0.62f, 0.45f, 0.3f), 0.18f, 3), 0.05f);
            k[(int)Slot.LabTop] = Mat("I_LabTop", null, new Color(0.08f, 0.08f, 0.09f), 0.7f);
            k[(int)Slot.DarkWood] = TexMat("I_DarkWood", WoodTex(new Color(0.33f, 0.21f, 0.13f)), 0.35f);
            k[(int)Slot.Facade] = Mat("I_Facade", null, new Color(0.87f, 0.77f, 0.63f));
            k[(int)Slot.Roof] = Mat("I_Roof", null, new Color(0.59f, 0.57f, 0.53f));
            k[(int)Slot.Fabric] = Mat("I_Fabric", null, new Color(0.45f, 0.14f, 0.13f), 0.1f);
            k[(int)Slot.Green] = Mat("I_KUGreen", null, new Color(0.08f, 0.36f, 0.2f), 0.3f);
            return k;
        }

        static Material Mat(string name, Shader sh, Color c, float smooth = 0.2f, float metal = 0f, Color? emission = null)
        {
            var path = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            sh = sh != null ? sh : GraphicsSettings.currentRenderPipeline.defaultShader;
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != sh) m.shader = sh;
            m.enableInstancing = true;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material TexMat(string name, Texture2D tex, float smooth)
        {
            var texPath = $"{Gen}/{name}_tex.asset";
            AssetDatabase.DeleteAsset(texPath);
            AssetDatabase.CreateAsset(tex, texPath);
            var m = Mat(name, null, Color.white, smooth);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            return m;
        }

        static Texture2D NewTex(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };

        static float H(int x, int y, int s) { unchecked { int h = x * 374761393 + y * 668265263 + s * 1013904223; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

        static Texture2D Noise(Color c, float amt, int seed)
        {
            const int N = 128; var t = NewTex(N, N); var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { var v = c * (1f - amt + (H(x, y, seed) * 0.5f + H(x / 8, y / 8, seed + 1) * 0.5f) * amt * 2f); v.a = 1; px[y * N + x] = v; }
            t.SetPixels(px); t.Apply(true); return t;
        }

        // Grey terrazzo with chips and a darker border line every tile (1.2 m), as in KU corridors.
        static Texture2D Terrazzo()
        {
            const int N = 256; var t = NewTex(N, N); var px = new Color[N * N];
            var baseC = new Color(0.72f, 0.7f, 0.66f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var c = baseC * (0.94f + H(x / 16, y / 16, 4) * 0.08f);
                    float chip = H(x / 2, y / 2, 5);
                    if (chip > 0.93f) c = new Color(0.25f, 0.24f, 0.23f);
                    else if (chip > 0.87f) c = new Color(0.9f, 0.88f, 0.84f);
                    else if (chip > 0.83f) c = new Color(0.55f, 0.42f, 0.35f);
                    if (x < 2 || y < 2) c = new Color(0.45f, 0.43f, 0.4f);
                    c.a = 1; px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        static Texture2D WoodTex(Color c)
        {
            // Smooth, seamless grain (wavy growth lines + long fibres), no blocky cells when seen up close.
            const int N = 256; var t = NewTex(N, N); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float warp = SN(x / 64f, y / 32f, 4, 8, 6) * 10f + SN(x / 16f, y / 16f, 16, 16, 9) * 2f;
                    float g = Mathf.Sin((y + warp) * 0.42f) * 0.5f + 0.5f;
                    float fibre = SN(x / 32f, y, 8, N, 7);
                    float knot = SN(x / 128f, y / 128f, 2, 2, 5);
                    var v = c * (0.8f + g * 0.16f + fibre * 0.08f + knot * 0.06f); v.a = 1; px[y * N + x] = v;
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        // Smooth periodic value noise; px, py are the lattice periods so the texture tiles.
        static float SN(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int a0 = ((x0 % px) + px) % px, b0 = ((y0 % py) + py) % py, a1 = (a0 + 1) % px, b1 = (b0 + 1) % py;
            return Mathf.Lerp(Mathf.Lerp(H(a0, b0, seed), H(a1, b0, seed), fx), Mathf.Lerp(H(a0, b1, seed), H(a1, b1, seed), fx), fy);
        }

        static Texture2D BooksTex()
        {
            const int N = 256; var t = NewTex(N, N); var px = new Color[N * N];
            Color[] cols = { new Color(0.55f, 0.12f, 0.1f), new Color(0.1f, 0.22f, 0.45f), new Color(0.12f, 0.35f, 0.18f), new Color(0.75f, 0.62f, 0.3f), new Color(0.3f, 0.2f, 0.12f), new Color(0.85f, 0.82f, 0.75f), new Color(0.2f, 0.2f, 0.22f) };
            int x0 = 0;
            while (x0 < N)
            {
                int w = 4 + (int)(H(x0, 0, 8) * 7); var col = cols[(int)(H(x0, 1, 9) * cols.Length) % cols.Length] * (0.8f + H(x0, 2, 10) * 0.35f);
                int top = (int)(N * (0.72f + H(x0, 3, 11) * 0.26f));
                for (int x = x0; x < Mathf.Min(N, x0 + w); x++)
                    for (int y = 0; y < N; y++)
                    {
                        var c = y < top ? col : new Color(0.1f, 0.08f, 0.07f);
                        if (y < top && (y == top / 3 || y == top / 3 + 2)) c = new Color(0.85f, 0.75f, 0.4f);
                        if (x == x0) c *= 0.6f;
                        c.a = 1; px[y * N + x] = c;
                    }
                x0 += w;
            }
            t.SetPixels(px); t.Apply(true); return t;
        }
    }
}
