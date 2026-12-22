// KU > Apply Real Assets (also runs at the end of KU > Build Playable Campus)
// Puts the real-world Poly Haven (CC0) scans on the campus: photographed ground, grass, asphalt, brick pavers,
// concrete roofs, terrazzo floors and painted plaster; a real HDRI sky with the sun lined up to the light;
// and scanned furniture (school chairs and desks, steel office desks, monobloc chairs, steel shelves) as prefabs
// that the interior streamer places inside the buildings.
using System;
using System.IO;
using System.Linq;
using KU;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace KU.EditorTools
{
    public static class KURealAssets
    {
        const string Real = "Assets/KU/Real";
        const string Out = "Assets/KU/Generated/Real";
        const string Dressed = "Assets/KU/Generated";
        const string GameGen = "Assets/KU/Generated/Game";
        const string SkySrc = Real + "/Sky/kloofendal_48d_partly_cloudy_puresky_2k.hdr";
        public const int PropLayer = KUInteriorStreamer.PropLayer;

        [MenuItem("KU/Apply Real Assets (open scene)")]
        public static string ApplyToOpenScene()
        {
            string r = Apply();
            var streamer = Object.FindFirstObjectByType<KUInteriorStreamer>();
            if (streamer != null) { streamer.props = Props(); EditorUtility.SetDirty(streamer); }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            return r;
        }

        // Surfaces + sky. Materials are assets, so this works on whatever campus scene is open.
        public static string Apply()
        {
            Directory.CreateDirectory(Out);
            var log = new System.Text.StringBuilder();
            var macro = MacroNoise();

            // Outdoor ground. UV units: ground 12 m, lawns 6 m, roads and paths 6 m, roofs 6 m.
            Surface(Load($"{Dressed}/Ground_Soil.mat"), "dry_ground_01", 12f / 4f, new Color(1.18f, 1.12f, 1.03f), 0.9f, 0.55f, macro, 1f / 12f);
            Surface(Load($"{Dressed}/Grass.mat"), "sparse_grass", 6f / 2.2f, new Color(0.95f, 1f, 0.9f), 0.9f, 1f, macro, 1f / 8f);
            Surface(Load($"{Dressed}/Field.mat"), "sparse_grass", 6f / 2.2f, new Color(1f, 1.04f, 0.9f), 0.9f, 1f, macro, 1f / 8f);
            Surface(Load($"{Dressed}/Asphalt.mat"), "asphalt_02", 6f / 3f, new Color(0.95f, 0.95f, 0.95f), 1f, 1f, macro, 1f / 6f);
            Surface(Load($"{Dressed}/Asphalt_Main.mat"), "asphalt_02", 6f / 3f, new Color(0.8f, 0.8f, 0.82f), 1f, 1f, macro, 1f / 6f);
            Surface(Load($"{Dressed}/Footpath.mat"), "red_brick_pavers", 6f / 1.8f, Color.white, 1f, 1f, macro, 1f / 10f);
            Surface(Load($"{Dressed}/Roof.mat"), "concrete_floor_worn_001", 6f / 3f, new Color(0.92f, 0.9f, 0.87f), 1f, 0.8f, macro, 1f / 6f);

            // Inside: terrazzo floor (UV unit 1.2 m), painted plaster walls and ceiling (3 m), oil-painted green dado.
            Surface(Load($"{GameGen}/I_Terrazzo.mat"), "terrazzo_tiles", 1.2f / 2f, Color.white, 1f, 0.7f);
            var soft = DetailGrey("painted_plaster_wall", 0.55f);
            var wallNor = Tex($"{Real}/Textures/painted_plaster_wall/painted_plaster_wall_nor_gl.jpg", false, true);
            Painted(Load($"{GameGen}/I_Plaster.mat"), new Color(0.93f, 0.9f, 0.81f), soft, wallNor, 1.5f, 0.35f, 0.08f);
            Painted(Load($"{GameGen}/I_Ceiling.mat"), new Color(0.95f, 0.94f, 0.91f), soft, wallNor, 1.0f, 0.2f, 0.03f);
            Painted(Load($"{GameGen}/I_Dado.mat"), new Color(0.56f, 0.68f, 0.6f), soft, wallNor, 1.5f, 0.25f, 0.5f);

            // Facades keep their KU window pattern; the real plaster scan is laid over it as fine detail.
            var grey = DetailGrey("painted_plaster_wall", 1.6f);
            var plasterNor = Tex($"{Real}/Textures/painted_plaster_wall/painted_plaster_wall_nor_gl.jpg", false, true);
            int facades = 0;
            foreach (var guid in AssetDatabase.FindAssets("Facade_ t:Material", new[] { Dressed }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || !m.name.StartsWith("Facade_")) continue;
                m.SetTexture("_DetailAlbedoMap", grey);
                m.SetTexture("_DetailNormalMap", plasterNor);
                m.SetTextureScale("_DetailAlbedoMap", new Vector2(6.4f, 3.6f)); // facade UV unit is 12.8 m x 7.2 m; plaster scan is 2 m
                m.SetFloat("_DetailAlbedoMapScale", 1f);
                m.SetFloat("_DetailNormalMapScale", 0.9f);
                m.EnableKeyword("_DETAIL_MULX2");
                EditorUtility.SetDirty(m);
                facades++;
            }
            // Main gate: keep each paint colour, add the real plaster grain (gate UVs are in metres, scan is 2 m).
            int gateMats = 0;
            foreach (var n in new[] { "Gate_Cream", "Gate_White", "Gate_Fascia", "Gate_Mauve" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/KU/Generated/Gate/{n}.mat");
                if (m == null) continue;
                Painted(m, m.GetColor("_BaseColor"), grey, plasterNor, 0.5f, 0.6f, m.GetFloat("_Smoothness"));
                m.SetFloat("_DetailAlbedoMapScale", 0.7f);
                gateMats++;
            }
            log.Append($"surfaces ok, {facades} facades, {gateMats} gate; ");
            log.Append(Sky());
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static Material Load(string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) throw new Exception("KU real assets: material not found " + path);
            return m;
        }

        // ---------------- surfaces ----------------

        static void Surface(Material m, string id, float tiling, Color tint, float smoothness, float normalScale,
            Texture2D macro = null, float macroTiling = 0f, bool useMask = true)
        {
            string p = $"{Real}/Textures/{id}/{id}";
            var diff = Tex(p + "_diff.jpg", true, false);
            var nor = Tex(p + "_nor_gl.jpg", false, true);
            m.SetTexture("_BaseMap", diff); m.mainTexture = diff;
            m.SetTextureScale("_BaseMap", Vector2.one * tiling); m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetColor("_BaseColor", tint); m.color = tint;
            m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", normalScale); m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            if (useMask)
            {
                var mask = ArmMask(id);
                m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", mask); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP");
            }
            else
            {
                m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", null); m.DisableKeyword("_OCCLUSIONMAP");
            }
            if (macro != null)
            {
                // Large, soft light/dark patches so the 2-4 m photo tile does not visibly repeat across a lawn.
                m.SetTexture("_DetailAlbedoMap", macro);
                m.SetTextureScale("_DetailAlbedoMap", Vector2.one * macroTiling);
                m.SetFloat("_DetailAlbedoMapScale", 1f);
                m.SetTexture("_DetailNormalMap", null);
                m.EnableKeyword("_DETAIL_MULX2");
            }
            else
            {
                m.SetTexture("_DetailAlbedoMap", null); m.SetTexture("_DetailNormalMap", null);
                m.DisableKeyword("_DETAIL_MULX2"); m.DisableKeyword("_DETAIL_SCALED");
            }
            EditorUtility.SetDirty(m);
        }

        // Plain painted surface (paint colour, real plaster grain only as faint detail so nothing visibly repeats).
        static void Painted(Material m, Color paint, Texture2D detail, Texture2D detailNor, float tiling, float normalScale, float smoothness)
        {
            m.SetTexture("_BaseMap", null); m.mainTexture = null;
            m.SetColor("_BaseColor", paint); m.color = paint;
            m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_OcclusionMap", null); m.DisableKeyword("_OCCLUSIONMAP");
            m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smoothness);
            m.SetTexture("_DetailAlbedoMap", detail); m.SetTexture("_DetailNormalMap", detailNor);
            m.SetTextureScale("_DetailAlbedoMap", Vector2.one * tiling);
            m.SetFloat("_DetailAlbedoMapScale", 1f); m.SetFloat("_DetailNormalMapScale", normalScale);
            m.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(m);
        }

        static Texture2D Tex(string path, bool srgb, bool normal, int maxSize = 2048)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) throw new Exception("KU real assets: texture not found " + path);
            bool dirty = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != type) { imp.textureType = type; dirty = true; }
            if (!normal && imp.sRGBTexture != srgb) { imp.sRGBTexture = srgb; dirty = true; }
            if (imp.maxTextureSize != maxSize) { imp.maxTextureSize = maxSize; dirty = true; }
            if (imp.anisoLevel != 8) { imp.anisoLevel = 8; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (imp.isReadable) { imp.isReadable = false; dirty = true; }
            if (imp.textureCompression != TextureImporterCompression.Compressed) { imp.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
            if (dirty) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D ReadJpg(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        // Pixels of an imported texture (EXR or JPG), read through a temporary uncompressed, readable import.
        static Color[] ReadImported(string path, out int w, out int h)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default; imp.sRGBTexture = false; imp.isReadable = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed; imp.mipmapEnabled = false;
            imp.SaveAndReimport();
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            w = t.width; h = t.height;
            var px = t.GetPixels();
            imp.isReadable = false; imp.textureCompression = TextureImporterCompression.Compressed; imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return px;
        }

        // Poly Haven ARM (R = ambient occlusion, G = roughness, B = metal) -> URP mask (R = metal, G = occlusion, A = smoothness).
        static Texture2D ArmMask(string id)
        {
            string outPath = $"{Out}/{id}_mask.png";
            if (!File.Exists(outPath))
            {
                var arm = ReadJpg($"{Real}/Textures/{id}/{id}_arm.jpg");
                var px = arm.GetPixels32();
                for (int i = 0; i < px.Length; i++) { var c = px[i]; px[i] = new Color32(c.b, c.r, 0, (byte)(255 - c.g)); }
                var o = new Texture2D(arm.width, arm.height, TextureFormat.RGBA32, false, true);
                o.SetPixels32(px);
                File.WriteAllBytes(outPath, o.EncodeToPNG());
                Object.DestroyImmediate(arm); Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(outPath);
            }
            return LinearPng(outPath);
        }

        static Texture2D LinearPng(string path)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp.sRGBTexture || imp.alphaSource != TextureImporterAlphaSource.FromInput || imp.anisoLevel != 8)
            {
                imp.sRGBTexture = false; imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.alphaIsTransparency = false;
                imp.anisoLevel = 8; imp.wrapMode = TextureWrapMode.Repeat;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Mean colour of a scan (gamma), used to tint it to the colour KU walls are actually painted.
        static Color Mean(string id)
        {
            var t = ReadJpg($"{Real}/Textures/{id}/{id}_diff.jpg");
            var px = t.GetPixels32(); double r = 0, g = 0, b = 0;
            foreach (var c in px) { r += Lin(c.r); g += Lin(c.g); b += Lin(c.b); }
            Object.DestroyImmediate(t);
            return new Color((float)(r / px.Length), (float)(g / px.Length), (float)(b / px.Length)); // linear
        }
        static double Lin(byte v) => Mathf.GammaToLinearSpace(v / 255f);

        static Color Toward(string id, Color target)
        {
            var mean = Mean(id); var t = target.linear;
            return new Color(t.r / mean.r, t.g / mean.g, t.b / mean.b).gamma;
        }

        // Grey (0.5-centred, sRGB) version of a scan for URP's multiply-x2 detail albedo.
        static Texture2D DetailGrey(string id, float contrast)
        {
            string outPath = $"{Out}/{id}_detail_{Mathf.RoundToInt(contrast * 100)}.png";
            if (!File.Exists(outPath))
            {
                var t = ReadJpg($"{Real}/Textures/{id}/{id}_diff.jpg");
                var px = t.GetPixels32(); double sum = 0;
                foreach (var c in px) sum += (c.r * 0.3 + c.g * 0.59 + c.b * 0.11);
                double mean = sum / px.Length;
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i]; double l = (c.r * 0.3 + c.g * 0.59 + c.b * 0.11) / mean;
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((float)(128 + (l - 1) * 128 * contrast)), 0, 255);
                    px[i] = new Color32(g, g, g, 255);
                }
                var o = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
                o.SetPixels32(px);
                File.WriteAllBytes(outPath, o.EncodeToPNG());
                Object.DestroyImmediate(t); Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(outPath);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(outPath);
            if (!imp.sRGBTexture || imp.anisoLevel != 8) { imp.sRGBTexture = true; imp.anisoLevel = 8; imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        // Tileable soft fbm, 0.5-centred: breaks up repetition of the ground photos over tens of metres.
        static Texture2D MacroNoise()
        {
            string outPath = $"{Out}/macro_variation.png";
            if (!File.Exists(outPath))
            {
                const int S = 256;
                var o = new Texture2D(S, S, TextureFormat.RGBA32, false);
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float n = 0, amp = 0.5f, norm = 0;
                        for (int oct = 0; oct < 4; oct++)
                        {
                            int period = 4 << oct;
                            n += amp * PeriodicNoise(x * period / (float)S, y * period / (float)S, period, oct + 7);
                            norm += amp; amp *= 0.5f;
                        }
                        n = n / norm * 2f - 1f;
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(128 + n * 52), 0, 255);
                        px[y * S + x] = new Color32(g, g, g, 255);
                    }
                o.SetPixels32(px);
                File.WriteAllBytes(outPath, o.EncodeToPNG());
                Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(outPath);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(outPath);
            if (!imp.sRGBTexture || imp.wrapMode != TextureWrapMode.Repeat) { imp.sRGBTexture = true; imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        static float Hash(int x, int y, int s) { unchecked { int h = x * 374761393 + y * 668265263 + s * 1013904223; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

        static float PeriodicNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int X0 = ((x0 % period) + period) % period, Y0 = ((y0 % period) + period) % period;
            int X1 = (X0 + 1) % period, Y1 = (Y0 + 1) % period;
            float a = Hash(X0, Y0, seed), b = Hash(X1, Y0, seed), c = Hash(X0, Y1, seed), d = Hash(X1, Y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        // ---------------- sky ----------------

        static string Sky()
        {
            string clampedPath = $"{Out}/sky_karachi_v3.exr";
            var px = ReadImported(SkySrc, out int W, out int H);

            // Sun: luminance-weighted direction of the brightest pixels.
            float max = 0; foreach (var c in px) max = Mathf.Max(max, c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f);
            Vector3 sunTex = Vector3.zero; Color hor = Color.black; int horN = 0;
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    var c = px[j * W + i]; float l = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                    var d = TexDir((i + 0.5f) / W, (j + 0.5f) / H);
                    if (l > max * 0.3f) sunTex += d * l;
                    if (d.y > 0.02f && d.y < 0.12f) { hor += c; horN++; }
                }
            sunTex.Normalize(); hor /= Mathf.Max(1, horN);
            float elevation = Mathf.Asin(sunTex.y) * Mathf.Rad2Deg;

            if (!File.Exists(clampedPath))
            {
                // Keep the sun disk bright for bloom but stop it swamping the ambient light baked from the sky.
                const float cap = 30f;
                float horL = hor.r * 0.2126f + hor.g * 0.7152f + hor.b * 0.0722f;
                var ground = new Color(1f, 0.92f, 0.8f) * horL * 0.95f;
                var o = new Texture2D(W, H, TextureFormat.RGBAFloat, false, true);
                for (int j = 0; j < H; j++)
                    for (int i = 0; i < W; i++)
                    {
                        int k = j * W + i;
                        var c = px[k]; float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        if (m > cap) c *= cap / m;
                        float y = TexDir((i + 0.5f) / W, (j + 0.5f) / H).y;
                        if (y < 0f) c = Color.Lerp(hor, ground, Mathf.SmoothStep(0f, 1f, -y / 0.08f));
                        c.a = 1; px[k] = c;
                    }
                o.SetPixels(px);
                File.WriteAllBytes(clampedPath, o.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
                Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(clampedPath);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(clampedPath);
            if (imp.mipmapEnabled || imp.wrapModeV != TextureWrapMode.Clamp)
            {
                imp.textureShape = TextureImporterShape.Texture2D; imp.mipmapEnabled = false;
                imp.wrapModeU = TextureWrapMode.Repeat; imp.wrapModeV = TextureWrapMode.Clamp;
                imp.maxTextureSize = 2048; imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            var skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(clampedPath);

            // Sun light: keep the KU azimuth the campus was lit for, take the elevation from the photo.
            Light sun = RenderSettings.sun;
            if (sun == null) foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) sun = l;
            float yaw = sun != null ? sun.transform.eulerAngles.y : -32f;
            var rot = Quaternion.Euler(elevation, yaw, 0f);
            Vector3 worldSun = -(rot * Vector3.forward);
            if (sun != null) { sun.transform.rotation = rot; RenderSettings.sun = sun; EditorUtility.SetDirty(sun); }

            // The panoramic skybox turns its mesh by _Rotation about Y; find the turn that puts the photo's sun on the light.
            float bestRot = 0, bestDot = -2;
            for (float a = 0; a < 360f; a += 0.25f)
            {
                float s = Mathf.Sin(a * Mathf.Deg2Rad), c = Mathf.Cos(a * Mathf.Deg2Rad);
                var w = new Vector3(c * sunTex.x - s * sunTex.z, sunTex.y, s * sunTex.x + c * sunTex.z);
                float dot = Vector3.Dot(w, worldSun);
                if (dot > bestDot) { bestDot = dot; bestRot = a; }
            }

            var path = $"{GameGen}/Sky_Karachi_HDRI.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Skybox/Panoramic");
            if (sky == null) { sky = new Material(sh); AssetDatabase.CreateAsset(sky, path); }
            sky.shader = sh;
            sky.SetTexture("_MainTex", skyTex);
            sky.SetFloat("_Mapping", 1f); sky.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT"); sky.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            sky.SetFloat("_ImageType", 0f); sky.SetFloat("_MirrorOnBack", 0f); sky.SetFloat("_Layout", 0f);
            sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f));
            sky.SetFloat("_Exposure", 1.0f);
            sky.SetFloat("_Rotation", bestRot);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.8f;
            // Haze takes its colour from the photo's horizon, lifted toward Karachi's dusty white.
            var fog = Color.Lerp(new Color(hor.r, hor.g, hor.b).gamma, new Color(0.78f, 0.78f, 0.76f), 0.5f);
            fog.a = 1; RenderSettings.fogColor = fog;
            DynamicGI.UpdateEnvironment();
            return $"sky ok: photo sun elevation {elevation:F1}, peak {max:F0}, rotation {bestRot:F2} (match {bestDot:F4}), fog {fog}";
        }

        // Direction in the photo for lat-long UV (same mapping as Unity's panoramic skybox).
        static Vector3 TexDir(float u, float v)
        {
            float lon = (0.5f - u) * 2f * Mathf.PI, th = (1f - v) * Mathf.PI;
            return new Vector3(Mathf.Sin(th) * Mathf.Cos(lon), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(lon));
        }

        // ---------------- furniture ----------------

        struct PropDef { public Prop prop; public string id; public float yaw; public bool collider; public Color tint; }

        public static GameObject[] Props()
        {
            Directory.CreateDirectory(Out);
            NameLayer();
            // Scans face +Z (chair backs at -Z); props face +X in the builder, so turn them 90 degrees.
            var defs = new[]
            {
                new PropDef { prop = Prop.SchoolChair, id = "SchoolChair_01", yaw = 90f, collider = false, tint = Color.white },
                new PropDef { prop = Prop.SchoolDesk, id = "SchoolDesk_01", yaw = 90f, collider = true, tint = Color.white },
                new PropDef { prop = Prop.OfficeDesk, id = "metal_office_desk", yaw = 90f, collider = true, tint = Color.white },
                new PropDef { prop = Prop.Monobloc, id = "plastic_monobloc_chair_01", yaw = 90f, collider = false, tint = Color.white },
                new PropDef { prop = Prop.SteelShelf, id = "steel_frame_shelves_01", yaw = 90f, collider = true, tint = Color.white },
            };
            var result = new GameObject[(int)Prop.Count];
            foreach (var d in defs)
            {
                string dir = $"{Real}/Models/{d.id}";
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}/{d.id}.fbx");
                if (fbx == null) throw new Exception("KU real assets: model not found " + d.id);
                var mat = PropMaterial(d.id, dir, d.tint);

                var root = new GameObject("Prop_" + d.prop);
                var model = (GameObject)Object.Instantiate(fbx);
                model.name = d.id;
                model.transform.SetParent(root.transform, false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.Euler(0, d.yaw, 0) * fbx.transform.localRotation; // keep the FBX's own up-axis fix
                Bounds b = default; bool any = false;
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.BlendProbes;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PropLayer;
                if (d.collider)
                {
                    var bc = root.AddComponent<BoxCollider>();
                    bc.center = b.center; bc.size = b.size; // root sits at the origin with no rotation here
                }
                var prefabPath = $"{Out}/Prop_{d.prop}.prefab";
                result[(int)d.prop] = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        static Material PropMaterial(string id, string dir, Color tint)
        {
            var files = Directory.GetFiles($"{dir}/textures").Select(f => f.Replace('\\', '/')).Where(f => !f.EndsWith(".meta")).ToArray();
            string F(params string[] keys) => files.FirstOrDefault(f => keys.Any(k => Path.GetFileName(f).Contains(k)));
            string diffP = F("_diff"), norP = F("_nor_gl"), metP = F("_metal"), roughP = F("_rough");

            string maskPath = $"{Out}/{id}_mask.png";
            if (!File.Exists(maskPath))
            {
                var rough = ReadImported(roughP, out int w, out int h);
                Color[] metal = metP != null ? ReadImported(metP, out int mw, out int mh) : null;
                if (metal != null && metal.Length != rough.Length) metal = null;
                var px = new Color32[rough.Length];
                for (int i = 0; i < px.Length; i++)
                {
                    float m = metal != null ? metal[i].r : 0f;
                    px[i] = new Color32((byte)(Mathf.Clamp01(m) * 255), 255, 0, (byte)(Mathf.Clamp01(1f - rough[i].r) * 255));
                }
                var o = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                o.SetPixels32(px);
                File.WriteAllBytes(maskPath, o.EncodeToPNG());
                Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(maskPath);
            }
            var mask = LinearPng(maskPath);

            var path = $"{Out}/{id}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(GraphicsSettings.currentRenderPipeline.defaultShader); AssetDatabase.CreateAsset(mat, path); }
            mat.enableInstancing = true;
            var diff = Tex(diffP, true, false, 1024);
            mat.SetTexture("_BaseMap", diff); mat.mainTexture = diff;
            mat.SetColor("_BaseColor", tint); mat.color = tint;
            mat.SetTexture("_BumpMap", Tex(norP, false, true, 1024)); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", mask); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f); mat.SetFloat("_Metallic", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void NameLayer()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            var el = layers.GetArrayElementAtIndex(PropLayer);
            if (string.IsNullOrEmpty(el.stringValue)) { el.stringValue = "KUProps"; tm.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }
}
