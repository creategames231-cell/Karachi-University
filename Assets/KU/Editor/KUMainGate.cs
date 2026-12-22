// The University of Karachi main gate on University Road, modelled from the photos in OneDrive\KU\locations\01_main_gate:
// two pointed (Mughal) arches over the two carriageways, white banded pillars, a brick-jaali niche in the middle with the
// tree-of-pigeons sculpture and a yellow/black kerbed planter, a cream band reading UNIVERSITY OF KARACHI with the KU
// emblem and calligraphy, tall cream towers with brick-jaali arched panels and white caps, lower side towers, mauve-panelled
// boundary walls, white steel grille gates (one lane open), and outside: the marble monument on its flag-painted island,
// the black granite UNIVERSITY OF KARACHI wall, and University Road.
// Local frame: origin at the middle of the gate on the ground, +Z into the campus, +X to the right when walking in.
using System.Collections.Generic;
using System.IO;
using KU;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace KU.EditorTools
{
    public static class KUMainGate
    {
        public const string Name = "Main Gate (University Road)";
        public const float GapRadius = 22.5f;   // the boundary wall is cut this far around the gate
        const string Gen = "Assets/KU/Generated/Gate";

        enum S { Cream, White, Lattice, Fascia, Steel, Decal, Kerb, Marble, Granite, Flag, Mauve, Bronze, Inscription, Leaves, Asphalt, Paint, Count }

        // Wall layout across the road (metres from the centre line).
        const float D = 1.2f;                         // half thickness of the arch wall
        const float PierIn = 1.4f, PierOut = 2.7f;     // central white pillars
        const float LaneOut = 11.7f, OuterPier = 13.0f; // lane openings and outer pillars
        const float TowerOut = 16.4f;                  // main towers
        const float SideIn = 18.5f, SideOut = 21.0f;   // lower side towers
        const float Spring = 3.6f, Apex = 7.0f, BandLo = 7.7f, BandHi = 9.0f, TowerH = 11.0f;

        // ---------------- placement helpers used by the campus dresser ----------------

        // First point where the main road, walked from its outer end, crosses the campus boundary.
        public static bool Locate(List<Vector2> road, List<Vector2> boundary, out Vector2 centre, out Vector2 inward)
        {
            centre = default; inward = Vector2.up;
            for (int i = 0; i < road.Count - 1; i++)
                for (int k = 0; k < boundary.Count; k++)
                    if (KUGeo.SegHit(road[i], road[i + 1], boundary[k], boundary[(k + 1) % boundary.Count], out var t, out _))
                    {
                        centre = road[i] + (road[i + 1] - road[i]) * t;
                        inward = (road[i + 1] - road[i]).normalized;
                        return true;
                    }
            return false;
        }

        static List<Vector2> CircleHits(List<Vector2> loop, Vector2 c, float r)
        {
            var hits = new List<Vector2>();
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 a = loop[i], b = loop[(i + 1) % loop.Count], d = b - a, f = a - c;
                float A = Vector2.Dot(d, d), B = 2 * Vector2.Dot(f, d), C = Vector2.Dot(f, f) - r * r, disc = B * B - 4 * A * C;
                if (disc < 0 || A < 1e-6f) continue;
                float sq = Mathf.Sqrt(disc);
                foreach (var t in new[] { (-B - sq) / (2 * A), (-B + sq) / (2 * A) }) if (t >= 0 && t <= 1) hits.Add(a + d * t);
            }
            return hits;
        }

        // ---------------- build ----------------

        public static GameObject Build(Transform parent, Vector2 centre, Vector2 inward, List<Vector2> boundary, List<Vector2> road, Material asphalt, Material leaves)
        {
            Directory.CreateDirectory(Gen);
            var mats = Materials(asphalt, leaves);

            var root = new GameObject(Name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(centre.x, 0, centre.y);
            root.transform.rotation = Quaternion.LookRotation(new Vector3(inward.x, 0, inward.y), Vector3.up);
            Vector3 Local(Vector2 w) => root.transform.InverseTransformPoint(new Vector3(w.x, 0, w.y));

            var b = new B();
            ArchWall(b);
            Pillars(b);
            Band(b);
            for (int s = -1; s <= 1; s += 2) { Tower(b, s); SideTower(b, s); }
            CentrePiece(b);
            Gates(b);

            // Boundary wings: from each side tower to where the campus wall leaves the gap around the gate.
            foreach (var h in CircleHits(boundary, centre, GapRadius))
            {
                var l = Local(h);
                float s = Mathf.Sign(l.x);
                var from = new Vector3(s * SideOut, 0, 0);
                if ((l - from).magnitude > 0.5f) PanelWall(b, from, l);
            }

            Monument(b, new Vector3(-16f, 0, -25f));
            NameWall(b, root.transform, new Vector3(12.5f, 0, -31f), -22f);

            var gate = Attach(root.transform, "Gate", b.m.ToMesh("KU_MainGate"), mats, true);
            gate.gameObject.isStatic = true;

            // Name on the band, both faces.
            for (int f = -1; f <= 1; f += 2)
            {
                var t = Text(root.transform, "UNIVERSITY OF KARACHI", new Vector3(0, (BandLo + BandHi) * 0.5f + 0.05f, f * (D + 0.13f)), new Color(0.1f, 0.09f, 0.08f), 0.115f, true);
                t.transform.localRotation = Quaternion.Euler(0, f > 0 ? 180 : 0, 0);
            }

            Approach(parent, root.transform, road, mats);
            return root;
        }

        // ---------------- pieces ----------------

        static float ArchY(float x, float a, float bb, float ys, float ya)
        {
            float c = (a + bb) * 0.5f, w = (bb - a) * 0.5f, u = Mathf.Clamp01(Mathf.Abs(x - c) / w);
            return ys + (ya - ys) * (0.72f * Mathf.Sqrt(1 - u * u) + 0.28f * (1 - u));
        }

        // Cream wall between the outer pillars with the two lane arches and the shallow central niche.
        static void ArchWall(B b)
        {
            var xs = new List<float> { -OuterPier, OuterPier };
            void Span(float a, float c, int n) { for (int i = 0; i <= n; i++) xs.Add(Mathf.Lerp(a, c, i / (float)n)); }
            Span(-LaneOut, -PierOut, 28); Span(PierOut, LaneOut, 28); Span(-PierIn, PierIn, 14);
            xs.Sort();
            const float nicheApex = 5.7f, nicheDepth = 0.35f;
            for (int i = 0; i < xs.Count - 1; i++)
            {
                float xa = xs[i], xb = xs[i + 1]; if (xb - xa < 1e-4f) continue;
                float xm = (xa + xb) * 0.5f;
                bool lane = Mathf.Abs(xm) > PierOut && Mathf.Abs(xm) < LaneOut;
                bool niche = Mathf.Abs(xm) < PierIn;
                float ya = 0, yb = 0;
                if (lane)
                {
                    float a = xm < 0 ? -LaneOut : PierOut, c = xm < 0 ? -PierOut : LaneOut;
                    ya = ArchY(xa, a, c, Spring, Apex); yb = ArchY(xb, a, c, Spring, Apex);
                    var inner = new Vector3((a + c) * 0.5f, Spring - 1f, 0);
                    var q0 = new Vector3(xa, ya, -D); var q1 = new Vector3(xb, yb, -D);
                    b.Face(S.Cream, q0, q1, new Vector3(xb, yb, D), new Vector3(xa, ya, D), inner - (q0 + q1) * 0.5f);
                }
                else if (niche)
                {
                    ya = ArchY(xa, -PierIn, PierIn, Spring, nicheApex); yb = ArchY(xb, -PierIn, PierIn, Spring, nicheApex);
                    for (int f = -1; f <= 1; f += 2)
                    {
                        float zf = f * D, zp = f * (D - nicheDepth);
                        b.Face(S.Lattice, new Vector3(xa, 0, zp), new Vector3(xb, 0, zp), new Vector3(xb, yb, zp), new Vector3(xa, ya, zp), new Vector3(0, 0, f));
                        var inner = new Vector3(0, Spring - 1f, (zf + zp) * 0.5f);
                        var q0 = new Vector3(xa, ya, zf); var q1 = new Vector3(xb, yb, zf);
                        b.Face(S.Cream, q0, q1, new Vector3(xb, yb, zp), new Vector3(xa, ya, zp), inner - (q0 + q1) * 0.5f);
                    }
                }
                for (int f = -1; f <= 1; f += 2)
                    b.Face(S.Cream, new Vector3(xa, ya, f * D), new Vector3(xb, yb, f * D), new Vector3(xb, BandLo, f * D), new Vector3(xa, BandLo, f * D), new Vector3(0, 0, f));
            }
        }

        // White pillars with horizontal bands (as in the photos), capitals and plinths.
        static void Pillars(B b)
        {
            foreach (var (x0, x1) in new[] { (-OuterPier, -LaneOut), (-PierOut, -PierIn), (PierIn, PierOut), (LaneOut, OuterPier) })
            {
                float w = x1 - x0, cx = (x0 + x1) * 0.5f, depth = 2 * D + 0.3f;
                b.Box(S.White, new Vector3(cx, Spring * 0.5f, 0), new Vector3(w - 0.12f, Spring, depth - 0.12f));
                for (float y = 0.35f; y < Spring - 0.4f; y += 0.56f)
                    b.Box(S.White, new Vector3(cx, y + 0.24f, 0), new Vector3(w, 0.48f, depth));
                b.Box(S.White, new Vector3(cx, 0.16f, 0), new Vector3(w + 0.12f, 0.32f, depth + 0.12f));
                b.Box(S.White, new Vector3(cx, Spring - 0.12f, 0), new Vector3(w + 0.2f, 0.24f, depth + 0.2f));
            }
        }

        // Name band with mouldings, cornice, emblem and calligraphy medallions.
        static void Band(B b)
        {
            float half = OuterPier;
            b.Box(S.Fascia, new Vector3(0, (BandLo + BandHi) * 0.5f, 0), new Vector3(2 * half, BandHi - BandLo, 2 * D + 0.2f));
            b.Box(S.White, new Vector3(0, BandLo - 0.05f, 0), new Vector3(2 * half + 0.1f, 0.12f, 2 * D + 0.3f));
            b.Box(S.White, new Vector3(0, BandHi + 0.12f, 0), new Vector3(2 * half + 0.3f, 0.24f, 2 * D + 0.5f));
            b.Box(S.White, new Vector3(0, BandHi + 0.3f, 0), new Vector3(2 * half + 0.1f, 0.12f, 2 * D + 0.3f));
            for (int f = -1; f <= 1; f += 2)
            {
                float z = f * (D + 0.012f);
                b.Decal(new Vector3(0, 6.55f, z), 1.45f, 1.45f, f, new Rect(0, 0, 0.5f, 1));        // KU emblem
                b.Decal(new Vector3(-3.3f, 6.35f, z), 1.2f, 0.6f, f, new Rect(0.5f, 0.5f, 0.5f, 0.5f)); // calligraphy
                b.Decal(new Vector3(3.3f, 6.35f, z), 1.2f, 0.6f, f, new Rect(0.5f, 0, 0.5f, 0.5f));
            }
        }

        static void LatticeArchPanel(B b, Vector3 c, float w, float y0, float y1, Vector3 n)
        {
            // Pointed-arch brick-jaali panel on a face with normal n (axis aligned), centred at c (on the face).
            var side = Vector3.Cross(Vector3.up, n).normalized;
            const int N = 12; float apex = y1, spring = y1 - w * 0.45f;
            for (int i = 0; i < N; i++)
            {
                float a = -w / 2 + w * i / N, bb = -w / 2 + w * (i + 1) / N;
                float ta = ArchY(a, -w / 2, w / 2, spring, apex), tb = ArchY(bb, -w / 2, w / 2, spring, apex);
                b.Face(S.Lattice, c + side * a + Vector3.up * y0, c + side * bb + Vector3.up * y0, c + side * bb + Vector3.up * tb, c + side * a + Vector3.up * ta, n);
            }
            b.Box(S.White, c + Vector3.up * (y0 - 0.06f) - n * 0.02f, Abs(side * (w + 0.3f)) + Vector3.up * 0.12f + Abs(n) * 0.16f);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static void Tower(B b, int s)
        {
            float cx = s * (OuterPier + TowerOut) * 0.5f, w = TowerOut - OuterPier, d = 3.4f;
            b.Box(S.Cream, new Vector3(cx, TowerH * 0.5f, 0), new Vector3(w, TowerH, d));
            b.Box(S.White, new Vector3(cx, 0.3f, 0), new Vector3(w + 0.2f, 0.6f, d + 0.2f));
            b.Box(S.White, new Vector3(cx, TowerH + 0.2f, 0), new Vector3(w + 0.6f, 0.4f, d + 0.6f));
            b.Box(S.White, new Vector3(cx, TowerH + 0.5f, 0), new Vector3(w + 0.2f, 0.2f, d + 0.2f));
            b.Box(S.White, new Vector3(cx, TowerH - 0.5f, 0), new Vector3(w + 0.12f, 0.14f, d + 0.12f));
            for (int f = -1; f <= 1; f += 2)
                LatticeArchPanel(b, new Vector3(cx, 0, f * (d * 0.5f + 0.01f)), w - 1.0f, 1.0f, TowerH - 1.3f, new Vector3(0, 0, f));
            LatticeArchPanel(b, new Vector3(s * (TowerOut + 0.01f), 0, 0), d - 1.0f, 1.0f, TowerH - 1.3f, new Vector3(s, 0, 0));
        }

        static void SideTower(B b, int s)
        {
            float cx = s * (SideIn + SideOut) * 0.5f, w = SideOut - SideIn, d = 2.6f, h = 7.4f;
            b.Box(S.Cream, new Vector3(cx, h * 0.5f, 0), new Vector3(w, h, d));
            b.Box(S.White, new Vector3(cx, 0.25f, 0), new Vector3(w + 0.16f, 0.5f, d + 0.16f));
            b.Box(S.White, new Vector3(cx, h + 0.15f, 0), new Vector3(w + 0.5f, 0.3f, d + 0.5f));
            for (int f = -1; f <= 1; f += 2)
                LatticeArchPanel(b, new Vector3(cx, 0, f * (d * 0.5f + 0.01f)), w - 0.8f, 0.9f, h - 1.0f, new Vector3(0, 0, f));
            // low wall joining the main tower, with a mauve panel each side
            float wx = s * (TowerOut + SideIn) * 0.5f, ww = SideIn - TowerOut;
            b.Box(S.Cream, new Vector3(wx, 1.6f, 0), new Vector3(ww, 3.2f, 0.5f));
            b.Box(S.White, new Vector3(wx, 3.28f, 0), new Vector3(ww, 0.16f, 0.7f));
            for (int f = -1; f <= 1; f += 2)
                b.Face(S.Mauve, new Vector3(wx - ww * 0.35f, 0.7f, f * 0.26f), new Vector3(wx + ww * 0.35f, 0.7f, f * 0.26f),
                    new Vector3(wx + ww * 0.35f, 2.7f, f * 0.26f), new Vector3(wx - ww * 0.35f, 2.7f, f * 0.26f), new Vector3(0, 0, f));
        }

        // Planter with yellow/black kerb and the tree-of-pigeons sculpture in front of the niche (outside face).
        static void CentrePiece(B b)
        {
            float z0 = -D - 0.2f, z1 = -4.2f, x = 3.4f;
            b.Box(S.Kerb, new Vector3(0, 0.17f, z1), new Vector3(2 * x, 0.34f, 0.3f));
            b.Box(S.Kerb, new Vector3(-x, 0.17f, (z0 + z1) * 0.5f), new Vector3(0.3f, 0.34f, z0 - z1));
            b.Box(S.Kerb, new Vector3(x, 0.17f, (z0 + z1) * 0.5f), new Vector3(0.3f, 0.34f, z0 - z1));
            var r = new System.Random(3);
            for (int i = 0; i < 9; i++)
                b.Bush(new Vector3(-x + 0.6f + (float)r.NextDouble() * (2 * x - 1.2f), 0.3f, z1 + 0.4f + (float)r.NextDouble() * (z0 - z1 - 0.8f)), 0.45f + (float)r.NextDouble() * 0.3f, r);
            // sculpture: leaning trunk with branches, white pigeons rising along it
            var trunk = new[] { new Vector3(-0.3f, 0.3f, -1.75f), new Vector3(0.1f, 1.6f, -1.8f), new Vector3(0.5f, 2.7f, -1.8f), new Vector3(1.0f, 3.5f, -1.75f) };
            for (int i = 0; i < trunk.Length - 1; i++) b.Rod(S.Bronze, trunk[i], trunk[i + 1], 0.11f - i * 0.025f);
            b.Rod(S.Bronze, trunk[1], new Vector3(-0.7f, 2.6f, -1.75f), 0.05f);
            b.Rod(S.Bronze, trunk[2], new Vector3(-0.2f, 3.3f, -1.75f), 0.04f);
            for (int i = 0; i < 18; i++)
            {
                float t = i / 17f;
                var p = new Vector3(Mathf.Lerp(-1.1f, 1.2f, t) + Mathf.Sin(i * 2.3f) * 0.45f, Mathf.Lerp(0.9f, 3.9f, t) + Mathf.Cos(i * 1.7f) * 0.2f, -1.7f - (i % 3) * 0.08f);
                b.Box(S.White, p, new Vector3(0.24f, 0.1f, 0.1f), Quaternion.Euler(0, 0, -25f + (i % 5) * 12f));
                b.Box(S.White, p + new Vector3(0.1f, 0.06f, 0), new Vector3(0.08f, 0.08f, 0.08f), Quaternion.identity);
            }
        }

        // White steel grille gates in the middle of each opening: left lane open (one leaf swung in), right lane closed.
        static void Gates(B b)
        {
            float w = (LaneOut - PierOut) * 0.5f;
            Leaf(b, new Vector3(-LaneOut, 0, 0.2f), w, 1, 0);           // left lane, outer leaf closed
            Leaf(b, new Vector3(-PierOut, 0, 0.2f), w, -1, 78f);        // left lane, inner leaf swung open into campus
            Leaf(b, new Vector3(PierOut, 0, 0.2f), w, 1, 0);
            Leaf(b, new Vector3(LaneOut, 0, 0.2f), w, -1, 0);
        }

        static void Leaf(B b, Vector3 hinge, float w, int dir, float swing)
        {
            var q = Quaternion.Euler(0, -dir * swing, 0);
            Vector3 P(float along, float y) => hinge + q * new Vector3(dir * along, y, 0);
            const float H = 2.6f;
            foreach (float y in new[] { 0.14f, 1.05f, H - 0.06f, H - 0.42f })
                b.Box(S.Steel, P(w * 0.5f, y), new Vector3(w, 0.07f, 0.06f), q);
            foreach (float a in new[] { 0.05f, w - 0.05f })
                b.Box(S.Steel, P(a, H * 0.5f), new Vector3(0.08f, H, 0.08f), q);
            for (float a = 0.18f; a < w - 0.1f; a += 0.15f)
                b.Box(S.Steel, P(a, H * 0.5f + 0.05f), new Vector3(0.025f, H - 0.1f, 0.025f), q);
            for (float a = 0.3f; a < w - 0.2f; a += 0.6f) // diamond band at the top
                b.Box(S.Steel, P(a, H - 0.24f), new Vector3(0.24f, 0.24f, 0.03f), q * Quaternion.Euler(0, 0, 45f));
        }

        // Campus boundary wall near the gate: cream with mauve recessed panels between pilasters, white coping.
        static void PanelWall(B b, Vector3 from, Vector3 to)
        {
            var d = to - from; d.y = 0; float len = d.magnitude; var dir = d / len;
            var rot = Quaternion.Euler(0, Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg, 0);
            var n = new Vector3(-dir.z, 0, dir.x);
            const float H = 2.6f, T = 0.4f;
            b.Box(S.Cream, from + d * 0.5f + Vector3.up * H * 0.5f, new Vector3(len, H, T), rot);
            b.Box(S.White, from + d * 0.5f + Vector3.up * (H + 0.08f), new Vector3(len, 0.16f, T + 0.16f), rot);
            int bays = Mathf.Max(1, Mathf.RoundToInt(len / 3f)); float bay = len / bays;
            for (int i = 0; i <= bays; i++)
                b.Box(S.Cream, from + dir * (i * bay) + Vector3.up * (H + 0.2f) * 0.5f, new Vector3(0.45f, H + 0.2f, T + 0.2f), rot);
            for (int i = 0; i < bays; i++)
                for (int f = -1; f <= 1; f += 2)
                {
                    var c = from + dir * ((i + 0.5f) * bay) + n * f * (T * 0.5f + 0.01f);
                    float hw = bay * 0.5f - 0.45f;
                    b.Face(S.Mauve, c - dir * hw + Vector3.up * 0.6f, c + dir * hw + Vector3.up * 0.6f, c + dir * hw + Vector3.up * 2.1f, c - dir * hw + Vector3.up * 2.1f, n * f);
                }
        }

        // Marble monument with the Urdu inscription on black granite feet, on an island with flag-painted walls and kerbs.
        static void Monument(B b, Vector3 at)
        {
            const float L = 7f, W = 3.6f;
            b.Box(S.Kerb, at + new Vector3(0, 0.15f, 0), new Vector3(L + 0.5f, 0.3f, W + 0.5f));
            for (int f = -1; f <= 1; f += 2)
            {
                b.Face(S.Flag, at + new Vector3(-L / 2, 0.3f, f * W / 2), at + new Vector3(L / 2, 0.3f, f * W / 2), at + new Vector3(L / 2, 1.0f, f * W / 2), at + new Vector3(-L / 2, 1.0f, f * W / 2),
                    new Vector3(0, 0, f), new Vector2(f > 0 ? 1 : 0, 0), new Vector2(f > 0 ? 0 : 1, 0), new Vector2(f > 0 ? 0 : 1, 1), new Vector2(f > 0 ? 1 : 0, 1));
                b.Box(S.White, at + new Vector3(f * L / 2, 0.65f, 0), new Vector3(0.12f, 0.7f, W));
            }
            b.Box(S.Granite, at + new Vector3(0, 0.98f, 0), new Vector3(L, 0.06f, W), Quaternion.identity);
            foreach (float x in new[] { -0.5f, 0.5f }) b.Box(S.Granite, at + new Vector3(x, 1.0f + 0.75f, 0), new Vector3(0.62f, 1.5f, 0.75f));
            var slab = at + new Vector3(0, 2.5f + 3.0f, 0);
            b.Box(S.Marble, slab, new Vector3(1.9f, 6.0f, 0.5f));
            b.Face(S.Inscription, slab + new Vector3(-0.95f, -3f, -0.26f), slab + new Vector3(0.95f, -3f, -0.26f), slab + new Vector3(0.95f, 3f, -0.26f), slab + new Vector3(-0.95f, 3f, -0.26f),
                Vector3.back, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        }

        static void NameWall(B b, Transform root, Vector3 at, float yaw)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            b.Box(S.Granite, at + Vector3.up * 1.0f, new Vector3(8.5f, 2.0f, 0.5f), rot);
            b.Box(S.Granite, at + rot * new Vector3(4.6f, 0.9f, 0.4f), new Vector3(0.9f, 1.8f, 1.2f), rot * Quaternion.Euler(0, 25f, 0));
            var t = Text(root, "UNIVERSITY\nOF\nKARACHI", at + Vector3.up * 1.0f + rot * new Vector3(0, 0, -0.27f), Color.white, 0.07f, true);
            t.transform.localRotation = rot;
            t.lineSpacing = 0.9f;
        }

        // Forecourt in front of the gate and University Road along the front of the campus.
        static void Approach(Transform parent, Transform gate, List<Vector2> road, Material[] mats)
        {
            var b = new B();
            Vector3 W(float x, float z) => gate.TransformPoint(new Vector3(x, 0, z));
            // forecourt
            float y = 0.1f;
            b.Face(S.Asphalt, W(-26, -34) + Vector3.up * y, W(26, -34) + Vector3.up * y, W(26, -D) + Vector3.up * y, W(-26, -D) + Vector3.up * y, Vector3.up, scale: 6f);
            // through the gate and a little way in
            b.Face(S.Asphalt, W(-LaneOut, -D) + Vector3.up * y, W(LaneOut, -D) + Vector3.up * y, W(LaneOut, 10) + Vector3.up * y, W(-LaneOut, 10) + Vector3.up * y, Vector3.up, scale: 6f);

            // University Road: beyond the outer end of the campus road, across it.
            var outer = road[0]; var nb = road[1];
            var outward = (outer - nb).normalized; var along = new Vector2(-outward.y, outward.x);
            var c = outer + outward * 14f;
            const float half = 450f, carriage = 10f, median = 1.6f;
            Vector3 P(Vector2 p, float yy) => new Vector3(p.x, yy, p.y);
            for (int s = -1; s <= 1; s += 2)
            {
                var a0 = c + outward * (s * median) - along * half; var a1 = c + outward * (s * (median + carriage)) - along * half;
                var b0 = a0 + along * 2 * half; var b1 = a1 + along * 2 * half;
                b.Face(S.Asphalt, P(a0, 0.09f), P(b0, 0.09f), P(b1, 0.09f), P(a1, 0.09f), Vector3.up, scale: 6f);
                // dashed lane line
                for (float t = 0; t < 2 * half; t += 9f)
                {
                    var m0 = c + outward * (s * (median + carriage * 0.5f)) - along * half + along * t;
                    var m1 = m0 + along * 3f; var o = outward * 0.07f;
                    b.Face(S.Paint, P(m0 - o, 0.1f), P(m1 - o, 0.1f), P(m1 + o, 0.1f), P(m0 + o, 0.1f), Vector3.up);
                }
            }
            // kerbed median
            b.Box(S.Kerb, P(c, 0.2f), new Vector3(2 * half, 0.25f, 2 * median), Quaternion.Euler(0, Mathf.Atan2(-along.y, along.x) * Mathf.Rad2Deg, 0));

            var go = new GameObject("University Road and forecourt");
            go.transform.SetParent(parent, false);
            var mesh = b.m.ToMesh("KU_GateApproach");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
        }

        // ---------------- mesh helper ----------------

        class B
        {
            public KUMeshBuilder m = new KUMeshBuilder((int)S.Count);

            public void Box(S s, Vector3 c, Vector3 size) => m.Box((int)s, c, size, Quaternion.identity);
            public void Box(S s, Vector3 c, Vector3 size, Quaternion q) => m.Box((int)s, c, size, q);

            // Quad facing `want`; UVs planar in metres / scale unless given.
            public void Face(S s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 want, Vector2? ua = null, Vector2? ub = null, Vector2? uc = null, Vector2? ud = null, float scale = 1f)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, d - a), want) < 0) { var t = b; b = d; d = t; if (ub.HasValue) { var tu = ub; ub = ud; ud = tu; } }
                var n = Vector3.Cross(b - a, d - a).normalized;
                Vector2 Pl(Vector3 p)
                {
                    if (Mathf.Abs(n.y) > 0.7f) return new Vector2(p.x, p.z) / scale;
                    var side = Vector3.Cross(Vector3.up, n).normalized;
                    return new Vector2(Vector3.Dot(p, side), p.y) / scale;
                }
                m.Quad((int)s, a, b, c, d, ua ?? Pl(a), ub ?? Pl(b), uc ?? Pl(c), ud ?? Pl(d));
            }

            public void Decal(Vector3 c, float w, float h, int facing, Rect uv)
            {
                var side = new Vector3(facing < 0 ? 1 : -1, 0, 0) * (w * 0.5f); var up = Vector3.up * (h * 0.5f);
                Face(S.Decal, c - side - up, c + side - up, c + side + up, c - side + up, new Vector3(0, 0, facing),
                    new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax));
            }

            public void Rod(S s, Vector3 a, Vector3 b, float r)
            {
                var d = b - a;
                m.Box((int)s, (a + b) * 0.5f, new Vector3(r * 2, d.magnitude, r * 2), Quaternion.FromToRotation(Vector3.up, d.normalized));
            }

            public void Bush(Vector3 c, float r, System.Random rng)
            {
                for (int i = 0; i < 3; i++)
                {
                    var q = Quaternion.Euler(0, i * 60f + (float)rng.NextDouble() * 20f, 0);
                    var sd = q * Vector3.right * r; var up = Vector3.up * r;
                    Face(S.Leaves, c - sd - up * 0.6f, c + sd - up * 0.6f, c + sd + up, c - sd + up, q * Vector3.forward,
                        new Vector2(0.15f, 0.15f), new Vector2(0.85f, 0.15f), new Vector2(0.85f, 0.85f), new Vector2(0.15f, 0.85f));
                }
            }
        }

        static MeshRenderer Attach(Transform parent, string name, Mesh mesh, Material[] mats, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return r;
        }

        static TextMesh Text(Transform parent, string text, Vector3 localPos, Color color, float charSize, bool bold)
        {
            var go = new GameObject("Text " + text.Replace("\n", " "));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.fontSize = 64; tm.characterSize = charSize; tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center; tm.color = color; tm.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) { tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
            return tm;
        }

        // ---------------- materials and textures ----------------

        static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        static Material[] Materials(Material asphalt, Material leaves)
        {
            var k = new Material[(int)S.Count];
            k[(int)S.Cream] = Mat("Gate_Cream", C(226, 196, 150), 0.1f);
            k[(int)S.White] = Mat("Gate_White", C(236, 233, 224), 0.15f);
            k[(int)S.Lattice] = Mat("Gate_Lattice", Color.white, 0.08f, Tex("Gate_Lattice", LatticeTex()));
            k[(int)S.Fascia] = Mat("Gate_Fascia", C(240, 228, 200), 0.12f);
            k[(int)S.Steel] = Mat("Gate_Steel", C(232, 232, 228), 0.45f, null, false, 0.3f);
            k[(int)S.Decal] = Mat("Gate_Decal", C(70, 62, 50), 0.3f, Tex("Gate_Decal", DecalTex()), true);
            k[(int)S.Kerb] = Mat("Gate_Kerb", Color.white, 0.2f, Tex("Gate_Kerb", KerbTex()));
            k[(int)S.Marble] = Mat("Gate_Marble", C(232, 230, 224), 0.55f);
            k[(int)S.Granite] = Mat("Gate_Granite", Color.white, 0.7f, Tex("Gate_Granite", GraniteTex()));
            k[(int)S.Flag] = Mat("Gate_Flag", Color.white, 0.2f, Tex("Gate_Flag", FlagTex()));
            k[(int)S.Mauve] = Mat("Gate_Mauve", C(172, 128, 150), 0.1f);
            k[(int)S.Bronze] = Mat("Gate_Bronze", C(96, 84, 72), 0.3f);
            k[(int)S.Inscription] = Mat("Gate_Inscription", Color.white, 0.5f, Tex("Gate_Inscription", InscriptionTex()));
            k[(int)S.Leaves] = leaves;
            k[(int)S.Asphalt] = asphalt;
            k[(int)S.Paint] = Mat("Gate_RoadPaint", C(235, 235, 230), 0.3f);
            AssetDatabase.SaveAssets();
            return k;
        }

        static Material Mat(string name, Color c, float smooth, Texture2D tex = null, bool cutout = false, float metal = 0f)
        {
            var path = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(GraphicsSettings.currentRenderPipeline.defaultShader); AssetDatabase.CreateAsset(m, path); }
            m.enableInstancing = true;
            m.SetColor("_BaseColor", c); m.color = c;
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest; m.SetOverrideTag("RenderType", "TransparentCutout");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Tex(string name, Texture2D t)
        {
            var path = $"{Gen}/{name}_tex.asset";
            AssetDatabase.DeleteAsset(path);
            t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4;
            AssetDatabase.CreateAsset(t, path);
            return t;
        }

        static float H(int x, int y, int s) { unchecked { int h = x * 374761393 + y * 668265263 + s * 1013904223; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

        // Brick jaali: staggered rows of bricks with dark open joints (1 m per tile).
        static Texture2D LatticeTex()
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true); var px = new Color[N * N];
            const int rowH = 16, brickW = 40, gap = 10, joint = 4;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int row = y / rowH, yy = y % rowH;
                    int off = (row % 2) * ((brickW + gap) / 2);
                    int xx = (x + off) % (brickW + gap), brick = (x + off) / (brickW + gap);
                    bool hole = xx >= brickW || yy >= rowH - joint;
                    var c = hole ? C(30, 22, 19) : C(116, 70, 56) * (0.85f + H(brick, row, 3) * 0.22f);
                    c.a = 1; px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        // Left half: KU emblem (crescent around an open book with a star). Right: two calligraphy medallions.
        static Texture2D DecalTex()
        {
            const int W = 512, Hh = 256; var t = new Texture2D(W, Hh, TextureFormat.RGBA32, true); var px = new Color[W * Hh];
            void Set(int x, int y) { if (x >= 0 && y >= 0 && x < W && y < Hh) px[y * W + x] = new Color(1, 1, 1, 1); }
            for (int y = 0; y < Hh; y++)
                for (int x = 0; x < 256; x++)
                {
                    float dx = x - 128, dy = y - 128;
                    bool crescent = dx * dx + dy * dy < 108 * 108 && (dx - 22) * (dx - 22) + (dy - 16) * (dy - 16) > 92 * 92;
                    bool ring = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 120) < 3;
                    // open book: two slanted pages meeting at the spine
                    float bx = x - 128, by = y - 108;
                    bool book = by > -26 && by < 26 - Mathf.Abs(bx) * 0.25f + 8 && Mathf.Abs(bx) < 52 && !(Mathf.Abs(bx) < 3 && by > -20);
                    bool pageLine = book && (Mathf.Abs(by - 6 + Mathf.Abs(bx) * 0.2f) < 1.5f || Mathf.Abs(by - 16 + Mathf.Abs(bx) * 0.2f) < 1.5f);
                    float sx = x - 150, sy = y - 178; float ang = Mathf.Atan2(sy, sx), rad = Mathf.Sqrt(sx * sx + sy * sy);
                    bool star = rad < 16 * (0.55f + 0.45f * Mathf.Abs(Mathf.Cos(ang * 2.5f)));
                    bool banner = y > 18 && y < 42 && Mathf.Abs(x - 128) < 70 + (y - 18) * 0.3f && Mathf.Abs(x - 128) > 4;
                    if ((crescent || ring || (book && !pageLine) || star || banner)) px[y * W + x] = new Color(1, 1, 1, 1);
                }
            // calligraphy: flowing strokes with dots, two medallions stacked in the right half
            var r = new System.Random(11);
            for (int m = 0; m < 2; m++)
            {
                int oy = m * 128;
                for (int s = 0; s < 5; s++)
                {
                    float x0 = 280 + (float)r.NextDouble() * 180, y0 = oy + 40 + (float)r.NextDouble() * 50, amp = 8 + (float)r.NextDouble() * 20, len = 40 + (float)r.NextDouble() * 90;
                    for (float u = 0; u < len; u += 0.5f)
                    {
                        float xx = x0 - u, yy = y0 + Mathf.Sin(u * 0.09f + s) * amp * (1 - u / len);
                        int th = 3 + (int)(2 * Mathf.Abs(Mathf.Cos(u * 0.05f)));
                        for (int a = -th; a <= th; a++) for (int c2 = -1; c2 <= 1; c2++) Set((int)xx + c2, (int)yy + a);
                    }
                    for (int d = 0; d < 3; d++) { int cx = 290 + r.Next(190), cy = oy + 20 + r.Next(90); for (int a = -4; a <= 4; a++) for (int c2 = -4; c2 <= 4; c2++) if (a * a + c2 * c2 < 16) Set(cx + c2, cy + a); }
                }
            }
            t.SetPixels(px); t.Apply(true); t.wrapMode = TextureWrapMode.Clamp; return t;
        }

        static Texture2D KerbTex()
        {
            const int N = 64; var t = new Texture2D(N, 4, TextureFormat.RGBA32, true); var px = new Color[N * 4];
            for (int y = 0; y < 4; y++) for (int x = 0; x < N; x++) px[y * N + x] = x < N / 2 ? C(236, 190, 30) : C(22, 22, 22);
            t.SetPixels(px); t.Apply(true); return t;
        }

        static Texture2D GraniteTex()
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool grout = x % 128 < 3 || y % 128 < 3;
                    float n = H(x, y, 5) * 0.06f + H(x / 6, y / 6, 6) * 0.05f;
                    var c = grout ? C(70, 70, 72) : new Color(0.06f + n, 0.06f + n, 0.065f + n);
                    c.a = 1; px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        // Pakistan flag painted along the island wall: white band at the hoist, green field with crescent and star.
        static Texture2D FlagTex()
        {
            const int W = 512, Hh = 128; var t = new Texture2D(W, Hh, TextureFormat.RGBA32, true); var px = new Color[W * Hh];
            var green = C(1, 102, 51); var white = C(240, 240, 236);
            for (int y = 0; y < Hh; y++)
                for (int x = 0; x < W; x++)
                {
                    Color c = x < 110 ? white : green;
                    float dx = x - 330, dy = y - 64;
                    if (dx * dx + dy * dy < 46 * 46 && (dx - 14) * (dx - 14) + (dy - 10) * (dy - 10) > 40 * 40) c = white;
                    float sx = x - 352, sy = y - 82, ang = Mathf.Atan2(sy, sx), rad = Mathf.Sqrt(sx * sx + sy * sy);
                    if (rad < 12 * (0.55f + 0.45f * Mathf.Abs(Mathf.Cos(ang * 2.5f)))) c = white;
                    c *= 0.9f + H(x / 4, y / 4, 9) * 0.1f; c.a = 1; px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply(true); t.wrapMode = TextureWrapMode.Clamp; return t;
        }

        // Marble face with the emblem at the top and right-aligned lines of Urdu-like engraving.
        static Texture2D InscriptionTex()
        {
            const int W = 256, Hh = 768; var t = new Texture2D(W, Hh, TextureFormat.RGBA32, true); var px = new Color[W * Hh];
            for (int y = 0; y < Hh; y++)
                for (int x = 0; x < W; x++)
                {
                    float vein = Mathf.Abs(Mathf.Sin((x * 0.03f + y * 0.012f) + Mathf.Sin(y * 0.02f) * 2f));
                    float n = 0.9f + H(x / 3, y / 3, 2) * 0.05f + (vein < 0.04f ? -0.06f : 0);
                    px[y * W + x] = new Color(n, n * 0.995f, n * 0.98f, 1);
                }
            var ink = C(45, 45, 48);
            void Dot(int x, int y, int r) { for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) if (a * a + b * b <= r * r && x + b >= 0 && x + b < W && y + a >= 0 && y + a < Hh) px[(y + a) * W + x + b] = ink; }
            // emblem
            for (int a = 0; a < 360; a += 2) { float rr = a * Mathf.Deg2Rad; if (Mathf.Cos(rr) < 0.6f) Dot(128 + (int)(Mathf.Cos(rr) * 30), 690 + (int)(Mathf.Sin(rr) * 30), 3); }
            for (int x = 108; x < 148; x++) { Dot(x, 680 + Mathf.Abs(x - 128) / 4, 1); Dot(x, 672 + Mathf.Abs(x - 128) / 4, 1); }
            var r = new System.Random(4);
            for (int line = 0; line < 16; line++)
            {
                int y = 620 - line * 34; int right = 226, left = 30 + r.Next(line == 15 ? 120 : 60);
                if (line == 1) left = 90;
                float x = right;
                while (x > left)
                {
                    int word = 10 + r.Next(26);
                    for (int u = 0; u < word && x > left; u++, x -= 1f)
                        Dot((int)x, y + (int)(Mathf.Sin(u * 0.45f + line) * 3), 1);
                    if (r.NextDouble() < 0.6) Dot((int)x + 4, y + 8 + r.Next(4), 2);
                    if (r.NextDouble() < 0.4) Dot((int)x + 9, y - 7, 1);
                    x -= 7;
                }
            }
            t.SetPixels(px); t.Apply(true); t.wrapMode = TextureWrapMode.Clamp; return t;
        }
    }
}
