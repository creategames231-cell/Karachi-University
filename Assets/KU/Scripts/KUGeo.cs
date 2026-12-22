// Small 2D polygon helpers shared by the editor scene builder and the runtime interior builder.
// Coordinates are metres on the ground plane (x = east, y = north).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KU
{
    public static class KUGeo
    {
        public static float SignedArea(IList<Vector2> p)
        {
            float a = 0;
            for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.x * v.y - v.x * u.y; }
            return a * 0.5f;
        }

        public static bool Inside(Vector2 pt, IList<Vector2> poly)
        {
            bool c = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if (((a.y > pt.y) != (b.y > pt.y)) && (pt.x < (b.x - a.x) * (pt.y - a.y) / (b.y - a.y) + a.x)) c = !c;
            }
            return c;
        }

        public static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float l2 = ab.sqrMagnitude;
            float t = l2 < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return (p - (a + ab * t)).magnitude;
        }

        public static float DistToEdges(Vector2 p, IList<Vector2> poly)
        {
            float d = float.MaxValue;
            for (int i = 0; i < poly.Count; i++) d = Mathf.Min(d, DistSeg(p, poly[i], poly[(i + 1) % poly.Count]));
            return d;
        }

        /// <summary>Inside the polygon and at least `margin` metres from its walls.</summary>
        public static bool InsideBy(Vector2 p, IList<Vector2> poly, float margin) => Inside(p, poly) && DistToEdges(p, poly) >= margin;

        public static bool RectInside(Vector2 mn, Vector2 mx, IList<Vector2> poly, float margin)
        {
            for (int i = 0; i <= 2; i++)
                for (int j = 0; j <= 2; j++)
                {
                    var p = new Vector2(Mathf.Lerp(mn.x, mx.x, i * 0.5f), Mathf.Lerp(mn.y, mx.y, j * 0.5f));
                    if (!InsideBy(p, poly, margin)) return false;
                }
            return true;
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        public static List<Vector2> ConvexHull(IList<Vector2> pts)
        {
            var p = new List<Vector2>(pts);
            p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                for (int k = 0; k < p.Count; k++)
                {
                    var q = pass == 0 ? p[k] : p[p.Count - 1 - k];
                    while (h.Count >= start + 2 && Cross(h[h.Count - 2], h[h.Count - 1], q) <= 0) h.RemoveAt(h.Count - 1);
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
            }
            return h;
        }

        /// <summary>Minimum-area oriented box. axisU is the long side.</summary>
        public static void MinAreaBox(IList<Vector2> pts, out Vector2 center, out Vector2 axisU, out float halfL, out float halfW)
        {
            var hull = ConvexHull(pts);
            float best = float.MaxValue; center = Vector2.zero; axisU = Vector2.right; halfL = halfW = 1;
            for (int i = 0; i < hull.Count; i++)
            {
                var e = hull[(i + 1) % hull.Count] - hull[i];
                if (e.sqrMagnitude < 1e-6f) continue;
                var u = e.normalized; var v = new Vector2(-u.y, u.x);
                float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
                foreach (var q in hull)
                {
                    float a = Vector2.Dot(q, u), b = Vector2.Dot(q, v);
                    u0 = Mathf.Min(u0, a); u1 = Mathf.Max(u1, a); v0 = Mathf.Min(v0, b); v1 = Mathf.Max(v1, b);
                }
                float area = (u1 - u0) * (v1 - v0);
                if (area < best)
                {
                    best = area;
                    center = u * ((u0 + u1) * 0.5f) + v * ((v0 + v1) * 0.5f);
                    if (u1 - u0 >= v1 - v0) { axisU = u; halfL = (u1 - u0) * 0.5f; halfW = (v1 - v0) * 0.5f; }
                    else { axisU = v; halfL = (v1 - v0) * 0.5f; halfW = (u1 - u0) * 0.5f; }
                }
            }
            // Keep a stable orientation: axisU points east-ish.
            if (axisU.x < -1e-4f || (Mathf.Abs(axisU.x) <= 1e-4f && axisU.y < 0)) axisU = -axisU;
        }

        /// <summary>Pieces of the segment a-b that stay inside the polygon (with a small wall margin), sampled every `step`.</summary>
        public static List<Vector2> ClipInside(Vector2 a, Vector2 b, IList<Vector2> poly, float margin, float step = 0.25f)
        {
            var res = new List<Vector2>(); // pairs (t0, t1) in metres along the segment
            float len = (b - a).magnitude; if (len < 0.01f) return res;
            var d = (b - a) / len;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
            float runStart = -1;
            for (int i = 0; i <= n; i++)
            {
                float t = Mathf.Min(len, i * step);
                bool ok = InsideBy(a + d * t, poly, margin);
                if (ok && runStart < 0) runStart = t;
                if ((!ok || i == n) && runStart >= 0)
                {
                    float end = ok ? t : Mathf.Max(runStart, t - step);
                    if (end - runStart > 0.3f) res.Add(new Vector2(runStart, end));
                    runStart = -1;
                }
            }
            return res;
        }

        /// <summary>Rotation about Y that turns local +X into the ground direction `dir` (and local +Z into its left side).</summary>
        public static Quaternion Yaw(Vector2 dir) => Quaternion.Euler(0f, Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg, 0f);

        /// <summary>Counter-clockwise copy of a footprint.</summary>
        public static List<Vector2> CCW(IList<Vector2> fp)
        {
            var p = new List<Vector2>(fp);
            if (SignedArea(p) < 0) p.Reverse();
            return p;
        }

        /// <summary>Polygon moved inward by d (mitred corners, capped so sharp corners don't spike). Input must be CCW.</summary>
        public static List<Vector2> Inset(IList<Vector2> p, float d)
        {
            int n = p.Count; var res = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[(i + n - 1) % n], b = p[i], c = p[(i + 1) % n];
                var d0 = (b - a).normalized; var d1 = (c - b).normalized;
                var n0 = new Vector2(-d0.y, d0.x); var n1 = new Vector2(-d1.y, d1.x); // left = inward for CCW
                var bis = n0 + n1;
                if (bis.sqrMagnitude < 1e-6f) { res.Add(b + n0 * d); continue; }
                bis.Normalize();
                float cos = Vector2.Dot(bis, n0);
                float len = cos > 0.2f ? d / cos : d * 3f;
                res.Add(b + bis * Mathf.Min(len, d * 3f));
            }
            return res;
        }

        /// <summary>Ear clipping. Returns triangles (CCW seen from above) as indices into p.</summary>
        public static List<int> Triangulate(IList<Vector2> p)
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
                    if (Cross(a, b, c) <= 1e-6f) continue;
                    bool inside = false;
                    foreach (var j in idx)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        if (Cross(a, b, p[j]) >= 0 && Cross(b, c, p[j]) >= 0 && Cross(c, a, p[j]) >= 0) { inside = true; break; }
                    }
                    if (inside) continue;
                    tris.Add(ia); tris.Add(ib); tris.Add(ic); idx.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            else for (int i = 1; i + 1 < idx.Count; i++) { tris.Add(idx[0]); tris.Add(idx[i]); tris.Add(idx[i + 1]); }
            return tris;
        }

        /// <summary>Where segment p0-p1 crosses segment q0-q1: t along p (0..1) and u along q (0..1).</summary>
        public static bool SegHit(Vector2 p0, Vector2 p1, Vector2 q0, Vector2 q1, out float t, out float u)
        {
            var r = p1 - p0; var s = q1 - q0; float den = r.x * s.y - r.y * s.x;
            t = u = 0;
            if (Mathf.Abs(den) < 1e-6f) return false;
            var w = q0 - p0;
            t = (w.x * s.y - w.y * s.x) / den; u = (w.x * r.y - w.y * r.x) / den;
            return t >= 0 && t <= 1 && u >= 0 && u <= 1;
        }

        public static Vector2 Rot(Vector2 p, Vector2 axisU) => new Vector2(p.x * axisU.x - p.y * axisU.y, p.x * axisU.y + p.y * axisU.x);
        public static Vector2 ToLocal(Vector2 world, Vector2 center, Vector2 axisU)
        {
            var d = world - center; var v = new Vector2(-axisU.y, axisU.x);
            return new Vector2(Vector2.Dot(d, axisU), Vector2.Dot(d, v));
        }
        public static Vector2 ToWorld(Vector2 local, Vector2 center, Vector2 axisU) => center + Rot(local, axisU);
    }

    /// <summary>Collects geometry with one submesh per material slot; boxes may be rotated.</summary>
    public class KUMeshBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] tris;

        public KUMeshBuilder(int slots) { tris = new List<int>[slots]; for (int i = 0; i < slots; i++) tris[i] = new List<int>(); }
        public int VertexCount => v.Count;

        public void Quad(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            var nn = Vector3.Cross(b - a, d - a).normalized;
            int s = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn);
            uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            var t = tris[slot];
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }

        /// <summary>Axis-aligned or rotated box. UVs are in metres on each face. topSlot/bottomSlot let floors use another material on top.</summary>
        public void Box(int slot, Vector3 center, Vector3 size, Quaternion rot, int topSlot = -1, int bottomSlot = -1)
        {
            var h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            Vector3 p000 = P(-1, -1, -1), p100 = P(1, -1, -1), p010 = P(-1, 1, -1), p110 = P(1, 1, -1);
            Vector3 p001 = P(-1, -1, 1), p101 = P(1, -1, 1), p011 = P(-1, 1, 1), p111 = P(1, 1, 1);
            float sx = size.x, sy = size.y, sz = size.z;
            Vector2 U(float a, float b) => new Vector2(a, b);
            // +Y top
            Quad(topSlot >= 0 ? topSlot : slot, p010, p011, p111, p110, U(0, 0), U(0, sz), U(sx, sz), U(sx, 0));
            // -Y bottom
            Quad(bottomSlot >= 0 ? bottomSlot : slot, p000, p100, p101, p001, U(0, 0), U(sx, 0), U(sx, sz), U(0, sz));
            // -Z
            Quad(slot, p000, p010, p110, p100, U(0, 0), U(0, sy), U(sx, sy), U(sx, 0));
            // +Z
            Quad(slot, p101, p111, p011, p001, U(0, 0), U(0, sy), U(sx, sy), U(sx, 0));
            // -X
            Quad(slot, p001, p011, p010, p000, U(0, 0), U(0, sy), U(sz, sy), U(sz, 0));
            // +X
            Quad(slot, p100, p110, p111, p101, U(0, 0), U(0, sy), U(sz, sy), U(sz, 0));
        }

        public void Box(int slot, Vector3 center, Vector3 size) => Box(slot, center, size, Quaternion.identity);

        /// <summary>Box given by min/max corners (axis aligned).</summary>
        public void BoxMinMax(int slot, Vector3 mn, Vector3 mx, int topSlot = -1, int bottomSlot = -1)
            => Box(slot, (mn + mx) * 0.5f, mx - mn, Quaternion.identity, topSlot, bottomSlot);

        /// <summary>Vertical wall quad from ground point a to b, y0..y1, turned to face `facing`. uv(s, y) maps metres to UVs.</summary>
        public void Wall(int slot, Vector2 a, Vector2 b, float y0, float y1, Vector2 facing, System.Func<Vector2, float, Vector2> uvOf)
        {
            var e = b - a; var left = new Vector2(-e.y, e.x);
            if (Vector2.Dot(left, facing) < 0) { var t = a; a = b; b = t; }
            Quad(slot, new Vector3(a.x, y0, a.y), new Vector3(b.x, y0, b.y), new Vector3(b.x, y1, b.y), new Vector3(a.x, y1, a.y),
                uvOf(a, y0), uvOf(b, y0), uvOf(b, y1), uvOf(a, y1));
        }

        /// <summary>Flat polygon at height y, facing up or down; UVs are metres / uvScale.</summary>
        public void Flat(int slot, IList<Vector2> poly, float y, bool up, float uvScale)
        {
            var tri = KUGeo.Triangulate(poly);
            int s = v.Count;
            foreach (var p in poly) { v.Add(new Vector3(p.x, y, p.y)); n.Add(up ? Vector3.up : Vector3.down); uv.Add(p / uvScale); }
            var t = tris[slot];
            for (int i = 0; i + 2 < tri.Count; i += 3)
            {
                // Triangulate gives CCW from above; Unity front faces are clockwise as seen by the viewer.
                if (up) { t.Add(s + tri[i]); t.Add(s + tri[i + 2]); t.Add(s + tri[i + 1]); }
                else { t.Add(s + tri[i]); t.Add(s + tri[i + 1]); t.Add(s + tri[i + 2]); }
            }
        }

        public bool Empty => v.Count == 0;

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.subMeshCount = tris.Length;
            for (int i = 0; i < tris.Length; i++) m.SetTriangles(tris[i], i, false);
            m.RecalculateBounds();
            return m;
        }
    }
}
