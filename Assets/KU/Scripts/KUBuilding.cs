// One campus building from the OpenStreetMap footprint. Holds what the runtime needs to open it up
// (hollow shell + interior) when the player walks near it. Filled in by KU > Build Playable Campus.
using System.Collections.Generic;
using UnityEngine;

namespace KU
{
    public enum KURoomTheme { Department, Library, Lab, Computer, Admin, Hall }

    public class KUBuilding : MonoBehaviour
    {
        public const float Storey = 3.6f;      // matches the dresser
        public const float Bay = 3.2f;         // one window bay
        public const float BaysPerTile = 4f;   // facade texture holds 4 bays x 2 storeys
        public const float StoreysPerTile = 2f;

        public string displayName;
        public KURoomTheme theme;
        public float height;
        public Vector2[] footprint;            // metres, x = east, y = north
        public Material facade;
        public Material roof;
        public bool enterable;

        [System.NonSerialized] public GameObject opened;

        public Vector2 Centroid
        {
            get { var s = Vector2.zero; foreach (var p in footprint) s += p; return s / footprint.Length; }
        }

        public float Distance(Vector2 p) => KUGeo.Inside(p, footprint) ? 0f : KUGeo.DistToEdges(p, footprint);

        public static KURoomTheme ThemeFor(string name)
        {
            var n = (name ?? "").ToLowerInvariant();
            bool Has(params string[] k) { foreach (var x in k) if (n.Contains(x)) return true; return false; }
            if (Has("library")) return KURoomTheme.Library;
            if (Has("ubit", "computer", "software", "information tech")) return KURoomTheme.Computer;
            if (Has("chemi", "pharma", "physics", "zoolog", "botan", "microbio", "biochem", "genetic", "biotech", "marine", "food science", "physiolog", "geolog", "lab", "research", "h.e.j", "hej", "panjwani", "iccbs")) return KURoomTheme.Lab;
            if (Has("administration block", "admin block", "registrar", "office", "bank", "vice chancellor")) return KURoomTheme.Admin;
            if (Has("auditorium", "hall", "gymnasium", "arts lobby", "canteen", "dhaba")) return KURoomTheme.Hall;
            return KURoomTheme.Department;
        }
    }
}
