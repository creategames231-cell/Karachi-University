// Phase 1 "dressed" University of Karachi campus, styled from the reference photos in OneDrive\KU\locations.
// Facade textures are generated procedurally (no photo pixels are used), colours picked from the photos.
// Map data © OpenStreetMap contributors (ODbL). Units: metres, x = east, z = north.
// Menu: KU > Build Campus (Dressed)  -> Assets/Scenes/KUCampus_Dressed.unity
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace KU.EditorTools
{
    public static class KUCampusDresser
    {
        const string DataPath = "Assets/KU/Data/ku_layout_unity.json";
        const string GenDir = "Assets/KU/Generated";
        const string ScenePath = "Assets/Scenes/KUCampus_Dressed.unity";
        const float Storey = 3.6f;
        const float Bay = 3.2f;

        [Serializable] class Feature { public string name; public string kind; public int levels; public float[] pts; }
        [Serializable] class Place { public string name; public string kind; public float x; public float z; }
        [Serializable] class Layout { public float[] boundary; public Feature[] buildings; public Feature[] roads; public Feature[] areas; public Place[] places; }

        enum Pattern { Punched, Ribbon, Jaali, Brick, Columns }

        class Style
        {
            public string id; public Color wall; public Color glass; public Color trim; public Pattern pattern;
            public Material mat;
            public Style(string id, Color wall, Color glass, Color trim, Pattern p) { this.id = id; this.wall = wall; this.glass = glass; this.trim = trim; pattern = p; }
        }

        static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        // Colours sampled by eye from the reference photos.
        static readonly Style Sandstone = new Style("Sandstone", C(222, 196, 160), C(40, 52, 60), C(196, 160, 120), Pattern.Punched);   // Public Admin, Admin block
        static readonly Style PinkBeige = new Style("PinkBeige", C(214, 170, 150), C(35, 40, 45), C(150, 95, 85), Pattern.Punched);     // Pharmacy
        static readonly Style WhiteOld = new Style("WhiteOld", C(226, 222, 210), C(45, 50, 55), C(170, 165, 150), Pattern.Ribbon);      // Islamic History, Library, Criminology
        static readonly Style YellowBrick = new Style("YellowBrick", C(205, 170, 105), C(45, 40, 35), C(160, 125, 75), Pattern.Brick); // Arts faculty, Social Work, Statistics
        static readonly Style CreamJaali = new Style("CreamJaali", C(232, 220, 190), C(60, 45, 35), C(120, 70, 40), Pattern.Jaali);     // Geography
        static readonly Style CreamClassic = new Style("CreamClassic", C(230, 214, 178), C(30, 30, 35), C(245, 235, 210), Pattern.Columns); // UBIT
        static readonly Style Concrete = new Style("Concrete", C(205, 198, 186), C(40, 45, 50), C(170, 162, 150), Pattern.Ribbon);      // Teacher Education
        static readonly Style LawYellow = new Style("LawYellow", C(236, 216, 160), C(30, 30, 30), C(250, 245, 235), Pattern.Columns);  // School of Law
        static Style[] AllStyles => new[] { Sandstone, PinkBeige, WhiteOld, YellowBrick, CreamJaali, CreamClassic, Concrete, LawYellow };

        // Which real buildings get which look (matched against building names and nearby place names).
        static readonly (string key, Style style)[] NamedStyles =
        {
            ("pharmacy", PinkBeige), ("geography", CreamJaali), ("library", WhiteOld), ("ubit", CreamClassic),
            ("education", Concrete), ("islamic history", WhiteOld), ("criminology", WhiteOld), ("arts", YellowBrick),
            ("urdu", YellowBrick), ("psychology", YellowBrick), ("political", YellowBrick), ("social work", YellowBrick),
            ("administration", Sandstone), ("commerce", Sandstone), ("zoology", WhiteOld), ("microbiology", WhiteOld),
            ("mass communication", WhiteOld), ("visual studies", WhiteOld), ("law", LawYellow),
        };

        static Material mRoof, mGround, mOutside, mAsphalt, mAsphaltMain, mPath, mKerb, mGreen, mField, mTrunk, mLeaves, mLeavesDark,
            mMarble, mWhite, mGateBody, mGatePanel, mSignBoard, mBusWhite, mBusGreen, mGlass, mStone, mBlackWall;

        [MenuItem("KU/Build Campus (Dressed)")]
        public static void Build()
        {
            try
            {
                EditorUtility.DisplayProgressBar("KU campus", "Reading map data", 0.05f);
                var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(DataPath));
                Directory.CreateDirectory(GenDir);
                MakeMaterials();
                KUTrees.Materials(mTrunk, mLeaves, mLeavesDark);

                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                var root = new GameObject("KU_Campus");
                var labels = new GameObject("KU_Labels");
                var boundary = ToPoints(layout.boundary);

                // Ground
                Make("Ground", root.transform, FlatMesh(boundary, 0f, 12f), new[] { mGround }, true);
                var outside = GameObject.CreatePrimitive(PrimitiveType.Plane);
                outside.name = "Surroundings";
                outside.transform.SetParent(root.transform);
                outside.transform.position = new Vector3(0, -0.05f, 0);
                outside.transform.localScale = new Vector3(600, 1, 600);
                outside.GetComponent<MeshRenderer>().sharedMaterial = mOutside;
                // Main gate where the main road crosses the boundary; the wall is cut around it.
                var mainRoad = RoadFromEnd(layout, new Vector2(-170, -1440));
                Vector2 gateC = default, gateIn = default;
                bool hasGate = mainRoad != null && KUMainGate.Locate(mainRoad, boundary, out gateC, out gateIn);
                Make("Boundary_Wall", root.transform, WallLoop(boundary, 2.4f, 0.35f, hasGate ? gateC : (Vector2?)null, KUMainGate.GapRadius), new[] { mStone }, true);

                // Green areas and pitches
                EditorUtility.DisplayProgressBar("KU campus", "Gardens and grounds", 0.12f);
                var areasRoot = Child(root.transform, "Areas");
                foreach (var a in layout.areas)
                {
                    var k = a.kind ?? "";
                    bool field = k.Contains("pitch") || k.Contains("bleachers") || k.Contains("sports");
                    Make(Nz(a.name, k), areasRoot, FlatMesh(ToPoints(a.pts), 0.03f, 6f), new[] { field ? mField : mGreen }, false);
                }

                // Roads, with yellow/black kerbs on the main roads (as in the photos)
                EditorUtility.DisplayProgressBar("KU campus", "Roads", 0.2f);
                var roadsRoot = Child(root.transform, "Roads");
                var roadSegs = new List<RoadSeg>();
                foreach (var r in layout.roads)
                {
                    var pts = ToPoints(r.pts);
                    if (pts.Count < 2) continue;
                    RoadSpec(r.kind, out float w, out Material mat, out float y, out bool kerb);
                    var go = Make(Nz(r.name, r.kind), roadsRoot, Strip(pts, 0f, w, y, 6f), new[] { mat }, false);
                    if (kerb)
                    {
                        Make("Kerb_L", go.transform, KerbStrip(pts, w * 0.5f + 0.25f, 0.5f, 0.18f), new[] { mKerb }, false);
                        Make("Kerb_R", go.transform, KerbStrip(pts, -(w * 0.5f + 0.25f), 0.5f, 0.18f), new[] { mKerb }, false);
                    }
                    for (int i = 0; i + 1 < pts.Count; i++) roadSegs.Add(new RoadSeg { a = pts[i], b = pts[i + 1], half = w * 0.5f, kind = r.kind });
                }

                // Landmark spots (so ordinary buildings there are skipped)
                Vector2 mosqueAt = PlacePos(layout, "Masjid Abu Bakar", new Vector2(-28, -448));
                Vector2 depotAt = PlacePos(layout, "Shuttle Depot", new Vector2(-145, -232));

                // Buildings
                var bRoot = Child(root.transform, "Buildings");
                var footprints = new List<List<Vector2>>();
                var rng = new Random(1951); // KU founded 1951
                int bi = 0;
                foreach (var b in layout.buildings)
                {
                    if (++bi % 25 == 0) EditorUtility.DisplayProgressBar("KU campus", "Buildings", 0.25f + 0.3f * bi / layout.buildings.Length);
                    var pts = ToPoints(b.pts);
                    if (pts.Count < 3) continue;
                    var c = Centroid(pts);
                    if ((c - mosqueAt).magnitude < 35f) continue; // replaced by the mosque landmark
                    footprints.Add(pts);
                    string name = !string.IsNullOrEmpty(b.name) ? b.name : NearestPlaceName(layout, c, pts, 45f);
                    var style = PickStyle(name, rng);
                    float h = Mathf.Max(1, b.levels) * Storey;
                    var go = Make(Nz(name, "Building"), bRoot, Building(pts, h, out _), new[] { style.mat, mRoof }, true);
                    go.isStatic = true;
                    if (!string.IsNullOrEmpty(name)) AddLabel(labels.transform, name, c, h + 6f);
                    if (name != null && name.IndexOf("UBIT", StringComparison.OrdinalIgnoreCase) >= 0) AddDome(go.transform, c, h, 7f);
                    if (name != null && name.IndexOf("library", StringComparison.OrdinalIgnoreCase) >= 0 && name.IndexOf("Karachi", StringComparison.OrdinalIgnoreCase) >= 0)
                        AddRoofSign(go.transform, pts, h, "DR. MAHMUD HUSAIN LIBRARY");
                }

                // Landmarks
                EditorUtility.DisplayProgressBar("KU campus", "Landmarks", 0.6f);
                var lRoot = Child(root.transform, "Landmarks");
                if (hasGate) KUMainGate.Build(lRoot, gateC, gateIn, boundary, mainRoad, mAsphaltMain, mLeavesDark);
                if (GateSpot(layout, new Vector2(-1415, -998), out var gp, out var gd)) MainGate(lRoot, gp, gd, "Maskan Gate", false);
                if (GateSpot(layout, new Vector2(-721, 562), out gp, out gd)) MainGate(lRoot, gp, gd, "North Gate", false);
                Mosque(lRoot, mosqueAt);
                AddLabel(labels.transform, "Jamia Masjid Abu Bakar", mosqueAt, 42f);
                Buses(lRoot, depotAt, roadSegs, footprints);

                // Trees: neem-lined roads and scattered greenery, like the photos
                EditorUtility.DisplayProgressBar("KU campus", "Trees", 0.7f);
                Trees(root.transform, layout, boundary, roadSegs, footprints, mosqueAt);

                // Place markers (named spots without a building)
                foreach (var p in layout.places)
                    if (!string.IsNullOrEmpty(p.name)) AddLabel(labels.transform, p.name, new Vector2(p.x, p.z), 18f);

                // Karachi light: warm sun, dusty haze
                Atmosphere();

                EditorUtility.DisplayProgressBar("KU campus", "Saving scene", 0.95f);
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
                Debug.Log($"KU dressed campus built -> {ScenePath}");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        // ---------------- materials & textures ----------------
        static void MakeMaterials()
        {
            foreach (var s in AllStyles) s.mat = TexMat("Facade_" + s.id, FacadeTexture(s), Color.white, 0.06f);
            mRoof = TexMat("Roof", NoiseTexture(C(150, 145, 135), 0.06f, 11), Color.white, 0.05f);
            mGround = TexMat("Ground_Soil", GroundTexture(C(176, 160, 134), C(150, 137, 114), C(138, 134, 98), 0.3f, 12), Color.white, 0.02f);
            mOutside = ColMat("Outside", C(150, 140, 120));
            mAsphalt = TexMat("Asphalt", NoiseTexture(C(88, 88, 90), 0.08f, 13), Color.white, 0.2f);
            mAsphaltMain = TexMat("Asphalt_Main", NoiseTexture(C(70, 70, 74), 0.07f, 14), Color.white, 0.25f);
            mPath = TexMat("Footpath", TileTexture(C(184, 120, 110), C(150, 95, 85)), Color.white, 0.1f); // red paver walkways
            mKerb = TexMat("Kerb", KerbTexture(), Color.white, 0.2f);
            mGreen = TexMat("Grass", GroundTexture(C(96, 128, 62), C(132, 130, 80), C(70, 105, 45), 0.5f, 15), Color.white, 0.02f);
            mField = TexMat("Field", GroundTexture(C(118, 146, 72), C(150, 140, 92), C(95, 128, 60), 0.4f, 16), Color.white, 0.02f);
            mTrunk = ColMat("Trunk", C(96, 84, 70));
            mLeaves = ColMat("Leaves", C(92, 116, 58));
            mLeavesDark = ColMat("Leaves_Dark", C(55, 78, 40));
            mMarble = TexMat("Marble", NoiseTexture(C(230, 222, 205), 0.05f, 17), Color.white, 0.5f);
            mWhite = TexMat("Mosque_Jaali", JaaliTexture(), Color.white, 0.2f);
            mGateBody = ColMat("Gate_Body", C(236, 214, 170));
            mGatePanel = ColMat("Gate_Panel", C(120, 70, 45));
            mSignBoard = ColMat("Sign_Board", C(245, 245, 240));
            mBusWhite = ColMat("Bus_White", C(232, 232, 228));
            mBusGreen = ColMat("Bus_Green", C(30, 140, 60));
            mGlass = ColMat("Bus_Glass", C(40, 55, 65));
            mStone = ColMat("Stone", C(200, 192, 178));
            mBlackWall = ColMat("Sign_Wall_Black", C(35, 35, 38));
        }

        static Material NewLit(string name)
        {
            var path = $"{GenDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var sh = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.defaultShader : Shader.Find("Standard");
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.enableInstancing = true;
            return m;
        }

        static Material ColMat(string name, Color c)
        {
            var m = NewLit(name);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material TexMat(string name, Texture2D tex, Color tint, float smooth)
        {
            var texPath = $"{GenDir}/{name}_tex.asset";
            var old = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (old != null) AssetDatabase.DeleteAsset(texPath);
            AssetDatabase.CreateAsset(tex, texPath);
            var m = NewLit(name);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.color = tint;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1013904223;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        static Texture2D NoiseTexture(Color baseC, float amount, int seed)
        {
            const int N = 128; var t = NewTex(N, N); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float n = Hash(x, y, seed) * 0.6f + Hash(x / 4, y / 4, seed + 1) * 0.4f;
                    px[y * N + x] = baseC * (1f - amount + n * amount * 2f);
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        // Seamless value noise: lattice wraps every `period` cells.
        static float SmoothP(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int x0 = ((xi % period) + period) % period, y0 = ((yi % period) + period) % period, x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
        }

        // Dusty ground / lawn: soil with darker damp patches, dry-grass tufts and pebbles; tiles seamlessly.
        static Texture2D GroundTexture(Color soil, Color patch, Color tuft, float tufts, int seed)
        {
            const int N = 512; var t = NewTex(N, N); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float fx = x / (float)N, fy = y / (float)N;
                    float big = SmoothP(fx * 4, fy * 4, 4, seed) * 0.55f + SmoothP(fx * 8, fy * 8, 8, seed + 1) * 0.3f + SmoothP(fx * 32, fy * 32, 32, seed + 2) * 0.15f;
                    var c = Color.Lerp(soil, patch, Mathf.SmoothStep(0.35f, 0.75f, big));
                    float grain = SmoothP(fx * 128, fy * 128, 128, seed + 3);
                    c *= 0.88f + grain * 0.2f + (Hash(x, y, seed + 4) - 0.5f) * 0.08f;
                    float tuftN = SmoothP(fx * 64, fy * 64, 64, seed + 5);
                    if (tuftN > 1f - tufts && Hash(x, y, seed + 6) > 0.35f) c = Color.Lerp(c, tuft * (0.8f + Hash(x, y, seed + 7) * 0.4f), 0.75f);
                    if (Hash(x / 3, y / 3, seed + 8) > 0.992f) c = Color.Lerp(c, C(170, 165, 155), 0.7f); // pebbles
                    c.a = 1; px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        static Texture2D TileTexture(Color a, Color mortar)
        {
            const int N = 64; var t = NewTex(N, N); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool line = (y % 16 < 1) || (((x + (y / 16 % 2) * 8) % 16) < 1);
                    px[y * N + x] = line ? mortar : a * (0.92f + Hash(x / 16, y / 16, 3) * 0.16f);
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        static Texture2D KerbTexture()
        {
            const int N = 64; var t = NewTex(N, 8); var px = new Color[N * 8];
            for (int y = 0; y < 8; y++) for (int x = 0; x < N; x++) px[y * N + x] = x < N / 2 ? C(235, 190, 40) : C(25, 25, 25);
            t.SetPixels(px); t.Apply(true); return t;
        }

        static Texture2D JaaliTexture()
        {
            const int N = 128; var t = NewTex(N, N); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int cx = x % 16 - 8, cy = y % 16 - 8;
                    bool hole = (cx * cx + cy * cy) < 18 && y > 10 && y < N - 10;
                    px[y * N + x] = hole ? C(70, 70, 75) : C(238, 236, 230);
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        // Smooth value noise in 0..1 (for large-scale stains and patches).
        static float Smooth(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float x, float y, int seed) => Smooth(x, y, seed) * 0.5f + Smooth(x * 2.1f, y * 2.1f, seed + 7) * 0.3f + Smooth(x * 4.3f, y * 4.3f, seed + 13) * 0.2f;

        // Four bays (3.2 m each) x two storeys (3.6 m each) per tile, so neighbouring windows differ:
        // curtains, open or dark panes, split AC units, rain streaks under the sills, grime near the slab.
        static Texture2D FacadeTexture(Style s)
        {
            const int BW = 128, BH = 144, W = BW * 4, H = BH * 2; var t = NewTex(W, H); var px = new Color[W * H];
            int seed = s.id.Length * 31 + (int)s.pattern;
            Color[] curtains = { C(200, 70, 60), C(225, 215, 190), C(90, 120, 160), C(210, 180, 90), C(120, 150, 110) };
            for (int y = 0; y < H; y++)
                for (int x0 = 0; x0 < W; x0++)
                {
                    int bx = x0 / BW, by = y / BH, x = x0 % BW; int yl = y % BH;
                    float u = x / (float)BW, v = yl / (float)BH;
                    float cell = Hash(bx, by, seed);
                    Color c = s.wall * (0.95f + Hash(x0, y, seed) * 0.1f);
                    // big blotchy discolouration (sun bleaching / damp)
                    c *= 0.9f + Fbm(x0 / 70f, y / 70f, seed) * 0.18f;
                    if (v < 0.05f) c = s.trim * (0.9f + Hash(x0, y, 5) * 0.15f); // floor slab line
                    bool glass = false;
                    float winL = 0.3f, winR = 0.7f, winB = 0.32f, winT = 0.74f; // window box used for sills, AC and streaks
                    switch (s.pattern)
                    {
                        case Pattern.Punched:
                            if (u > 0.3f && u < 0.7f && v > 0.32f && v < 0.74f) { if (u < 0.33f || u > 0.67f || v < 0.35f || v > 0.71f) c = s.trim; else glass = true; }
                            if (u > 0.24f && u < 0.76f && v > 0.76f && v < 0.8f) c = s.trim * 0.8f; // sunshade
                            break;
                        case Pattern.Ribbon:
                            winL = 0f; winR = 1f; winB = 0.38f; winT = 0.72f;
                            if (v > 0.38f && v < 0.72f) { if (x % 32 < 2) c = s.trim; else glass = true; }
                            if (v > 0.72f && v < 0.76f) c = s.trim;
                            break;
                        case Pattern.Jaali:
                            winB = 0.15f; winT = 0.88f; winL = 0.05f; winR = 0.95f;
                            if (v > 0.15f && v < 0.88f)
                            {
                                int cx = x % 16 - 8, cy = y % 16 - 8;
                                if (Mathf.Abs(cx) + Mathf.Abs(cy) < 5) c = s.glass;
                            }
                            if (u > 0.47f && u < 0.53f) c = s.trim; // vertical frame
                            break;
                        case Pattern.Brick:
                            {
                                bool mortar = (y % 9 < 1) || (((x0 + (y / 9 % 2) * 9) % 18) < 1);
                                if (mortar) c = s.wall * 1.12f; else c = s.wall * (0.84f + Hash(x0 / 18, y / 9, 7) * 0.26f);
                                winL = 0.35f; winR = 0.65f; winB = 0.35f; winT = 0.72f;
                                if (u > 0.35f && u < 0.65f && v > 0.35f && v < 0.72f) glass = true;
                            }
                            break;
                        case Pattern.Columns:
                            winB = 0.2f; winT = 0.8f;
                            if (u < 0.12f || u > 0.88f) c = s.trim * (0.95f + Hash(x0, y, 9) * 0.08f); // pilasters
                            else if (u > 0.3f && u < 0.7f && v > 0.2f && v < 0.8f)
                            {
                                float cu = (u - 0.5f) / 0.2f, cv = (v - 0.68f) / 0.12f;
                                bool arch = v < 0.68f || (cu * cu + cv * cv) < 1f;
                                if (arch) glass = true;
                            }
                            break;
                    }
                    if (glass)
                    {
                        // each window is different: dark pane with sky reflection, a coloured curtain, or a half-open curtain
                        float wv = Mathf.InverseLerp(winB, winT, v);
                        if (cell < 0.35f) c = Color.Lerp(s.glass, C(150, 170, 185), wv * 0.55f) * (0.9f + Hash(x0 / 6, y / 40, 3) * 0.15f);
                        else if (cell < 0.75f) c = curtains[(int)(cell * 97) % curtains.Length] * (0.75f + 0.25f * Mathf.Abs(Mathf.Sin(x * 0.9f))); // folds
                        else c = (u - winL) / (winR - winL) < 0.45f ? curtains[(int)(cell * 53) % curtains.Length] * 0.8f : s.glass * 0.7f;
                        if ((x % 21) < 1 && s.pattern != Pattern.Ribbon) c *= 0.45f; // window grille bars
                    }
                    else
                    {
                        // rain streaks running down from the window sills
                        if (u > winL && u < winR && v < winB)
                        {
                            float col = Hash(x0 / 2, 0, seed + 3);
                            float fall = (winB - v) / 0.45f;
                            if (col > 0.55f) c *= 1f - 0.22f * (col - 0.55f) / 0.45f * Mathf.Clamp01(1f - fall) * (0.6f + Smooth(x0 / 3f, y / 9f, 4) * 0.8f);
                        }
                        // grime along the slab and the base of the wall
                        if (v < 0.14f) c *= 0.88f + 0.12f * (v / 0.14f);
                        if (by == 0 && v < 0.2f) c *= 0.93f + 0.07f * (v / 0.2f);
                        // a split AC unit under some windows (very Karachi)
                        if (cell > 0.62f && cell < 0.8f && s.pattern != Pattern.Jaali)
                        {
                            float au0 = 0.34f, au1 = 0.62f, av0 = winB - 0.17f, av1 = winB - 0.04f;
                            if (u > au0 && u < au1 && v > av0 && v < av1)
                            {
                                c = C(225, 224, 218);
                                float gx = (u - au0) / (au1 - au0);
                                if (gx > 0.55f && gx < 0.9f && (y % 3) == 0) c = C(120, 120, 120); // fan grille
                                if (v < av0 + 0.012f) c *= 0.6f;
                            }
                            if (u > au0 && u < au1 && v > av0 - 0.06f && v < av0) c *= 0.85f; // shadow under it
                            if (u > 0.47f && u < 0.475f && v < av0 && v > av0 - 0.3f) c = C(60, 60, 60); // drain pipe
                        }
                    }
                    c.a = 1f;
                    px[y * W + x0] = c;
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        static Style PickStyle(string name, Random rng)
        {
            if (!string.IsNullOrEmpty(name))
            {
                var n = name.ToLowerInvariant();
                foreach (var (key, style) in NamedStyles) if (n.Contains(key)) return style;
            }
            double r = rng.NextDouble();
            if (r < 0.42) return Sandstone;
            if (r < 0.64) return WhiteOld;
            if (r < 0.82) return YellowBrick;
            if (r < 0.92) return Concrete;
            return PinkBeige;
        }

        static void RoadSpec(string kind, out float w, out Material mat, out float y, out bool kerb)
        {
            switch (kind)
            {
                case "secondary": case "secondary_link": case "primary_link": w = 14f; mat = mAsphaltMain; y = 0.08f; kerb = true; break;
                case "tertiary": w = 10f; mat = mAsphaltMain; y = 0.075f; kerb = true; break;
                case "residential": w = 7f; mat = mAsphalt; y = 0.07f; kerb = false; break;
                case "service": w = 5f; mat = mAsphalt; y = 0.065f; kerb = false; break;
                case "pedestrian": w = 4f; mat = mPath; y = 0.06f; kerb = false; break;
                default: w = 2.2f; mat = mPath; y = 0.055f; kerb = false; break;
            }
        }

        // ---------------- landmarks ----------------
        static bool GateSpot(Layout l, Vector2 near, out Vector2 pos, out Vector2 dir)
        {
            pos = near; dir = Vector2.up; float best = 60f; bool found = false;
            foreach (var r in l.roads)
            {
                if (r.kind == null || !(r.kind.StartsWith("secondary") || r.kind.StartsWith("primary") || r.kind == "tertiary")) continue;
                var p = ToPoints(r.pts);
                if (p.Count < 2) continue;
                for (int e = 0; e < 2; e++)
                {
                    var end = e == 0 ? p[0] : p[p.Count - 1];
                    var nb = e == 0 ? p[1] : p[p.Count - 2];
                    float d = (end - near).magnitude;
                    if (d < best) { best = d; pos = end; dir = (nb - end).normalized; found = true; }
                }
            }
            return found;
        }

        // Arched gateway: twin towers with brown arched panels, central arch over the road, white name board.
        static void MainGate(Transform parent, Vector2 at, Vector2 inward, string name, bool grand)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent);
            g.position = new Vector3(at.x, 0, at.y) + new Vector3(inward.x, 0, inward.y) * 6f;
            g.rotation = Quaternion.LookRotation(new Vector3(inward.x, 0, inward.y), Vector3.up);
            float span = grand ? 20f : 16f, towerH = grand ? 12f : 9f;
            for (int s = -1; s <= 1; s += 2)
            {
                Box(g, "Tower", new Vector3(s * (span * 0.5f + 2f), towerH * 0.5f, 0), new Vector3(4f, towerH, 4f), mGateBody, true);
                Box(g, "TowerCap", new Vector3(s * (span * 0.5f + 2f), towerH + 0.4f, 0), new Vector3(4.8f, 0.8f, 4.8f), mGateBody, false);
                Box(g, "ArchPanel", new Vector3(s * (span * 0.5f + 2f), towerH * 0.45f, -2.02f), new Vector3(2.2f, towerH * 0.6f, 0.05f), mGatePanel, false);
                Box(g, "ArchPanel", new Vector3(s * (span * 0.5f + 2f), towerH * 0.45f, 2.02f), new Vector3(2.2f, towerH * 0.6f, 0.05f), mGatePanel, false);
                if (grand)
                {
                    Box(g, "Wing", new Vector3(s * (span * 0.5f + 9f), 3.5f, 0), new Vector3(10f, 7f, 2.5f), mGateBody, true);
                    Box(g, "WingArch", new Vector3(s * (span * 0.5f + 9f), 2.8f, -1.27f), new Vector3(3f, 4.5f, 0.05f), mGatePanel, false);
                    Box(g, "WingTower", new Vector3(s * (span * 0.5f + 15f), 4.5f, 0), new Vector3(3f, 9f, 3f), mGateBody, true);
                }
            }
            Box(g, "Lintel", new Vector3(0, towerH - 1.5f, 0), new Vector3(span + 4f, 3f, 3f), mGateBody, true);
            Box(g, "ArchCrown", new Vector3(0, towerH - 3.4f, 0), new Vector3(span * 0.6f, 1.2f, 2.6f), mGateBody, false);
            Box(g, "NameBoard", new Vector3(0, towerH + 0.9f, 0), new Vector3(span * 0.8f, 1.8f, 0.4f), mSignBoard, false);
            for (int f = -1; f <= 1; f += 2)
            {
                var t = Text(g, "UNIVERSITY OF KARACHI", new Vector3(0, towerH + 0.9f, f * 0.23f), C(20, 70, 40), 0.6f);
                t.transform.localRotation = Quaternion.Euler(0, f > 0 ? 180 : 0, 0);
            }
            if (grand)
            {
                // Monument stone and the black name wall seen in the entrance photos.
                Box(g, "Monument", new Vector3(-(span * 0.5f + 24f), 4.5f, -8f), new Vector3(2.2f, 9f, 1f), mStone, true);
                Box(g, "MonumentBase", new Vector3(-(span * 0.5f + 24f), 0.6f, -8f), new Vector3(4f, 1.2f, 3f), mBlackWall, true);
                Box(g, "NameWall", new Vector3(span * 0.5f + 22f, 1.6f, -10f), new Vector3(9f, 3.2f, 0.6f), mBlackWall, true);
                var t = Text(g, "UNIVERSITY\nOF\nKARACHI", new Vector3(span * 0.5f + 22f, 1.7f, -10.32f), Color.white, 0.35f);
                t.transform.localRotation = Quaternion.identity;
            }
        }

        // White mosque: marble courtyard, jaali-arched halls, tall minaret. Prayer hall on the west (qibla from Karachi ~ 268°).
        static void Mosque(Transform parent, Vector2 at)
        {
            var g = new GameObject("Jamia Masjid Abu Bakar").transform;
            g.SetParent(parent);
            g.position = new Vector3(at.x, 0, at.y);
            Box(g, "Courtyard", new Vector3(0, 0.25f, 0), new Vector3(56f, 0.5f, 44f), mMarble, true);
            Box(g, "PrayerHall", new Vector3(-22f, 3.5f, 0), new Vector3(12f, 6f, 44f), mWhite, true);
            Box(g, "HallRoof", new Vector3(-22f, 6.7f, 0), new Vector3(13f, 0.5f, 45f), mMarble, false);
            Box(g, "NorthWing", new Vector3(4f, 3f, 19f), new Vector3(40f, 5f, 6f), mWhite, true);
            Box(g, "SouthWing", new Vector3(4f, 3f, -19f), new Vector3(40f, 5f, 6f), mWhite, true);
            Box(g, "EntranceArch", new Vector3(26f, 4f, 0), new Vector3(4f, 7.5f, 14f), mWhite, true);
            var minaret = new GameObject("Minaret").transform;
            minaret.SetParent(g);
            minaret.localPosition = new Vector3(22f, 0, 16f);
            Cyl(minaret, "Shaft", new Vector3(0, 15f, 0), new Vector3(3.2f, 15f, 3.2f), mMarble, true);
            Cyl(minaret, "Balcony", new Vector3(0, 30f, 0), new Vector3(4.6f, 0.4f, 4.6f), mMarble, false);
            Cyl(minaret, "Kiosk", new Vector3(0, 32f, 0), new Vector3(2.6f, 2f, 2.6f), mWhite, false);
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "Cap"; dome.transform.SetParent(minaret); dome.transform.localPosition = new Vector3(0, 34.2f, 0);
            dome.transform.localScale = new Vector3(2.8f, 2.4f, 2.8f); dome.GetComponent<MeshRenderer>().sharedMaterial = mMarble;
            UnityEngine.Object.DestroyImmediate(dome.GetComponent<Collider>());
        }

        static void AddDome(Transform parent, Vector2 c, float roofH, float r)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            d.name = "Dome"; d.transform.SetParent(parent);
            d.transform.position = new Vector3(c.x, roofH, c.y);
            d.transform.localScale = new Vector3(r * 2f, r * 1.3f, r * 2f);
            d.GetComponent<MeshRenderer>().sharedMaterial = mGateBody;
        }

        static void AddRoofSign(Transform parent, List<Vector2> pts, float h, string text)
        {
            // Put the sign along the longest wall, facing out.
            int best = 0; float bl = 0;
            for (int i = 0; i < pts.Count; i++) { float l = (pts[(i + 1) % pts.Count] - pts[i]).magnitude; if (l > bl) { bl = l; best = i; } }
            Vector2 a = pts[best], b = pts[(best + 1) % pts.Count], mid = (a + b) * 0.5f, d = (b - a).normalized;
            bool ccw = SignedArea(pts) > 0;
            var outward = ccw ? new Vector2(d.y, -d.x) : new Vector2(-d.y, d.x);
            var t = Text(parent, text, Vector3.zero, C(25, 25, 25), 0.5f);
            t.transform.position = new Vector3(mid.x + outward.x * 0.3f, h - 1.6f, mid.y + outward.y * 0.3f);
            t.transform.rotation = Quaternion.LookRotation(new Vector3(-outward.x, 0, -outward.y));
        }

        // Green-and-white KU point buses parked at the shuttle depot.
        static void Buses(Transform parent, Vector2 at, List<RoadSeg> roads, List<List<Vector2>> footprints)
        {
            var g = new GameObject("Point Buses (Shuttle Depot)").transform;
            g.SetParent(parent);
            g.position = new Vector3(at.x, 0, at.y);
            var rng = new Random(7);
            for (int i = 0; i < 8; i++)
            {
                var bus = new GameObject("Point Bus " + (i + 1)).transform;
                bus.SetParent(g);
                bus.localPosition = new Vector3((i % 4) * 5f - 7.5f, 0, (i / 4) * 16f - 8f);
                bus.localRotation = Quaternion.Euler(0, (float)rng.NextDouble() * 8f - 4f, 0);
                Box(bus, "Body", new Vector3(0, 1.9f, 0), new Vector3(2.5f, 2.6f, 11f), mBusWhite, true);
                Box(bus, "Stripe", new Vector3(0, 1.2f, 0), new Vector3(2.55f, 0.6f, 11.02f), mBusGreen, false);
                Box(bus, "Skirt", new Vector3(0, 0.75f, 0), new Vector3(2.52f, 0.3f, 11.01f), mBusGreen, false);
                Box(bus, "Windows", new Vector3(0, 2.6f, 0), new Vector3(2.56f, 0.9f, 9.5f), mGlass, false);
                Box(bus, "Windscreen", new Vector3(0, 2.3f, 5.51f), new Vector3(2.2f, 1.3f, 0.02f), mGlass, false);
                for (int w = 0; w < 4; w++)
                    Cyl(bus, "Wheel", new Vector3(w % 2 == 0 ? -1.2f : 1.2f, 0.5f, w < 2 ? 3.6f : -3.6f), new Vector3(1f, 0.15f, 1f), mBlackWall, false, Quaternion.Euler(0, 0, 90));
            }
        }

        // ---------------- trees ----------------
        struct RoadSeg { public Vector2 a, b; public float half; public string kind; }

        static void Trees(Transform root, Layout l, List<Vector2> boundary, List<RoadSeg> roads, List<List<Vector2>> footprints, Vector2 mosqueAt)
        {
            var grid = new SpatialGrid(40f);
            for (int i = 0; i < footprints.Count; i++) grid.AddPoly(i, footprints[i]);
            var roadGrid = new SpatialGrid(40f);
            for (int i = 0; i < roads.Count; i++) roadGrid.AddSeg(i, roads[i].a, roads[i].b, roads[i].half + 2f);

            bool Free(Vector2 p, float clearance)
            {
                if (!PointInPoly(p, boundary)) return false;
                if ((p - mosqueAt).magnitude < 40f) return false;
                foreach (var i in grid.Near(p))
                {
                    var f = footprints[i];
                    if (PointInPoly(p, f)) return false;
                    if (DistToPoly(p, f) < clearance) return false;
                }
                foreach (var i in roadGrid.Near(p))
                    if (DistSeg(p, roads[i].a, roads[i].b) < roads[i].half + 1.2f) return false;
                return true;
            }

            var rng = new Random(2024);
            var spots = new List<Vector3>(); // x, z, scale

            // Rows of trees along the main and internal roads.
            foreach (var r in roads)
            {
                if (r.kind == "footway" || r.kind == "pedestrian") continue;
                float len = (r.b - r.a).magnitude; if (len < 1f) continue;
                var d = (r.b - r.a) / len; var n = new Vector2(-d.y, d.x);
                float step = r.kind.StartsWith("secondary") || r.kind == "tertiary" ? 11f : 14f;
                for (float s = (float)rng.NextDouble() * step; s < len; s += step)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var p = r.a + d * s + n * side * (r.half + 3.5f + (float)rng.NextDouble() * 1.5f);
                        if (Free(p, 2.5f)) spots.Add(new Vector3(p.x, p.y, 0.85f + (float)rng.NextDouble() * 0.5f));
                    }
            }

            // Gardens and parks: denser planting.
            foreach (var a in l.areas)
            {
                var k = a.kind ?? "";
                if (!(k.Contains("garden") || k.Contains("park") || k.Contains("nature") || k.Contains("wood") || k.Contains("forest"))) continue;
                var poly = ToPoints(a.pts); if (poly.Count < 3) continue;
                Bounds2(poly, out var mn, out var mx);
                int count = Mathf.Clamp((int)(Mathf.Abs(SignedArea(poly)) / 140f), 0, 3000);
                for (int i = 0; i < count * 3 && count > 0; i++)
                {
                    var p = new Vector2(Mathf.Lerp(mn.x, mx.x, (float)rng.NextDouble()), Mathf.Lerp(mn.y, mx.y, (float)rng.NextDouble()));
                    if (PointInPoly(p, poly) && Free(p, 2f)) { spots.Add(new Vector3(p.x, p.y, 0.8f + (float)rng.NextDouble() * 0.7f)); if (--count <= 0) break; }
                }
            }

            // Scattered trees across open campus land.
            Bounds2(boundary, out var bmin, out var bmax);
            for (int i = 0; i < 9000; i++)
            {
                var p = new Vector2(Mathf.Lerp(bmin.x, bmax.x, (float)rng.NextDouble()), Mathf.Lerp(bmin.y, bmax.y, (float)rng.NextDouble()));
                if (Free(p, 4f)) spots.Add(new Vector3(p.x, p.y, 0.7f + (float)rng.NextDouble() * 0.8f));
            }

            // Per 250 m chunk: detailed neem trees (LOD0) and a few-card version for distance (LOD1); see KUTrees.
            const int Variants = 3;
            var trunks = new Mesh[Variants]; var darks = new Mesh[Variants]; var lights = new Mesh[Variants];
            for (int k = 0; k < Variants; k++) KUTrees.Near(k, out trunks[k], out darks[k], out lights[k]);
            KUTrees.Far(out var lodTrunk, out var lodCanopy);
            var chunks = new Dictionary<Vector2Int, List<CombineInstance>[]>();
            foreach (var s in spots)
            {
                var key = new Vector2Int(Mathf.FloorToInt(s.x / 250f), Mathf.FloorToInt(s.y / 250f));
                if (!chunks.TryGetValue(key, out var lists)) { lists = new[] { new List<CombineInstance>(), new List<CombineInstance>(), new List<CombineInstance>(), new List<CombineInstance>(), new List<CombineInstance>() }; chunks[key] = lists; }
                float sc = s.z, rot = (float)rng.NextDouble() * 360f; int k = rng.Next(Variants);
                var m = Matrix4x4.TRS(new Vector3(s.x, 0, s.y), Quaternion.Euler(0, rot, 0), new Vector3(sc, sc * (0.9f + (float)rng.NextDouble() * 0.3f), sc));
                lists[0].Add(new CombineInstance { mesh = trunks[k], transform = m });
                lists[1].Add(new CombineInstance { mesh = darks[k], transform = m });
                lists[2].Add(new CombineInstance { mesh = lights[k], transform = m });
                lists[3].Add(new CombineInstance { mesh = lodTrunk, transform = m });
                lists[4].Add(new CombineInstance { mesh = lodCanopy, transform = m });
            }
            var treesRoot = Child(root, "Trees");
            foreach (var kv in chunks)
            {
                Mesh Comb(List<CombineInstance> l, string n) { var mm = new Mesh { indexFormat = IndexFormat.UInt32, name = n }; mm.CombineMeshes(l.ToArray(), true, true); return mm; }
                var chunk = Child(treesRoot, $"TreeChunk_{kv.Key.x}_{kv.Key.y}");
                var r0 = Make("Trunks", chunk, Comb(kv.Value[0], "Trunks"), new[] { mTrunk }, false).GetComponent<Renderer>();
                var r1 = Make("Canopy_Dark", chunk, Comb(kv.Value[1], "CanopyDark"), new[] { mLeavesDark }, false).GetComponent<Renderer>();
                var r2 = Make("Canopy_Light", chunk, Comb(kv.Value[2], "CanopyLight"), new[] { mLeaves }, false).GetComponent<Renderer>();
                var l0 = Make("Far_Trunks", chunk, Comb(kv.Value[3], "FarTrunks"), new[] { mTrunk }, false).GetComponent<Renderer>();
                var l1 = Make("Far_Canopies", chunk, Comb(kv.Value[4], "FarCanopies"), new[] { mLeaves }, false).GetComponent<Renderer>();
                foreach (var r in new[] { r0, r1, r2, l0, l1 }) r.gameObject.isStatic = true;
                l0.shadowCastingMode = ShadowCastingMode.Off;
                var lod = chunk.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.18f, new[] { r0, r1, r2 }), new LOD(0.01f, new[] { l0, l1 }) });
                lod.RecalculateBounds();
            }
            Debug.Log($"KU trees placed: {spots.Count}");
        }


        class SpatialGrid
        {
            readonly float cell; readonly Dictionary<Vector2Int, List<int>> map = new Dictionary<Vector2Int, List<int>>();
            readonly List<int> result = new List<int>(); readonly HashSet<int> seen = new HashSet<int>();
            public SpatialGrid(float cell) { this.cell = cell; }
            void AddBox(int id, Vector2 mn, Vector2 mx)
            {
                for (int x = Mathf.FloorToInt(mn.x / cell); x <= Mathf.FloorToInt(mx.x / cell); x++)
                    for (int y = Mathf.FloorToInt(mn.y / cell); y <= Mathf.FloorToInt(mx.y / cell); y++)
                    {
                        var k = new Vector2Int(x, y);
                        if (!map.TryGetValue(k, out var l)) { l = new List<int>(); map[k] = l; }
                        l.Add(id);
                    }
            }
            public void AddPoly(int id, List<Vector2> p) { Bounds2(p, out var mn, out var mx); AddBox(id, mn - Vector2.one * 5f, mx + Vector2.one * 5f); }
            public void AddSeg(int id, Vector2 a, Vector2 b, float pad) { AddBox(id, Vector2.Min(a, b) - Vector2.one * pad, Vector2.Max(a, b) + Vector2.one * pad); }
            public List<int> Near(Vector2 p)
            {
                result.Clear(); seen.Clear();
                if (map.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell)), out var l))
                    foreach (var i in l) if (seen.Add(i)) result.Add(i);
                return result;
            }
        }

        // ---------------- atmosphere ----------------
        static void Atmosphere()
        {
            var sun = UnityEngine.Object.FindFirstObjectByType<Light>();
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
                sun.color = C(255, 238, 210);
                sun.intensity = 1.6f;
                sun.shadows = LightShadows.Soft;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0009f;
            RenderSettings.fogColor = C(214, 204, 182);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = new Vector3(-140f, 120f, -1620f);
                cam.transform.rotation = Quaternion.Euler(18f, 8f, 0f);
                cam.farClipPlane = 6000f;
            }
        }

        // ---------------- geometry helpers ----------------
        static string Nz(string a, string b) => string.IsNullOrEmpty(a) ? b : a;

        static Vector2 PlacePos(Layout l, string contains, Vector2 fallback)
        {
            foreach (var p in l.places) if (p.name != null && p.name.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0) return new Vector2(p.x, p.z);
            return fallback;
        }

        static string NearestPlaceName(Layout l, Vector2 c, List<Vector2> poly, float maxDist)
        {
            string best = null; float bd = maxDist;
            foreach (var p in l.places)
            {
                if (string.IsNullOrEmpty(p.name) || p.kind == "bank" || p.kind == "stationery" || p.kind == "restaurant" || p.kind == "parking_space" || p.kind == "bus_stop") continue;
                var q = new Vector2(p.x, p.z);
                float d = PointInPoly(q, poly) ? 0f : (q - c).magnitude;
                if (d < bd) { bd = d; best = p.name; }
            }
            return best;
        }

        static Transform Child(Transform parent, string name) { var go = new GameObject(name); go.transform.SetParent(parent); return go.transform; }

        static GameObject Make(string name, Transform parent, Mesh mesh, Material[] mats, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material m, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos; go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Cyl(Transform parent, string name, Vector3 localPos, Vector3 size, Material m, bool collider, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos; go.transform.localScale = size;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static TextMesh Text(Transform parent, string text, Vector3 localPos, Color color, float size)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.fontSize = 64; tm.characterSize = size * 0.1f * 2f; tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center; tm.color = color;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) { tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
            return tm;
        }

        static void AddLabel(Transform parent, string text, Vector2 xz, float y)
        {
            var t = Text(parent, text, new Vector3(xz.x, y, xz.y), Color.white, 6f);
            t.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            t.gameObject.name = "Label: " + text;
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

        static Vector2 Centroid(List<Vector2> p) { var s = Vector2.zero; foreach (var v in p) s += v; return s / p.Count; }

        static void Bounds2(List<Vector2> p, out Vector2 mn, out Vector2 mx)
        {
            mn = new Vector2(float.MaxValue, float.MaxValue); mx = new Vector2(float.MinValue, float.MinValue);
            foreach (var v in p) { mn = Vector2.Min(mn, v); mx = Vector2.Max(mx, v); }
        }

        static float SignedArea(List<Vector2> p)
        {
            float a = 0;
            for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.x * v.y - v.x * u.y; }
            return a * 0.5f;
        }

        static bool PointInPoly(Vector2 pt, List<Vector2> poly)
        {
            bool c = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if (((a.y > pt.y) != (b.y > pt.y)) && (pt.x < (b.x - a.x) * (pt.y - a.y) / (b.y - a.y) + a.x)) c = !c;
            }
            return c;
        }

        static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float l2 = ab.sqrMagnitude;
            float t = l2 < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return (p - (a + ab * t)).magnitude;
        }

        static float DistToPoly(Vector2 p, List<Vector2> poly)
        {
            float d = float.MaxValue;
            for (int i = 0; i < poly.Count; i++) d = Mathf.Min(d, DistSeg(p, poly[i], poly[(i + 1) % poly.Count]));
            return d;
        }

        static List<int> Triangulate(List<Vector2> p)
        {
            var tris = new List<int>(); int n = p.Count;
            if (n < 3) return tris;
            var idx = new List<int>(); bool ccw = SignedArea(p) > 0;
            for (int i = 0; i < n; i++) idx.Add(ccw ? i : n - 1 - i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 20000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 a = p[ia], b = p[ib], c = p[ic];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 1e-6f) continue;
                    bool inside = false;
                    foreach (var j in idx) { if (j == ia || j == ib || j == ic) continue; if (InTri(p[j], a, b, c)) { inside = true; break; } }
                    if (inside) continue;
                    tris.Add(ia); tris.Add(ib); tris.Add(ic); idx.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            else for (int i = 1; i + 1 < idx.Count; i++) { tris.Add(idx[0]); tris.Add(idx[i]); tris.Add(idx[i + 1]); }
            return tris;
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
        }

        static void AddTri(List<int> t, List<Vector3> v, int a, int b, int c, Vector3 wanted)
        {
            var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(n, wanted) >= 0) { t.Add(a); t.Add(b); t.Add(c); } else { t.Add(a); t.Add(c); t.Add(b); }
        }

        static Mesh NewMesh(List<Vector3> v, List<int> t, List<Vector2> uv = null)
        {
            var m = new Mesh { indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); if (uv != null) m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh FlatMesh(List<Vector2> p, float y, float uvScale)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>();
            foreach (var q in p) { v.Add(new Vector3(q.x, y, q.y)); uv.Add(q / uvScale); }
            var t = new List<int>(); var tri = Triangulate(p);
            for (int i = 0; i < tri.Count; i += 3) AddTri(t, v, tri[i], tri[i + 1], tri[i + 2], Vector3.up);
            return NewMesh(v, t, uv);
        }

        // Extruded footprint: submesh 0 = walls (facade UVs: one bay x one storey per tile), submesh 1 = roof with parapet.
        static Mesh Building(List<Vector2> p, float h, out float perimeter)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var walls = new List<int>(); var roof = new List<int>();
            bool ccw = SignedArea(p) > 0; perimeter = 0;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count]; var d = b - a; float len = d.magnitude; perimeter += len;
                var outward = ccw ? new Vector3(d.y, 0, -d.x) : new Vector3(-d.y, 0, d.x);
                // UVs: the facade texture holds 4 bays x 2 storeys (see FacadeTexture and KU.KUBuilding)
                float bays = Mathf.Max(1f, Mathf.Round(len / Bay)) / 4f, storeys = h / Storey / 2f;
                int s = v.Count;
                v.Add(new Vector3(a.x, 0, a.y)); uv.Add(new Vector2(0, 0));
                v.Add(new Vector3(b.x, 0, b.y)); uv.Add(new Vector2(bays, 0));
                v.Add(new Vector3(b.x, h, b.y)); uv.Add(new Vector2(bays, storeys));
                v.Add(new Vector3(a.x, h, a.y)); uv.Add(new Vector2(0, storeys));
                AddTri(walls, v, s, s + 1, s + 2, outward); AddTri(walls, v, s, s + 2, s + 3, outward);
                // parapet band (0.9 m) above the roof, uses the roof material
                int q = v.Count;
                v.Add(new Vector3(a.x, h, a.y)); uv.Add(new Vector2(0, 0));
                v.Add(new Vector3(b.x, h, b.y)); uv.Add(new Vector2(len / 4f, 0));
                v.Add(new Vector3(b.x, h + 0.9f, b.y)); uv.Add(new Vector2(len / 4f, 0.25f));
                v.Add(new Vector3(a.x, h + 0.9f, a.y)); uv.Add(new Vector2(0, 0.25f));
                AddTri(roof, v, q, q + 1, q + 2, outward); AddTri(roof, v, q, q + 2, q + 3, outward);
            }
            int r0 = v.Count;
            foreach (var q in p) { v.Add(new Vector3(q.x, h + 0.05f, q.y)); uv.Add(q / 6f); }
            var tri = Triangulate(p);
            for (int i = 0; i < tri.Count; i += 3) AddTri(roof, v, r0 + tri[i], r0 + tri[i + 1], r0 + tri[i + 2], Vector3.up);
            var m = new Mesh { indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetUVs(0, uv); m.subMeshCount = 2;
            m.SetTriangles(walls, 0); m.SetTriangles(roof, 1);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // A ribbon along a polyline, shifted sideways by `offset`, UV u running along its length.
        static Mesh Strip(List<Vector2> p, float offset, float width, float y, float uvLen)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); float hw = width * 0.5f, run = 0;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 dir = i == 0 ? p[1] - p[0] : i == p.Count - 1 ? p[i] - p[i - 1] : (p[i + 1] - p[i - 1]);
                dir.Normalize(); var n = new Vector2(-dir.y, dir.x);
                if (i > 0) run += (p[i] - p[i - 1]).magnitude;
                var c = p[i] + n * offset;
                v.Add(new Vector3(c.x + n.x * hw, y, c.y + n.y * hw)); uv.Add(new Vector2(run / uvLen, 0));
                v.Add(new Vector3(c.x - n.x * hw, y, c.y - n.y * hw)); uv.Add(new Vector2(run / uvLen, width / uvLen));
                if (i > 0) { int s = (i - 1) * 2; AddTri(t, v, s, s + 1, s + 3, Vector3.up); AddTri(t, v, s, s + 3, s + 2, Vector3.up); }
            }
            return NewMesh(v, t, uv);
        }

        static Mesh KerbStrip(List<Vector2> p, float offset, float width, float y) => Strip(p, offset, width, y, 2f);

        // The main campus road as points starting from its end nearest 'outerEnd' (outside the campus).
        static List<Vector2> RoadFromEnd(Layout l, Vector2 outerEnd)
        {
            List<Vector2> best = null; float bd = 60f;
            foreach (var r in l.roads)
            {
                if (r.kind == null || !(r.kind.StartsWith("secondary") || r.kind.StartsWith("primary") || r.kind == "tertiary")) continue;
                var p = ToPoints(r.pts); if (p.Count < 2) continue;
                float d0 = (p[0] - outerEnd).magnitude, d1 = (p[p.Count - 1] - outerEnd).magnitude;
                if (d0 < bd) { bd = d0; best = p; }
                if (d1 < bd) { bd = d1; best = new List<Vector2>(p); best.Reverse(); }
            }
            return best;
        }

        static Mesh WallLoop(List<Vector2> p, float h, float thick, Vector2? gap = null, float gapR = 0f)
        {
            // Split every edge into the pieces that lie outside the gap circle.
            var pieces = new List<(Vector2 a, Vector2 b)>();
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                if (!gap.HasValue) { pieces.Add((a, b)); continue; }
                Vector2 d = b - a, f = a - gap.Value;
                float A = Vector2.Dot(d, d), B = 2 * Vector2.Dot(f, d), Cc = Vector2.Dot(f, f) - gapR * gapR, disc = B * B - 4 * A * Cc;
                if (disc <= 0 || A < 1e-6f) { pieces.Add((a, b)); continue; }
                float sq = Mathf.Sqrt(disc), t0 = (-B - sq) / (2 * A), t1 = (-B + sq) / (2 * A);
                if (t0 > 0) pieces.Add((a, a + d * Mathf.Min(1, t0)));
                if (t1 < 1) pieces.Add((a + d * Mathf.Max(0, t1), b));
            }
            var v = new List<Vector3>(); var t = new List<int>();
            foreach (var (a, b) in pieces)
            {
                if ((b - a).sqrMagnitude < 1e-4f) continue;
                var d = (b - a).normalized; var s2 = new Vector2(-d.y, d.x) * thick * 0.5f;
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
