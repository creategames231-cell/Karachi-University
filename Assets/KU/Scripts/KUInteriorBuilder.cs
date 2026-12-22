// Builds the walk-in version of a KU building: a hollow shell with real door openings, a ground floor
// with corridor, classrooms, offices, labs or library stacks, ceiling fans and tube lights.
// Everything is generated from the OpenStreetMap footprint, so every department is laid out to its real shape.
using System.Collections.Generic;
using UnityEngine;

namespace KU
{
    public enum Slot { Plaster, Floor, Ceiling, Wood, Metal, Whiteboard, Plastic, Books, Screen, Glass, Light, Cork, LabTop, DarkWood, Facade, Roof, Fabric, Green, Dado, Count }

    public enum RoomKind { Classroom, Office, Lab, Computer, Staff, Stacks, Reading, Canteen, Auditorium }

    // Scanned real-world furniture placed as prefabs (pivot on the floor, facing +X).
    public enum Prop { SchoolChair, SchoolDesk, OfficeDesk, Monobloc, SteelShelf, Count }

    public struct KUDoor { public int edge; public float s; public Vector2 pos; public Vector2 outward; public Vector2 along; }

    public static class KUInteriorBuilder
    {
        const float T = 0.3f;          // outer wall thickness
        public const float DoorW = 2.2f, DoorH = 2.8f;
        const float CorrHalf = 1.4f;   // corridor half width
        const float PartT = 0.15f;     // partition thickness
        const float RoomLen = 8f;
        const float RoomDoorW = 1.1f, RoomDoorH = 2.3f;
        const float DadoH = 1.25f;    // oil-painted lower band of the walls

        // Set by the streamer when the scanned furniture prefabs are available; otherwise everything is built from boxes.
        public static bool RealProps;

        // ---------------- planning (shared with the editor, which puts canopies and name boards at the doors) ----------------

        public static void Frame(IList<Vector2> poly, out Vector2 c, out Vector2 U, out Vector2 V, out float hl, out float hw)
        {
            KUGeo.MinAreaBox(poly, out c, out U, out hl, out hw);
            V = new Vector2(-U.y, U.x);
        }

        public static bool Wide(float hw) => hw * 2f >= 11f;

        public static List<KUDoor> PlanDoors(IList<Vector2> footprint)
        {
            var p = KUGeo.CCW(footprint);
            Frame(p, out var c, out var U, out var V, out var hl, out var hw);
            var doors = new List<KUDoor>();
            var axis = Wide(hw) ? U : V; float reach = (Wide(hw) ? hl : hw) + 6f;
            Vector2 a = c - axis * reach, b = c + axis * reach;
            float tMin = 2, tMax = -1; int eMin = -1, eMax = -1; float sMin = 0, sMax = 0;
            for (int i = 0; i < p.Count; i++)
            {
                var q0 = p[i]; var q1 = p[(i + 1) % p.Count];
                if (!KUGeo.SegHit(a, b, q0, q1, out var t, out var u)) continue;
                float s = u * (q1 - q0).magnitude;
                if (t < tMin) { tMin = t; eMin = i; sMin = s; }
                if (t > tMax) { tMax = t; eMax = i; sMax = s; }
            }
            TryDoor(p, eMin, sMin, doors);
            if (eMax != eMin || Mathf.Abs(sMax - sMin) > DoorW * 2f) TryDoor(p, eMax, sMax, doors);
            if (doors.Count == 0)
            {
                int best = 0; float bl = 0;
                for (int i = 0; i < p.Count; i++) { float l = (p[(i + 1) % p.Count] - p[i]).magnitude; if (l > bl) { bl = l; best = i; } }
                TryDoor(p, best, bl * 0.5f, doors);
            }
            return doors;
        }

        static void TryDoor(List<Vector2> p, int e, float s, List<KUDoor> doors)
        {
            if (e < 0) return;
            var a = p[e]; var b = p[(e + 1) % p.Count]; float len = (b - a).magnitude;
            float m = DoorW * 0.5f + 0.4f;
            if (len < m * 2f) return;
            s = Mathf.Clamp(s, m, len - m);
            var d = (b - a) / len;
            doors.Add(new KUDoor { edge = e, s = s, pos = a + d * s, along = d, outward = new Vector2(d.y, -d.x) });
        }

        // ---------------- build ----------------

        public class Result { public Mesh solid, decor; public List<(Vector3 pos, float range)> lights = new List<(Vector3, float)>(); public List<(Vector3 pos, Quaternion rot, string text)> plates = new List<(Vector3, Quaternion, string)>(); public List<(Prop kind, Vector3 pos, Quaternion rot)> props = new List<(Prop, Vector3, Quaternion)>(); }

        public static Result Build(KUBuilding b)
        {
            var p = KUGeo.CCW(b.footprint);
            var doors = PlanDoors(p);
            float h = b.height;
            float ceil = Mathf.Min(KUBuilding.Storey, h - 0.05f);
            var solid = new KUMeshBuilder((int)Slot.Count);
            var decor = new KUMeshBuilder((int)Slot.Count);
            var res = new Result();
            var inner = KUGeo.Inset(p, T);

            Shell(solid, decor, p, inner, h, ceil, doors);
            solid.Flat((int)Slot.Floor, inner, 0.02f, true, 1.2f);
            solid.Flat((int)Slot.Ceiling, inner, ceil, false, 3f);
            solid.Flat((int)Slot.Roof, p, h + 0.05f, true, 6f);

            var ctx = new Ctx { solid = solid, decor = decor, poly = inner, ceil = ceil, res = res, rng = new System.Random(Mathf.RoundToInt(b.Centroid.x * 31 + b.Centroid.y * 17)) };
            Frame(p, out ctx.c, out ctx.U, out ctx.V, out ctx.hl, out ctx.hw);
            ctx.q = KUGeo.Yaw(ctx.U);
            foreach (var d in doors) ctx.keep.Add(new Rect2(ctx.L(d.pos - d.outward * 0.3f), 2.6f));

            float area = Mathf.Abs(KUGeo.SignedArea(p));
            if (b.theme == KURoomTheme.Library || b.theme == KURoomTheme.Hall || area < 90f) OpenHall(ctx, b);
            else if (Wide(ctx.hw)) Corridor(ctx, b.theme);
            else Enfilade(ctx, b.theme);

            res.solid = solid.ToMesh(b.name + "_Solid");
            res.decor = decor.ToMesh(b.name + "_Decor");
            return res;
        }

        // ---------------- shell ----------------

        static void Shell(KUMeshBuilder solid, KUMeshBuilder decor, List<Vector2> p, List<Vector2> inner, float h, float ceil, List<KUDoor> doors)
        {
            int n = p.Count;
            float vScale = 1f / (KUBuilding.Storey * KUBuilding.StoreysPerTile);
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % n]; float len = (b - a).magnitude; if (len < 0.05f) continue;
                var d = (b - a) / len; var o = new Vector2(d.y, -d.x); var inw = -o;
                float bays = Mathf.Max(1f, Mathf.Round(len / KUBuilding.Bay));
                float uPerM = bays / len / KUBuilding.BaysPerTile;
                System.Func<Vector2, float, Vector2> facadeUV = (q, y) => new Vector2(Vector2.Dot(q - a, d) * uPerM, y * vScale);
                System.Func<Vector2, float, Vector2> plainUV = (q, y) => new Vector2(Vector2.Dot(q - a, d) / 3f, y / 3f);

                var gaps = new List<Vector2>();
                foreach (var dr in doors) if (dr.edge == i) gaps.Add(new Vector2(dr.s - DoorW * 0.5f, dr.s + DoorW * 0.5f));
                var solidRuns = Subtract(new Vector2(0, len), gaps);

                // outside face
                foreach (var r in solidRuns) solid.Wall((int)Slot.Facade, a + d * r.x, a + d * r.y, 0, h, o, facadeUV);
                foreach (var g in gaps) solid.Wall((int)Slot.Facade, a + d * g.x, a + d * g.y, DoorH, h, o, facadeUV);
                solid.Wall((int)Slot.Roof, a, b, h, h + 0.9f, o, (q, y) => new Vector2(Vector2.Dot(q - a, d) / 4f, (y - h) / 4f));

                // inside face, between the mitred corners
                float s0 = Vector2.Dot(inner[i] - a, d), s1 = Vector2.Dot(inner[(i + 1) % n] - a, d);
                if (s1 - s0 < 0.1f) continue;
                Vector2 P(float s) => a + d * s + inw * T;
                foreach (var r in Subtract(new Vector2(s0, s1), gaps))
                {
                    solid.Wall((int)Slot.Dado, P(r.x), P(r.y), 0, DadoH, inw, plainUV);
                    solid.Wall((int)Slot.Plaster, P(r.x), P(r.y), DadoH, ceil, inw, plainUV);
                }
                foreach (var g in gaps)
                {
                    float g0 = Mathf.Max(g.x, s0), g1 = Mathf.Min(g.y, s1);
                    if (g1 > g0) solid.Wall((int)Slot.Plaster, P(g0), P(g1), DoorH, ceil, inw, plainUV);
                    // reveals and frame
                    var q = KUGeo.Yaw(d);
                    foreach (var gs in new[] { g.x + 0.06f, g.y - 0.06f })
                    {
                        var m = a + d * gs + inw * (T * 0.5f);
                        solid.Box((int)Slot.DarkWood, new Vector3(m.x, DoorH * 0.5f, m.y), new Vector3(0.12f, DoorH, T + 0.06f), q);
                    }
                    var top = a + d * (g.x + g.y) * 0.5f + inw * (T * 0.5f);
                    solid.Box((int)Slot.DarkWood, new Vector3(top.x, DoorH + 0.06f, top.y), new Vector3(g.y - g.x, 0.12f, T + 0.06f), q);
                }
                // inside windows: daylight panes where the facade has windows
                for (int k = 0; k < bays; k++)
                {
                    float sc = (k + 0.5f) * len / bays, hwid = 0.2f * len / bays;
                    if (sc - hwid < s0 + 0.2f || sc + hwid > s1 - 0.2f) continue;
                    bool hit = false; foreach (var g in gaps) if (sc + hwid > g.x - 0.3f && sc - hwid < g.y + 0.3f) hit = true;
                    if (hit) continue;
                    decor.Wall((int)Slot.Glass, P(sc - hwid) + inw * 0.012f, P(sc + hwid) + inw * 0.012f, 1.15f, 2.66f, inw, (q, y) => new Vector2(Vector2.Dot(q - a, d), y));
                    var sill = P(sc) + inw * 0.08f;
                    decor.Box((int)Slot.Plaster, new Vector3(sill.x, 1.12f, sill.y), new Vector3(hwid * 2f + 0.1f, 0.06f, 0.16f), KUGeo.Yaw(d));
                    var bar = P(sc) + inw * 0.03f;
                    decor.Box((int)Slot.Metal, new Vector3(bar.x, 1.9f, bar.y), new Vector3(0.03f, 1.5f, 0.03f), KUGeo.Yaw(d)); // window grille
                }
            }
        }

        static List<Vector2> Subtract(Vector2 run, List<Vector2> gaps)
        {
            var res = new List<Vector2> { run };
            foreach (var g in gaps)
            {
                var next = new List<Vector2>();
                foreach (var r in res)
                {
                    if (g.y <= r.x || g.x >= r.y) { next.Add(r); continue; }
                    if (g.x > r.x + 0.02f) next.Add(new Vector2(r.x, g.x));
                    if (g.y < r.y - 0.02f) next.Add(new Vector2(g.y, r.y));
                }
                res = next;
            }
            return res;
        }

        // ---------------- layout ----------------

        struct Rect2
        {
            public Vector2 mn, mx;
            public Rect2(Vector2 center, float size) { mn = center - Vector2.one * size * 0.5f; mx = center + Vector2.one * size * 0.5f; }
            public Rect2(float u0, float v0, float u1, float v1) { mn = new Vector2(Mathf.Min(u0, u1), Mathf.Min(v0, v1)); mx = new Vector2(Mathf.Max(u0, u1), Mathf.Max(v0, v1)); }
            public bool Hits(Rect2 o) => mn.x < o.mx.x && mx.x > o.mn.x && mn.y < o.mx.y && mx.y > o.mn.y;
            public float W => mx.x - mn.x; public float H => mx.y - mn.y;
            public Vector2 C => (mn + mx) * 0.5f;
        }

        class Ctx
        {
            public KUMeshBuilder solid, decor; public List<Vector2> poly; public float ceil; public Result res; public System.Random rng;
            public Vector2 c, U, V; public float hl, hw; public Quaternion q;
            public List<Rect2> keep = new List<Rect2>();
            public Vector2 W2(float u, float v) => c + U * u + V * v;
            public Vector3 W(float u, float y, float v) { var w = W2(u, v); return new Vector3(w.x, y, w.y); }
            public Vector2 L(Vector2 w) { var d = w - c; return new Vector2(Vector2.Dot(d, U), Vector2.Dot(d, V)); }
            public bool In(float u, float v, float m) => KUGeo.InsideBy(W2(u, v), poly, m);
            public float R() => (float)rng.NextDouble();
        }

        static bool Fits(Ctx x, Rect2 r, float margin = 0.08f)
        {
            for (int i = 0; i <= 2; i++)
                for (int j = 0; j <= 2; j++)
                    if (!x.In(Mathf.Lerp(r.mn.x, r.mx.x, i * 0.5f), Mathf.Lerp(r.mn.y, r.mx.y, j * 0.5f), margin)) return false;
            foreach (var k in x.keep) if (k.Hits(r)) return false;
            return true;
        }

        // Box in local (u, v) space; size.x along U, size.z along V.
        static void LBox(Ctx x, KUMeshBuilder m, Slot s, float u, float y, float v, Vector3 size, float extraYaw = 0f, Slot top = Slot.Count)
        {
            var q = x.q * Quaternion.Euler(0, extraYaw, 0);
            m.Box((int)s, x.W(u, y, v), size, q, top == Slot.Count ? -1 : (int)top);
        }

        // Partition from local a to b (with door gaps given in metres along it).
        static void Partition(Ctx x, Vector2 la, Vector2 lb, List<Vector2> doorGaps, float leafSide = 1f)
        {
            var A = x.W2(la.x, la.y); var B = x.W2(lb.x, lb.y);
            float len = (B - A).magnitude; if (len < 0.3f) return;
            var dir = (B - A) / len; var q = KUGeo.Yaw(dir);
            foreach (var piece in KUGeo.ClipInside(A, B, x.poly, 0.02f))
            {
                var runs = Subtract(piece, doorGaps ?? new List<Vector2>());
                foreach (var r in runs)
                {
                    var m = A + dir * (r.x + r.y) * 0.5f;
                    x.solid.Box((int)Slot.Dado, new Vector3(m.x, DadoH * 0.5f, m.y), new Vector3(r.y - r.x, DadoH, PartT), q);
                    x.solid.Box((int)Slot.Plaster, new Vector3(m.x, (DadoH + x.ceil) * 0.5f, m.y), new Vector3(r.y - r.x, x.ceil - DadoH, PartT), q);
                    x.solid.Box((int)Slot.Wood, new Vector3(m.x, 0.06f, m.y), new Vector3(r.y - r.x, 0.12f, PartT + 0.03f), q); // skirting
                }
                if (doorGaps == null) continue;
                foreach (var g in doorGaps)
                {
                    float g0 = Mathf.Max(g.x, piece.x), g1 = Mathf.Min(g.y, piece.y);
                    if (g1 - g0 < 0.3f) continue;
                    var m = A + dir * (g0 + g1) * 0.5f;
                    x.solid.Box((int)Slot.Plaster, new Vector3(m.x, (RoomDoorH + x.ceil) * 0.5f, m.y), new Vector3(g1 - g0, x.ceil - RoomDoorH, PartT), q);
                    foreach (var gs in new[] { g0 + 0.04f, g1 - 0.04f })
                    {
                        var f = A + dir * gs;
                        x.decor.Box((int)Slot.DarkWood, new Vector3(f.x, RoomDoorH * 0.5f, f.y), new Vector3(0.08f, RoomDoorH, PartT + 0.04f), q);
                    }
                    // an open wooden door leaf against the wall
                    var hinge = A + dir * (g0 + 0.05f);
                    var nrm = new Vector2(-dir.y, dir.x);
                    var leaf = hinge + nrm * leafSide * ((g1 - g0) * 0.5f + PartT * 0.5f) + dir * 0.02f;
                    x.decor.Box((int)Slot.DarkWood, new Vector3(leaf.x, RoomDoorH * 0.5f - 0.02f, leaf.y), new Vector3(0.04f, RoomDoorH - 0.06f, g1 - g0 - 0.1f), q);
                }
            }
        }

        static void Corridor(Ctx x, KURoomTheme theme)
        {
            float side = CorrHalf + PartT * 0.5f;
            int rooms = Mathf.Max(1, Mathf.FloorToInt(x.hl * 2f / RoomLen));
            float len = x.hl * 2f / rooms;
            int roomNo = 1;
            x.keep.Add(new Rect2(-x.hl - 2f, -CorrHalf + 0.05f, x.hl + 2f, CorrHalf - 0.05f)); // keep the corridor clear
            foreach (int sgn in new[] { 1, -1 })
            {
                var gaps = new List<Vector2>();
                float wallStart = -x.hl - 1f;
                for (int k = 0; k < rooms; k++)
                {
                    float u0 = -x.hl + k * len, u1 = u0 + len;
                    float du = u0 + Mathf.Min(1.6f, len * 0.3f);
                    if (!x.In(du, sgn * (side + 1.2f), 0.3f)) continue;
                    gaps.Add(new Vector2(du - RoomDoorW * 0.5f - wallStart, du + RoomDoorW * 0.5f - wallStart));
                    x.keep.Add(new Rect2(new Vector2(du, sgn * (side + 0.9f)), 1.8f));
                }
                Partition(x, new Vector2(wallStart, sgn * side), new Vector2(x.hl + 1f, sgn * side), gaps, sgn);
                for (int k = 1; k < rooms; k++)
                {
                    float ub = -x.hl + k * len;
                    Partition(x, new Vector2(ub, sgn * (side + PartT * 0.5f)), new Vector2(ub, sgn * (x.hw + 1f)), null);
                }
                for (int k = 0; k < rooms; k++)
                {
                    float u0 = -x.hl + k * len + PartT, u1 = -x.hl + (k + 1) * len - PartT;
                    float v0 = sgn * (side + PartT), v1 = sgn * x.hw;
                    var r = new Rect2(u0, v0, u1, v1);
                    var kind = PickKind(theme, sgn, k, rooms);
                    Furnish(x, r, kind, sgn > 0 ? -1 : 1);
                    float du = -x.hl + k * len + Mathf.Min(1.6f, len * 0.3f);
                    if (x.In(du, sgn * side, 0.3f))
                        x.res.plates.Add((x.W(du + RoomDoorW * 0.5f + 0.45f, 1.75f, sgn * (side - PartT * 0.5f - 0.02f)), x.q * Quaternion.Euler(0, sgn > 0 ? 0 : 180, 0), Plate(kind, roomNo++)));
                }
            }
            // corridor dressing: tube lights, benches, notice boards, water cooler
            for (float u = -x.hl + 3f; u < x.hl - 1f; u += 6f)
            {
                if (!x.In(u, 0, 0.3f)) continue;
                LBox(x, x.decor, Slot.Light, u, x.ceil - 0.04f, 0, new Vector3(1.2f, 0.05f, 0.1f));
                x.res.lights.Add((x.W(u, x.ceil - 0.8f, 0), 7f));
            }
            for (float u = -x.hl + 5f; u < x.hl - 3f; u += 11f)
            {
                if (x.In(u, CorrHalf - 0.3f, 0.2f)) { Bench(x, u, CorrHalf - 0.3f); }
                if (x.In(u + 4f, -CorrHalf, 0.3f)) LBox(x, x.decor, Slot.Cork, u + 4f, 1.6f, -CorrHalf + 0.02f, new Vector3(1.4f, 0.9f, 0.03f));
            }
            if (x.In(-x.hl + 2.5f, -CorrHalf + 0.3f, 0.2f)) Cooler(x, -x.hl + 2.5f, -CorrHalf + 0.3f);
        }

        static void Enfilade(Ctx x, KURoomTheme theme)
        {
            int rooms = Mathf.Max(1, Mathf.FloorToInt(x.hl * 2f / RoomLen));
            float len = x.hl * 2f / rooms;
            x.keep.Add(new Rect2(-x.hl - 2f, -0.7f, x.hl + 2f, 0.7f)); // walkway through the rooms
            for (int k = 1; k < rooms; k++)
            {
                float ub = -x.hl + k * len, vStart = -x.hw - 1f;
                Partition(x, new Vector2(ub, vStart), new Vector2(ub, x.hw + 1f), new List<Vector2> { new Vector2(-vStart - RoomDoorW * 0.5f, -vStart + RoomDoorW * 0.5f) });
            }
            for (int k = 0; k < rooms; k++)
            {
                float u0 = -x.hl + k * len + PartT, u1 = -x.hl + (k + 1) * len - PartT;
                Furnish(x, new Rect2(u0, -x.hw, u1, x.hw), PickKind(theme, 1, k, rooms), 0);
            }
        }

        static void OpenHall(Ctx x, KUBuilding b)
        {
            var r = new Rect2(-x.hl, -x.hw, x.hl, x.hw);
            var name = (b.displayName ?? "").ToLowerInvariant();
            if (b.theme == KURoomTheme.Library)
            {
                x.keep.Add(new Rect2(-x.hl - 2f, -1.1f, x.hl + 2f, 1.1f));
                // issue counter near the middle, stacks on one half, reading tables on the other
                LBox(x, x.solid, Slot.DarkWood, 0, 0.55f, 2.2f, new Vector3(3.2f, 1.1f, 0.7f), 0, Slot.Wood);
                Furnish(x, new Rect2(-x.hl, -x.hw, x.hl, -1.2f), RoomKind.Stacks, 0);
                Furnish(x, new Rect2(-x.hl, 3.2f, x.hl, x.hw), RoomKind.Reading, 0);
                Lights(x, r);
                return;
            }
            if (name.Contains("canteen") || name.Contains("dhaba") || name.Contains("cafe")) { Furnish(x, r, RoomKind.Canteen, 0); return; }
            if (b.theme == KURoomTheme.Hall && x.hl > 8f) { Furnish(x, r, RoomKind.Auditorium, 0); return; }
            Furnish(x, r, x.hl * x.hw < 30f ? RoomKind.Office : RoomKind.Classroom, 0);
        }

        static RoomKind PickKind(KURoomTheme theme, int sgn, int k, int rooms)
        {
            if (sgn > 0 && k == 0) return RoomKind.Office;          // chairman's office by the entrance
            if (sgn < 0 && k == rooms - 1) return RoomKind.Staff;
            switch (theme)
            {
                case KURoomTheme.Lab: return (k % 2 == 0) ? RoomKind.Lab : RoomKind.Classroom;
                case KURoomTheme.Computer: return (k % 2 == 0) ? RoomKind.Computer : RoomKind.Classroom;
                case KURoomTheme.Admin: return RoomKind.Office;
                default: return (k % 3 == 2) ? RoomKind.Office : RoomKind.Classroom;
            }
        }

        static string Plate(RoomKind k, int n)
        {
            switch (k)
            {
                case RoomKind.Office: return n == 1 ? "CHAIRMAN" : "OFFICE " + n;
                case RoomKind.Lab: return "LAB " + n;
                case RoomKind.Computer: return "COMPUTER LAB " + n;
                case RoomKind.Staff: return "STAFF ROOM";
                default: return "ROOM " + (100 + n);
            }
        }

        // ---------------- furniture ----------------

        // doorSide: which v side the room is entered from (-1 / +1), 0 when it doesn't matter.
        static void Furnish(Ctx x, Rect2 r, RoomKind kind, int doorSide)
        {
            if (r.W < 1.5f || r.H < 1.5f) return;
            Lights(x, r);
            switch (kind)
            {
                case RoomKind.Classroom: Classroom(x, r); break;
                case RoomKind.Office: Office(x, r, doorSide); break;
                case RoomKind.Lab: Lab(x, r); break;
                case RoomKind.Computer: Computer(x, r); break;
                case RoomKind.Staff: Staff(x, r); break;
                case RoomKind.Stacks: Stacks(x, r); break;
                case RoomKind.Reading: Reading(x, r); break;
                case RoomKind.Canteen: Canteen(x, r); break;
                case RoomKind.Auditorium: Auditorium(x, r); break;
            }
        }

        static void Lights(Ctx x, Rect2 r)
        {
            float grid = r.W * r.H > 250f ? 6.5f : 4f;
            int nu = Mathf.Max(1, Mathf.RoundToInt(r.W / grid)), nv = Mathf.Max(1, Mathf.RoundToInt(r.H / grid));
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    float u = Mathf.Lerp(r.mn.x, r.mx.x, (i + 0.5f) / nu), v = Mathf.Lerp(r.mn.y, r.mx.y, (j + 0.5f) / nv);
                    if (!x.In(u, v, 0.5f)) continue;
                    Fan(x, u, v);
                    LBox(x, x.decor, Slot.Light, u + 1f, x.ceil - 0.04f, v, new Vector3(0.1f, 0.05f, 1.2f));
                }
            var cc = r.C;
            if (x.In(cc.x, cc.y, 0.3f) && x.res.lights.Count < 80) x.res.lights.Add((x.W(cc.x, x.ceil - 0.9f, cc.y), Mathf.Max(r.W, r.H) * 0.75f + 2f));
        }

        static void Fan(Ctx x, float u, float v)
        {
            float y = x.ceil;
            LBox(x, x.decor, Slot.Metal, u, y - 0.25f, v, new Vector3(0.04f, 0.5f, 0.04f));
            LBox(x, x.decor, Slot.Whiteboard, u, y - 0.52f, v, new Vector3(0.22f, 0.1f, 0.22f));
            float spin = x.R() * 120f;
            for (int b = 0; b < 3; b++)
            {
                var q = x.q * Quaternion.Euler(0, spin + b * 120f, 0);
                var off = q * new Vector3(0.55f, 0, 0);
                x.decor.Box((int)Slot.Whiteboard, x.W(u, y - 0.54f, v) + off, new Vector3(0.95f, 0.015f, 0.13f), q);
            }
        }

        static void AddProp(Ctx x, Prop kind, float u, float v, float yaw)
        {
            x.res.props.Add((kind, x.W(u, 0.02f, v), x.q * Quaternion.Euler(0, yaw, 0)));
        }

        static void Chair(Ctx x, float u, float v, float yaw, bool pad, Prop kind = Prop.SchoolChair)
        {
            if (RealProps) { AddProp(x, kind, u, v, yaw); return; }
            var q = x.q * Quaternion.Euler(0, yaw, 0);
            Vector3 P(float a, float y, float b) => x.W(u, 0, v) + q * new Vector3(a, y, b);
            x.decor.Box((int)Slot.Plastic, P(0, 0.45f, 0), new Vector3(0.44f, 0.05f, 0.44f), q);
            x.decor.Box((int)Slot.Plastic, P(-0.21f, 0.72f, 0), new Vector3(0.04f, 0.45f, 0.42f), q);
            foreach (var (lx, lz) in new[] { (-0.19f, -0.19f), (0.19f, -0.19f), (-0.19f, 0.19f), (0.19f, 0.19f) })
                x.decor.Box((int)Slot.Metal, P(lx, 0.22f, lz), new Vector3(0.03f, 0.44f, 0.03f), q);
            if (pad) x.decor.Box((int)Slot.Wood, P(0.12f, 0.7f, -0.22f), new Vector3(0.38f, 0.025f, 0.26f), q);
        }

        static void Classroom(Ctx x, Rect2 r)
        {
            // board on the +u wall, students face +u
            float bw = Mathf.Min(3.6f, r.H - 1.2f);
            if (bw > 1f)
            {
                LBox(x, x.decor, Slot.Whiteboard, r.mx.x - 0.03f, 1.55f, r.C.y, new Vector3(0.03f, 1.2f, bw));
                LBox(x, x.decor, Slot.Metal, r.mx.x - 0.05f, 0.93f, r.C.y, new Vector3(0.08f, 0.03f, bw));
            }
            var desk = new Rect2(new Vector2(r.mx.x - 1.4f, r.C.y), 1.3f);
            if (RealProps)
            {
                // teacher: steel desk facing the class, chair behind it
                var td = new Rect2(r.mx.x - 1.9f, r.C.y - 1.05f, r.mx.x - 0.9f, r.C.y + 1.05f);
                if (Fits(x, td)) { AddProp(x, Prop.OfficeDesk, td.C.x, td.C.y, 0f); Chair(x, td.C.x + 0.75f, td.C.y, 180f, false); }
                // students: wooden school desk with the chair tucked behind it, all facing the board
                for (float u = r.mn.x + 0.9f; u < r.mx.x - 3f; u += 1.2f)
                    for (float v = r.mn.y + 0.6f; v < r.mx.y - 0.5f; v += 0.85f)
                    {
                        if (Mathf.Abs(v - r.C.y) < 0.45f && r.H > 5f) continue; // centre aisle
                        if (!Fits(x, new Rect2(u - 0.35f, v - 0.38f, u + 0.8f, v + 0.38f))) continue;
                        Chair(x, u, v, 0f, false);
                        AddProp(x, Prop.SchoolDesk, u + 0.5f, v, 0f);
                    }
                return;
            }
            if (Fits(x, desk)) { LBox(x, x.solid, Slot.Wood, desk.C.x, 0.38f, desk.C.y, new Vector3(0.7f, 0.76f, 1.3f), 0, Slot.Wood); Chair(x, desk.C.x + 0.7f, desk.C.y, 180f, false); }
            for (float u = r.mn.x + 0.9f; u < r.mx.x - 2.6f; u += 1.0f)
                for (float v = r.mn.y + 0.6f; v < r.mx.y - 0.5f; v += 0.85f)
                {
                    if (Mathf.Abs(v - r.C.y) < 0.45f && r.H > 5f) continue; // centre aisle
                    if (Fits(x, new Rect2(new Vector2(u, v), 0.6f))) Chair(x, u, v, 0f, true);
                }
        }

        static void Office(Ctx x, Rect2 r, int doorSide)
        {
            var c = r.C;
            if (Fits(x, new Rect2(c, 1.7f)))
            {
                float top = 0.76f;
                if (RealProps && Fits(x, new Rect2(c.x - 0.2f, c.y - 1.05f, c.x + 0.8f, c.y + 1.05f))) { AddProp(x, Prop.OfficeDesk, c.x + 0.3f, c.y, 0f); top = 0.81f; }
                else LBox(x, x.solid, Slot.DarkWood, c.x + 0.3f, 0.38f, c.y, new Vector3(0.85f, 0.76f, 1.7f), 0, Slot.Green);
                Chair(x, c.x + 1.15f, c.y, 180f, false);
                Chair(x, c.x - 0.6f, c.y - 0.45f, 0f, false);
                Chair(x, c.x - 0.6f, c.y + 0.45f, 0f, false);
                LBox(x, x.decor, Slot.Screen, c.x + 0.45f, top + 0.19f, c.y + 0.4f, new Vector3(0.04f, 0.3f, 0.45f));
                LBox(x, x.decor, Slot.Books, c.x + 0.4f, top + 0.06f, c.y - 0.5f, new Vector3(0.3f, 0.12f, 0.4f));
            }
            for (float v = r.mn.y + 0.5f; v < r.mx.y - 0.5f; v += 0.55f)
                if (Fits(x, new Rect2(new Vector2(r.mx.x - 0.3f, v), 0.5f))) LBox(x, x.solid, Slot.Metal, r.mx.x - 0.28f, 0.66f, v, new Vector3(0.5f, 1.32f, 0.48f));
            if (Fits(x, new Rect2(r.mn.x + 0.5f, r.C.y - 1f, r.mn.x + 1.3f, r.C.y + 1f)))
            {
                LBox(x, x.solid, Slot.Fabric, r.mn.x + 0.85f, 0.22f, r.C.y, new Vector3(0.8f, 0.44f, 1.9f));
                LBox(x, x.decor, Slot.Fabric, r.mn.x + 0.55f, 0.6f, r.C.y, new Vector3(0.2f, 0.5f, 1.9f));
            }
            LBox(x, x.decor, Slot.DarkWood, r.mx.x - 0.03f, 1.9f, r.C.y, new Vector3(0.03f, 0.6f, 0.45f)); // framed portrait
        }

        static void Lab(Ctx x, Rect2 r)
        {
            for (float u = r.mn.x + 1.4f; u < r.mx.x - 1f; u += 2.4f)
            {
                float v0 = r.mn.y + 0.9f, v1 = r.mx.y - 0.9f;
                for (float v = v0; v < v1 - 0.5f; v += 3.2f)
                {
                    float L = Mathf.Min(2.8f, v1 - v);
                    var bench = new Rect2(u - 0.4f, v, u + 0.4f, v + L);
                    if (!Fits(x, bench)) continue;
                    LBox(x, x.solid, Slot.Wood, u, 0.45f, v + L * 0.5f, new Vector3(0.75f, 0.9f, L), 0, Slot.LabTop);
                    LBox(x, x.decor, Slot.Metal, u, 0.93f, v + L * 0.5f, new Vector3(0.3f, 0.04f, 0.3f));
                    LBox(x, x.decor, Slot.Metal, u - 0.25f, 1.15f, v + L * 0.5f, new Vector3(0.03f, 0.45f, 0.03f)); // tap
                    for (float b = v + 0.4f; b < v + L - 0.3f; b += 0.35f)
                        if (x.R() < 0.6f) LBox(x, x.decor, Slot.Glass, u + 0.15f, 1.0f, b, new Vector3(0.08f, 0.2f + x.R() * 0.12f, 0.08f));
                    for (float b = v + 0.4f; b < v + L; b += 0.8f) Stool(x, u - 0.65f, b);
                }
            }
            for (float v = r.mn.y + 0.6f; v < r.mx.y - 0.6f; v += 1.2f)
                if (Fits(x, new Rect2(new Vector2(r.mx.x - 0.3f, v), 0.6f)))
                {
                    if (RealProps) { AddProp(x, Prop.SteelShelf, r.mx.x - 0.3f, v, 180f); continue; }
                    LBox(x, x.solid, Slot.Wood, r.mx.x - 0.25f, 1.0f, v, new Vector3(0.4f, 2.0f, 1.1f)); LBox(x, x.decor, Slot.Glass, r.mx.x - 0.46f, 1.2f, v, new Vector3(0.02f, 1.4f, 1.0f));
                }
        }

        static void Stool(Ctx x, float u, float v)
        {
            LBox(x, x.decor, Slot.Plastic, u, 0.68f, v, new Vector3(0.34f, 0.04f, 0.34f));
            LBox(x, x.decor, Slot.Metal, u, 0.34f, v, new Vector3(0.05f, 0.68f, 0.05f));
        }

        static void Computer(Ctx x, Rect2 r)
        {
            LBox(x, x.decor, Slot.Whiteboard, r.mx.x - 0.03f, 1.55f, r.C.y, new Vector3(0.03f, 1.2f, Mathf.Min(3f, r.H - 1f)));
            for (float u = r.mn.x + 1.0f; u < r.mx.x - 1.8f; u += 1.7f)
                for (float v = r.mn.y + 0.8f; v < r.mx.y - 0.7f; v += 1.3f)
                {
                    var d = new Rect2(u - 0.35f, v - 0.6f, u + 0.35f, v + 0.6f);
                    if (!Fits(x, d)) continue;
                    LBox(x, x.solid, Slot.Wood, u, 0.37f, v, new Vector3(0.65f, 0.74f, 1.2f), 0, Slot.Wood);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float vv = v + s * 0.3f;
                        LBox(x, x.decor, Slot.Plastic, u + 0.1f, 0.99f, vv, new Vector3(0.04f, 0.32f, 0.48f));
                        LBox(x, x.decor, Slot.Screen, u + 0.075f, 0.99f, vv, new Vector3(0.012f, 0.28f, 0.44f));
                        LBox(x, x.decor, Slot.Plastic, u - 0.12f, 0.755f, vv, new Vector3(0.16f, 0.02f, 0.42f));
                        LBox(x, x.decor, Slot.Plastic, u + 0.15f, 0.2f, vv + 0.2f, new Vector3(0.42f, 0.4f, 0.18f));
                        Chair(x, u - 0.6f, vv, 0f, false);
                    }
                }
        }

        static void Staff(Ctx x, Rect2 r)
        {
            var c = r.C; float L = Mathf.Min(3.6f, r.W - 2f), Wd = Mathf.Min(1.2f, r.H - 2f);
            if (L > 1f && Wd > 0.6f && Fits(x, new Rect2(c.x - L * 0.5f, c.y - Wd * 0.5f, c.x + L * 0.5f, c.y + Wd * 0.5f)))
            {
                LBox(x, x.solid, Slot.DarkWood, c.x, 0.38f, c.y, new Vector3(L, 0.76f, Wd));
                for (float u = c.x - L * 0.5f + 0.4f; u < c.x + L * 0.5f; u += 0.8f) { Chair(x, u, c.y - Wd * 0.5f - 0.35f, 90f, false, Prop.Monobloc); Chair(x, u, c.y + Wd * 0.5f + 0.35f, -90f, false, Prop.Monobloc); }
            }
            for (float v = r.mn.y + 0.5f; v < r.mx.y - 0.5f; v += 0.55f)
                if (Fits(x, new Rect2(new Vector2(r.mx.x - 0.3f, v), 0.5f))) LBox(x, x.solid, Slot.Metal, r.mx.x - 0.28f, 0.95f, v, new Vector3(0.45f, 1.9f, 0.5f));
            LBox(x, x.decor, Slot.Cork, r.mn.x + 0.02f, 1.6f, r.C.y, new Vector3(0.03f, 0.9f, Mathf.Min(2f, r.H - 1f)));
        }

        static void Shelf(Ctx x, float u, float v, float L, bool alongV)
        {
            var size = alongV ? new Vector3(0.45f, 2.1f, L) : new Vector3(L, 2.1f, 0.45f);
            LBox(x, x.solid, Slot.DarkWood, u, 1.05f, v, size);
            for (int s = 0; s < 5; s++)
            {
                float y = 0.3f + s * 0.4f;
                var bs = alongV ? new Vector3(0.5f, 0.3f, L - 0.1f) : new Vector3(L - 0.1f, 0.3f, 0.5f);
                LBox(x, x.decor, Slot.Books, u, y + 0.15f, v, bs);
            }
        }

        static void Stacks(Ctx x, Rect2 r)
        {
            for (float u = r.mn.x + 1.2f; u < r.mx.x - 0.6f; u += 1.8f)
                for (float v = r.mn.y + 0.8f; v < r.mx.y - 0.8f; v += 5.6f)
                {
                    float L = Mathf.Min(4.6f, r.mx.y - 0.8f - v);
                    if (L < 1f) continue;
                    if (Fits(x, new Rect2(u - 0.25f, v, u + 0.25f, v + L))) Shelf(x, u, v + L * 0.5f, L, true);
                }
        }

        static void Reading(Ctx x, Rect2 r)
        {
            for (float u = r.mn.x + 1.4f; u < r.mx.x - 1.2f; u += 3.2f)
                for (float v = r.mn.y + 1.4f; v < r.mx.y - 1f; v += 2.6f)
                {
                    if (!Fits(x, new Rect2(u - 1.1f, v - 0.5f, u + 1.1f, v + 0.5f))) continue;
                    LBox(x, x.solid, Slot.Wood, u, 0.38f, v, new Vector3(2.2f, 0.76f, 0.95f), 0, Slot.Green);
                    for (float a = u - 0.7f; a <= u + 0.7f; a += 0.7f) { Chair(x, a, v - 0.75f, 90f, false); Chair(x, a, v + 0.75f, -90f, false); }
                    if (x.R() < 0.5f) LBox(x, x.decor, Slot.Books, u - 0.3f, 0.8f, v, new Vector3(0.3f, 0.06f, 0.22f));
                }
        }

        static void Canteen(Ctx x, Rect2 r)
        {
            LBox(x, x.solid, Slot.Metal, r.mx.x - 0.6f, 0.5f, r.C.y, new Vector3(0.7f, 1.0f, Mathf.Min(4f, r.H - 1f)), 0, Slot.LabTop);
            for (float u = r.mn.x + 1.2f; u < r.mx.x - 2f; u += 2.2f)
                for (float v = r.mn.y + 1.2f; v < r.mx.y - 1f; v += 2.2f)
                {
                    if (!Fits(x, new Rect2(new Vector2(u, v), 1.6f))) continue;
                    LBox(x, x.solid, Slot.Plastic, u, 0.37f, v, new Vector3(0.9f, 0.74f, 0.9f), 0, Slot.Whiteboard);
                    Chair(x, u - 0.7f, v, 0f, false, Prop.Monobloc); Chair(x, u + 0.7f, v, 180f, false, Prop.Monobloc);
                }
        }

        static void Auditorium(Ctx x, Rect2 r)
        {
            float stage = Mathf.Min(5f, r.W * 0.25f);
            if (Fits(x, new Rect2(r.mx.x - stage, r.mn.y + 0.5f, r.mx.x - 0.3f, r.mx.y - 0.5f), 0.05f))
                LBox(x, x.solid, Slot.DarkWood, r.mx.x - stage * 0.5f - 0.2f, 0.4f, r.C.y, new Vector3(stage - 0.4f, 0.8f, r.H - 1f));
            for (float u = r.mn.x + 1f; u < r.mx.x - stage - 1.5f; u += 1.0f)
                for (float v = r.mn.y + 0.8f; v < r.mx.y - 0.8f; v += 0.6f)
                {
                    if (Mathf.Abs(v - r.C.y) < 0.8f) continue;
                    if (Fits(x, new Rect2(new Vector2(u, v), 0.5f))) Chair(x, u, v, 0f, false);
                }
        }

        static void Bench(Ctx x, float u, float v)
        {
            LBox(x, x.solid, Slot.Wood, u, 0.44f, v, new Vector3(1.8f, 0.05f, 0.4f));
            foreach (float a in new[] { -0.8f, 0.8f }) LBox(x, x.decor, Slot.Metal, u + a, 0.22f, v, new Vector3(0.05f, 0.44f, 0.36f));
        }

        static void Cooler(Ctx x, float u, float v)
        {
            LBox(x, x.solid, Slot.Metal, u, 0.6f, v, new Vector3(0.55f, 1.2f, 0.5f));
            LBox(x, x.decor, Slot.Glass, u, 1.3f, v, new Vector3(0.3f, 0.2f, 0.3f));
        }
    }
}
