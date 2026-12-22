// Neem trees for the campus, built from real photographs:
//  - a foliage cluster texture composed from the photographed compound-leaf sprigs of Poly Haven's jacaranda
//    (pinnate leaflets, very close to neem), with alpha;
//  - trunks and limbs with a real bark scan (bark_brown_02);
//  - a crown of alpha-cut leaf cards with rounded normals so the crown shades like one soft volume.
// LOD0 = trunk, limbs, twigs and ~60 cards; LOD1 = trunk and ~14 big cards.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace KU.EditorTools
{
    public static class KUTrees
    {
        const string Real = "Assets/KU/Real";
        const string Out = "Assets/KU/Generated/Real";
        static readonly Vector3 CrownC = new Vector3(0, 5.0f, 0);
        static readonly Vector3 CrownR = new Vector3(3.5f, 1.9f, 3.5f);

        // ---------------- materials ----------------

        public static void Materials(Material trunk, Material leaves, Material leavesDark)
        {
            Directory.CreateDirectory(Out);
            var cluster = ClusterTexture();
            Leaf(leaves, cluster, new Color(0.78f, 0.9f, 0.68f));
            Leaf(leavesDark, cluster, new Color(0.56f, 0.7f, 0.5f));

            string b = $"{Real}/Textures/bark_brown_02/bark_brown_02";
            var diff = Tex(b + "_diff.jpg", true, false); var nor = Tex(b + "_nor_gl.jpg", false, true);
            trunk.SetTexture("_BaseMap", diff); trunk.mainTexture = diff;
            trunk.SetTextureScale("_BaseMap", Vector2.one);
            var tint = new Color(0.78f, 0.74f, 0.7f); trunk.SetColor("_BaseColor", tint); trunk.color = tint;
            trunk.SetTexture("_BumpMap", nor); trunk.SetFloat("_BumpScale", 1.2f); trunk.EnableKeyword("_NORMALMAP");
            trunk.SetFloat("_Smoothness", 0.12f); trunk.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(trunk);
        }

        static void Leaf(Material m, Texture2D tex, Color tint)
        {
            m.SetTexture("_BaseMap", tex); m.mainTexture = tex;
            m.SetColor("_BaseColor", tint); m.color = tint;
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.42f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetFloat("_Smoothness", 0.22f); m.SetFloat("_Metallic", 0f);
            m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
        }

        static Texture2D Tex(string path, bool srgb, bool normal)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != type || (!normal && imp.sRGBTexture != srgb) || imp.anisoLevel != 8)
            { imp.textureType = type; if (!normal) imp.sRGBTexture = srgb; imp.anisoLevel = 8; imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------- foliage cluster texture ----------------

        struct Sprig { public Vector2 b, t; }   // stem base and tip, in source pixels (y down)

        static Texture2D ClusterTexture()
        {
            string outPath = $"{Out}/neem_cluster.png";
            if (!File.Exists(outPath))
            {
                var diff = Load($"{Real}/Trees/jacaranda_tree_leaves_diff_1k.png");
                var alpha = Load($"{Real}/Trees/jacaranda_tree_leaves_alpha_1k.png");
                int SW = diff.width, SH = diff.height;
                var dpx = diff.GetPixels(); var apx = alpha.GetPixels();
                // The three photographed sprigs in the atlas.
                var sprigs = new[]
                {
                    new Sprig { b = new Vector2(165, 232), t = new Vector2(1012, 238) },
                    new Sprig { b = new Vector2(2, 506), t = new Vector2(440, 520) },
                    new Sprig { b = new Vector2(1022, 824), t = new Vector2(255, 868) },
                };

                // Each sprig keeps only its own pixels: flood-fill the alpha from its stem base.
                var label = new int[SW * SH];
                for (int si = 0; si < sprigs.Length; si++) Flood(apx, label, SW, SH, sprigs[si].b, si + 1);

                const int N = 1024;
                var col = new Color[N * N]; var a = new float[N * N];
                var r = new Random(5);
                float F() => (float)r.NextDouble();

                void Draw(int si, Vector2 baseP, float ang, float len, bool flip, float shade)
                {
                    var s = sprigs[si];
                    Vector2 sd = s.t - s.b; float sl = sd.magnitude; sd /= sl; var sp = new Vector2(-sd.y, sd.x);
                    float k = len / sl;
                    var dd = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)); var dp = new Vector2(-dd.y, dd.x);
                    float half = sl * 0.42f * k;
                    // destination bounds
                    var p0 = baseP; var p1 = baseP + dd * len;
                    int x0 = Mathf.Max(0, (int)(Mathf.Min(p0.x, p1.x) - half)), x1 = Mathf.Min(N - 1, (int)(Mathf.Max(p0.x, p1.x) + half));
                    int y0 = Mathf.Max(0, (int)(Mathf.Min(p0.y, p1.y) - half)), y1 = Mathf.Min(N - 1, (int)(Mathf.Max(p0.y, p1.y) + half));
                    var tintS = new Color(shade * (0.92f + F() * 0.16f), shade * (0.95f + F() * 0.1f), shade * (0.85f + F() * 0.2f));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            var q = new Vector2(x, y) - baseP;
                            float lx = Vector2.Dot(q, dd) / k, ly = Vector2.Dot(q, dp) / k;
                            if (flip) ly = -ly;
                            var src = s.b + sd * lx + sp * ly; // source pixel (y down)
                            if (src.x < 0 || src.y < 0 || src.x >= SW - 1 || src.y >= SH - 1) continue;
                            float sx = src.x, sy = SH - 1 - src.y; // texture rows go bottom-up
                            if (label[Mathf.RoundToInt(sy) * SW + Mathf.RoundToInt(sx)] != si + 1) continue;
                            float al = Bilinear(apx, SW, sx, sy).r;
                            float rad = (new Vector2(x, y) - new Vector2(N / 2f, N / 2f)).magnitude;
                            al *= Mathf.Clamp01((508f - rad) / 30f);
                            if (al < 0.02f) continue;
                            var c = Bilinear(dpx, SW, sx, sy) * tintS;
                            int i = y * N + x;
                            col[i] = Color.Lerp(col[i], c, al); a[i] = Mathf.Max(a[i], al);
                        }
                }

                // Back layer (shaded), then outward-radiating sprigs, then a few in front.
                for (int pass = 0; pass < 3; pass++)
                {
                    int n = pass == 0 ? 6 : pass == 1 ? 11 : 4;
                    float shade = pass == 0 ? 0.72f : pass == 1 ? 0.95f : 1.05f;
                    for (int i = 0; i < n; i++)
                    {
                        float ang = (i + F() * 0.7f) / n * Mathf.PI * 2f + pass * 0.9f;
                        float rb = pass == 2 ? 10f + F() * 30f : 20f + F() * 40f;
                        var bp = new Vector2(N / 2f, N / 2f) + new Vector2(Mathf.Cos(ang + Mathf.PI), Mathf.Sin(ang + Mathf.PI)) * rb * 0.3f
                                 + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rb * 0.2f;
                        float len = pass == 2 ? 260f + F() * 100f : 340f + F() * 50f;
                        Draw(r.Next(sprigs.Length), bp, ang, len, F() < 0.5f, shade);
                    }
                }

                // Fill transparent texels with the mean leaf colour so mipmaps do not get dark fringes.
                Color mean = Color.black; double w = 0;
                for (int i = 0; i < col.Length; i++) if (a[i] > 0.5f) { mean += col[i]; w++; }
                mean /= (float)System.Math.Max(1, w);
                var px = new Color32[N * N];
                for (int i = 0; i < px.Length; i++)
                {
                    var c = a[i] > 0.02f ? Color.Lerp(mean, col[i], Mathf.Clamp01(a[i] * 2f)) : mean;
                    px[i] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), (byte)(Mathf.Clamp01(a[i]) * 255));
                }
                var o = new Texture2D(N, N, TextureFormat.RGBA32, false);
                o.SetPixels32(px);
                File.WriteAllBytes(outPath, o.EncodeToPNG());
                Object.DestroyImmediate(o); Object.DestroyImmediate(diff); Object.DestroyImmediate(alpha);
                AssetDatabase.ImportAsset(outPath);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(outPath);
            if (!imp.mipMapsPreserveCoverage || !imp.alphaIsTransparency)
            {
                imp.sRGBTexture = true; imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.alphaIsTransparency = true;
                imp.mipMapsPreserveCoverage = true; imp.alphaTestReferenceValue = 0.42f;
                imp.wrapMode = TextureWrapMode.Clamp; imp.anisoLevel = 4; imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        static void Flood(Color[] apx, int[] label, int w, int h, Vector2 baseTopDown, int id)
        {
            // start at the most opaque pixel near the stem base
            int bx = Mathf.Clamp(Mathf.RoundToInt(baseTopDown.x), 0, w - 1), by = Mathf.Clamp(h - 1 - Mathf.RoundToInt(baseTopDown.y), 0, h - 1);
            int sx = bx, sy = by; float best = -1;
            for (int dy = -12; dy <= 12; dy++)
                for (int dx = -12; dx <= 12; dx++)
                {
                    int x = bx + dx, y = by + dy; if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    float a = apx[y * w + x].r; if (a > best) { best = a; sx = x; sy = y; }
                }
            var q = new Queue<int>(); q.Enqueue(sy * w + sx); label[sy * w + sx] = id;
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, y = i / w;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : k == 4 || k == 6 ? 1 : k == 5 || k == 7 ? -1 : 0);
                    int ny = y + (k == 2 ? 1 : k == 3 ? -1 : k == 4 || k == 5 ? 1 : k == 6 || k == 7 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int j = ny * w + nx;
                    if (label[j] != 0 || apx[j].r < 0.15f) continue;
                    label[j] = id; q.Enqueue(j);
                }
            }
        }

        static Texture2D Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        static Color Bilinear(Color[] px, int w, float x, float y)
        {
            int x0 = (int)x, y0 = (int)y; float fx = x - x0, fy = y - y0;
            var a = px[y0 * w + x0]; var b = px[y0 * w + x0 + 1]; var c = px[(y0 + 1) * w + x0]; var d = px[(y0 + 1) * w + x0 + 1];
            return Color.Lerp(Color.Lerp(a, b, fx), Color.Lerp(c, d, fx), fy);
        }

        // ---------------- meshes ----------------

        class MB
        {
            public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>();
            public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>();
            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateTangents(); m.RecalculateBounds();
                return m;
            }
        }

        // Tapered tube with bark UVs in metres (u around, v along) so the 1 m bark scan keeps its real size.
        static void Limb(MB m, Vector3 a, Vector3 b, float r0, float r1, int sides)
        {
            var axis = (b - a); float len = axis.magnitude; axis /= len;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var up = Vector3.Cross(side, axis);
            int s0 = m.v.Count; float circ = Mathf.PI * (r0 + r1);
            for (int i = 0; i <= sides; i++)
            {
                float ang = i * Mathf.PI * 2f / sides;
                var d = side * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                float u = (float)i / sides * circ;
                m.v.Add(a + d * r0); m.n.Add(d); m.uv.Add(new Vector2(u, 0));
                m.v.Add(b + d * r1); m.n.Add(d); m.uv.Add(new Vector2(u, len));
            }
            for (int i = 0; i < sides; i++)
            {
                int k = s0 + i * 2;
                m.t.Add(k); m.t.Add(k + 1); m.t.Add(k + 3);
                m.t.Add(k); m.t.Add(k + 3); m.t.Add(k + 2);
            }
        }

        static Vector3 CrownNormal(Vector3 p)
        {
            var q = p - CrownC;
            return new Vector3(q.x / (CrownR.x * CrownR.x), q.y / (CrownR.y * CrownR.y) + 0.12f, q.z / (CrownR.z * CrownR.z)).normalized;
        }

        static void Card(MB m, Vector3 c, Vector3 normal, float half, float spin, bool flipU)
        {
            var tA = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            var tB = Vector3.Cross(normal, tA);
            var q = Quaternion.AngleAxis(spin, normal);
            tA = q * tA; tB = q * tB;
            int s = m.v.Count;
            var corners = new[] { c - tA * half - tB * half, c + tA * half - tB * half, c + tA * half + tB * half, c - tA * half + tB * half };
            var uvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            for (int i = 0; i < 4; i++)
            {
                m.v.Add(corners[i]);
                m.n.Add(Vector3.Lerp(normal, CrownNormal(corners[i]), 0.8f).normalized);
                var uv = uvs[i]; if (flipU) uv.x = 1 - uv.x; m.uv.Add(uv);
            }
            m.t.Add(s); m.t.Add(s + 2); m.t.Add(s + 1);
            m.t.Add(s); m.t.Add(s + 3); m.t.Add(s + 2);
        }

        static Vector3 RandDir(Random r)
        {
            float z = (float)r.NextDouble() * 2f - 1f, a = (float)r.NextDouble() * Mathf.PI * 2f, s = Mathf.Sqrt(1 - z * z);
            return new Vector3(s * Mathf.Cos(a), z, s * Mathf.Sin(a));
        }

        // Near tree: trunk, 3-4 limbs, twigs out to the crown, and leaf cards (dark inner, light outer/top).
        public static void Near(int seed, out Mesh trunk, out Mesh dark, out Mesh light)
        {
            var r = new Random(77 + seed); float F() => (float)r.NextDouble();
            var wood = new MB(); var dk = new MB(); var lt = new MB();
            var fork = new Vector3(F() * 0.3f - 0.15f, 2.2f + F() * 0.3f, F() * 0.3f - 0.15f);
            Limb(wood, Vector3.zero, fork, 0.32f, 0.22f, 8);
            Limb(wood, new Vector3(0, -0.05f, 0), new Vector3(0, 0.35f, 0), 0.42f, 0.32f, 8); // root flare
            int limbs = 3 + seed % 2;
            for (int i = 0; i < limbs; i++)
            {
                float a = (i + F() * 0.5f) * Mathf.PI * 2f / limbs;
                var end = new Vector3(Mathf.Cos(a) * (1.4f + F() * 0.9f), 4.2f + F() * 0.8f, Mathf.Sin(a) * (1.4f + F() * 0.9f));
                Limb(wood, fork, end, 0.17f, 0.07f, 6);
                for (int k = 0; k < 2; k++)
                {
                    float b = a + (F() - 0.5f) * 1.4f;
                    var tip = new Vector3(Mathf.Cos(b) * (2.4f + F() * 0.9f), 5.0f + F() * 0.9f, Mathf.Sin(b) * (2.4f + F() * 0.9f));
                    Limb(wood, end, tip, 0.06f, 0.025f, 4);
                }
            }
            for (int i = 0; i < 62; i++)
            {
                var d = RandDir(r);
                if (d.y < -0.55f) d.y = -0.55f + F() * 0.2f;
                float f = 0.5f + 0.5f * Mathf.Sqrt(F());
                var c = CrownC + Vector3.Scale(d.normalized, CrownR) * f;
                var nrm = (d + RandDir(r) * 0.55f).normalized;
                bool outer = f > 0.78f && d.y > -0.2f;
                Card(outer ? lt : dk, c, nrm, 1.15f + F() * 0.55f, F() * 360f, F() < 0.5f);
            }
            trunk = wood.ToMesh("NeemTrunk" + seed); dark = dk.ToMesh("NeemCardsDark" + seed); light = lt.ToMesh("NeemCardsLight" + seed);
        }

        // Far tree: plain trunk and a few big cards.
        public static void Far(out Mesh trunk, out Mesh crown)
        {
            var r = new Random(9); float F() => (float)r.NextDouble();
            var wood = new MB(); var cr = new MB();
            Limb(wood, Vector3.zero, new Vector3(0, 3.6f, 0), 0.3f, 0.16f, 5);
            for (int i = 0; i < 14; i++)
            {
                var d = RandDir(r); if (d.y < -0.4f) d.y = -0.4f;
                var c = CrownC + Vector3.Scale(d.normalized, CrownR) * (0.35f + F() * 0.4f);
                Card(cr, c, (d + RandDir(r) * 0.4f).normalized, 2.3f + F() * 0.6f, F() * 360f, F() < 0.5f);
            }
            trunk = wood.ToMesh("NeemFarTrunk"); crown = cr.ToMesh("NeemFarCrown");
        }
    }
}
