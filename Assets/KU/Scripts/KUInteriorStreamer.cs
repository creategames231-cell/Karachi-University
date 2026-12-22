// Opens the buildings around the player (hollow shell + furnished ground floor) and closes them again
// when the player walks away, so all ~400 campus buildings can be entered without loading them all at once.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KU
{
    public class KUInteriorStreamer : MonoBehaviour
    {
        public Material[] kit = new Material[(int)Slot.Count];   // indexed by Slot
        public Font plateFont;
        public Material textMaterial;   // KU/Text3D using the font's texture
        public GameObject[] props = new GameObject[(int)Prop.Count];   // scanned furniture, indexed by Prop
        public const int PropLayer = 8;
        public float propCullDistance = 18f;   // furniture further than this is not drawn (it is behind walls anyway)
        public float indoorAmbient = 1.6f;     // daylight through windows and doors: lift the sky light while inside
        SphericalHarmonicsL2 baseProbe; float ambientBoost = 1f;

        void OnEnable() { Font.textureRebuilt += OnFontRebuilt; SyncText(); }
        void OnDisable() { Font.textureRebuilt -= OnFontRebuilt; }
        void OnFontRebuilt(Font f) { if (f == plateFont) SyncText(); }
        void SyncText() { if (textMaterial != null && plateFont != null) textMaterial.mainTexture = plateFont.material.mainTexture; }
        public Transform player;
        public float openDistance = 24f;
        public float closeDistance = 45f;
        public int maxOpen = 5;
        public int maxActiveLights = 16;   // only the tube lights nearest the player are switched on

        public KUBuilding Inside { get; private set; }
        public KUBuilding Nearest { get; private set; }
        public float NearestDistance { get; private set; }

        KUBuilding[] all;
        Vector2[] centres; float[] radii;
        readonly List<KUBuilding> open = new List<KUBuilding>();
        readonly List<Light> lightPool = new List<Light>();
        float nextCheck;

        void Start()
        {
            bool real = props != null && props.Length == (int)Prop.Count;
            if (real) foreach (var pr in props) if (pr == null) real = false;
            KUInteriorBuilder.RealProps = real;
            baseProbe = RenderSettings.ambientProbe;
            var cam = Camera.main;
            if (cam != null)
            {
                var d = new float[32]; d[PropLayer] = propCullDistance;
                cam.layerCullDistances = d; cam.layerCullSpherical = true;
            }
            all = FindObjectsByType<KUBuilding>(FindObjectsSortMode.None);
            centres = new Vector2[all.Length]; radii = new float[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                centres[i] = all[i].Centroid;
                float r = 0; foreach (var p in all[i].footprint) r = Mathf.Max(r, (p - centres[i]).magnitude);
                radii[i] = r;
            }
        }

        void Update()
        {
            float target = Inside != null ? indoorAmbient : 1f;
            if (!Mathf.Approximately(ambientBoost, target))
            {
                ambientBoost = Mathf.MoveTowards(ambientBoost, target, Time.deltaTime * 1.5f);
                RenderSettings.ambientProbe = baseProbe * ambientBoost;
            }
            if (player == null || all == null || Time.time < nextCheck) return;
            nextCheck = Time.time + 0.15f;
            var p = new Vector2(player.position.x, player.position.z);

            Inside = null; Nearest = null; NearestDistance = float.MaxValue;
            var wanted = new List<(KUBuilding b, float d)>();
            for (int i = 0; i < all.Length; i++)
            {
                float rough = (centres[i] - p).magnitude - radii[i];
                if (rough > closeDistance) continue;
                var b = all[i];
                float d = b.Distance(p);
                if (d <= 0f) Inside = b;
                if (d < NearestDistance && !string.IsNullOrEmpty(b.displayName)) { NearestDistance = d; Nearest = b; }
                if (b.enterable && d < openDistance) wanted.Add((b, d));
            }
            wanted.Sort((x, y) => x.d.CompareTo(y.d));

            for (int i = open.Count - 1; i >= 0; i--)
            {
                var b = open[i];
                if (b == Inside) continue;
                if (b.Distance(p) > closeDistance) Close(b);
            }
            UpdateLights();
            for (int i = 0; i < wanted.Count && i < maxOpen; i++)
                if (wanted[i].b.opened == null)
                {
                    if (open.Count >= maxOpen) CloseFarthest(p, wanted[i].d);
                    if (open.Count < maxOpen) { Open(wanted[i].b); break; } // one per check keeps frame hitches small
                }
        }

        void UpdateLights()
        {
            lightPool.RemoveAll(l => l == null);
            var pp = player.position;
            lightPool.Sort((a, b) => (a.transform.position - pp).sqrMagnitude.CompareTo((b.transform.position - pp).sqrMagnitude));
            for (int i = 0; i < lightPool.Count; i++)
            {
                bool on = i < maxActiveLights && (lightPool[i].transform.position - pp).sqrMagnitude < 30f * 30f;
                if (lightPool[i].enabled != on) lightPool[i].enabled = on;
            }
        }

        void CloseFarthest(Vector2 p, float than)
        {
            KUBuilding far = null; float fd = than;
            foreach (var b in open) { if (b == Inside) continue; float d = b.Distance(p); if (d > fd) { fd = d; far = b; } }
            if (far != null) Close(far);
        }

        Material[] Mats(KUBuilding b)
        {
            var m = (Material[])kit.Clone();
            m[(int)Slot.Facade] = b.facade;
            m[(int)Slot.Roof] = b.roof;
            return m;
        }

        public void Open(KUBuilding b)
        {
            var r = KUInteriorBuilder.Build(b);
            var root = new GameObject(b.name + " (open)");
            root.transform.SetParent(transform, false);

            var solid = new GameObject("Shell");
            solid.transform.SetParent(root.transform, false);
            solid.AddComponent<MeshFilter>().sharedMesh = r.solid;
            var sr = solid.AddComponent<MeshRenderer>(); sr.sharedMaterials = Mats(b); sr.shadowCastingMode = ShadowCastingMode.TwoSided;
            solid.AddComponent<MeshCollider>().sharedMesh = r.solid;

            var decor = new GameObject("Furniture");
            decor.transform.SetParent(root.transform, false);
            decor.AddComponent<MeshFilter>().sharedMesh = r.decor;
            var dr = decor.AddComponent<MeshRenderer>(); dr.sharedMaterials = Mats(b); dr.shadowCastingMode = ShadowCastingMode.Off;

            foreach (var (pos, range) in r.lights)
            {
                var lg = new GameObject("Tube light");
                lg.transform.SetParent(root.transform, false);
                lg.transform.position = pos;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.range = Mathf.Clamp(range, 6f, 16f); l.intensity = 2.8f;
                l.color = new Color(1f, 0.97f, 0.92f); l.shadows = LightShadows.None;
                l.enabled = false; lightPool.Add(l);
            }
            foreach (var (pos, rot, text) in r.plates) Plate(root.transform, pos, rot, text);
            if (r.props.Count > 0 && KUInteriorBuilder.RealProps)
            {
                var holder = new GameObject("Props");
                holder.transform.SetParent(root.transform, false);
                StartCoroutine(PlaceProps(holder.transform, r.props));
            }

            var mr = b.GetComponent<MeshRenderer>(); if (mr) mr.enabled = false;
            var mc = b.GetComponent<MeshCollider>(); if (mc) mc.enabled = false;
            foreach (Transform c in b.transform) if (c.name == "DoorPanel") c.gameObject.SetActive(false);
            b.opened = root;
            open.Add(b);
        }

        public void Close(KUBuilding b)
        {
            if (b.opened != null)
            {
                foreach (var f in b.opened.GetComponentsInChildren<MeshFilter>())
                    if (f.name == "Shell" || f.name == "Furniture") Destroy(f.sharedMesh); // only the meshes we generated
                Destroy(b.opened);
            }
            b.opened = null;
            var mr = b.GetComponent<MeshRenderer>(); if (mr) mr.enabled = true;
            var mc = b.GetComponent<MeshCollider>(); if (mc) mc.enabled = true;
            foreach (Transform c in b.transform) if (c.name == "DoorPanel") c.gameObject.SetActive(true);
            open.Remove(b);
        }

        // A few dozen per frame so walking up to a big department does not hitch.
        System.Collections.IEnumerator PlaceProps(Transform holder, List<(Prop kind, Vector3 pos, Quaternion rot)> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (holder == null) yield break; // building closed meanwhile
                var (kind, pos, rot) = list[i];
                Instantiate(props[(int)kind], pos, rot, holder);
                if (i % 40 == 39) yield return null;
            }
        }

        void Plate(Transform parent, Vector3 pos, Quaternion rot, string text)
        {
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(board.GetComponent<Collider>());
            board.name = "Plate " + text;
            board.transform.SetParent(parent, false);
            board.transform.SetPositionAndRotation(pos, rot);
            board.transform.localScale = new Vector3(0.5f + text.Length * 0.045f, 0.16f, 0.015f);
            board.GetComponent<MeshRenderer>().sharedMaterial = kit[(int)Slot.Whiteboard];
            var t = new GameObject("Text");
            t.transform.SetParent(parent, false);
            t.transform.SetPositionAndRotation(pos + rot * new Vector3(0, 0, -0.01f), rot);
            var tm = t.AddComponent<TextMesh>();
            tm.text = text; tm.fontSize = 48; tm.characterSize = 0.012f; tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(0.05f, 0.25f, 0.12f);
            if (plateFont != null) { tm.font = plateFont; t.GetComponent<MeshRenderer>().sharedMaterial = textMaterial != null ? textMaterial : plateFont.material; }
        }
    }
}
