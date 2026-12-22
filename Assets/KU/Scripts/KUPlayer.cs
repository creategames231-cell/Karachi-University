// Third-person student: walk, run (stamina), crouch, jump, and an orbit camera that stays inside rooms.
// V switches to first person. Esc frees the mouse; click to lock it again.
using UnityEngine;
using UnityEngine.InputSystem;

namespace KU
{
    [RequireComponent(typeof(CharacterController))]
    public class KUPlayer : MonoBehaviour
    {
        public Camera cam;
        public Material skin, shirt, jeans, hair, bag, shoes;
        public float walkSpeed = 2.4f, runSpeed = 5.6f, crouchSpeed = 1.3f;
        public float mouseSensitivity = 0.12f;

        public float Stamina { get; private set; } = 1f;
        public bool Running { get; private set; }
        public bool Crouching { get; private set; }
        public bool FirstPerson { get; private set; }
        public float Speed { get; private set; }

        CharacterController cc;
        float yaw, pitch = 8f, camDist = 3.4f, shownDist = 3.4f, vy;
        Vector3 hv;
        Transform body, legL, legR, armL, armR;
        Renderer[] bodyRenderers;
        float phase, crouchBlend;
        bool exhausted;

        void Start()
        {
            cc = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
            transform.rotation = Quaternion.identity;
            BuildBody();
            Lock(true);
        }

        /// <summary>Moves the player (used for respawns and testing).</summary>
        public void Teleport(Vector3 pos, float yawDeg, float pitchDeg, bool firstPerson = false)
        {
            if (cc == null) cc = GetComponent<CharacterController>();
            cc.enabled = false; transform.position = pos; cc.enabled = true;
            yaw = yawDeg; pitch = pitchDeg; hv = Vector3.zero; FirstPerson = firstPerson;
            if (body != null) body.rotation = Quaternion.Euler(0, yaw, 0);
        }

        static void Lock(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void Update()
        {
            var kb = Keyboard.current; var ms = Mouse.current;
            if (kb == null) return;
            float dt = Time.deltaTime;

            if (kb.escapeKey.wasPressedThisFrame) Lock(false);
            if (ms != null && ms.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) Lock(true);
            if (kb.vKey.wasPressedThisFrame) FirstPerson = !FirstPerson;
            if (kb.cKey.wasPressedThisFrame) Crouching = !Crouching;

            if (ms != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var d = ms.delta.ReadValue() * mouseSensitivity;
                yaw += d.x; pitch -= d.y;
                pitch = Mathf.Clamp(pitch, FirstPerson ? -80f : -40f, FirstPerson ? 80f : 70f);
                camDist = Mathf.Clamp(camDist - ms.scroll.ReadValue().y * 0.004f, 1.6f, 8f);
            }

            var input = new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
            if (input.sqrMagnitude > 1f) input.Normalize();

            bool wantsRun = (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) && input.sqrMagnitude > 0.1f;
            if (wantsRun && Crouching) Crouching = false;
            if (Stamina <= 0.01f) exhausted = true;
            if (exhausted && Stamina > 0.3f) exhausted = false;
            Running = wantsRun && !exhausted;
            Stamina = Mathf.Clamp01(Stamina + (Running ? -dt / 9f : dt / (input.sqrMagnitude > 0.1f ? 7f : 4f)));

            float target = Running ? runSpeed : Crouching ? crouchSpeed : walkSpeed;
            var move = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y) * target;
            hv = Vector3.MoveTowards(hv, move, (cc.isGrounded ? 18f : 4f) * dt);
            Speed = new Vector2(hv.x, hv.z).magnitude;

            if (cc.isGrounded)
            {
                vy = -2f;
                if (kb.spaceKey.wasPressedThisFrame && !Crouching) vy = 4.2f;
            }
            vy += Physics.gravity.y * dt;
            cc.Move((hv + Vector3.up * vy) * dt);

            crouchBlend = Mathf.MoveTowards(crouchBlend, Crouching ? 1f : 0f, dt * 4f);
            cc.height = Mathf.Lerp(1.75f, 1.2f, crouchBlend);
            cc.center = new Vector3(0, cc.height * 0.5f, 0);

            Animate(dt);
        }

        void Animate(float dt)
        {
            if (body == null) return;
            if (FirstPerson) body.rotation = Quaternion.Euler(0, yaw, 0);
            else if (Speed > 0.15f) body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(new Vector3(hv.x, 0, hv.z)), dt * 10f);
            phase += Speed * dt * (Running ? 2.0f : 2.9f);
            float amp = Mathf.Clamp01(Speed / walkSpeed) * (Running ? 50f : 32f);
            float s = Mathf.Sin(phase) * amp;
            legL.localRotation = Quaternion.Euler(s - crouchBlend * 50f, 0, 0);
            legR.localRotation = Quaternion.Euler(-s - crouchBlend * 50f, 0, 0);
            armL.localRotation = Quaternion.Euler(-s * 0.8f, 0, -4f);
            armR.localRotation = Quaternion.Euler(s * 0.8f, 0, 4f);
            float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.04f * Mathf.Clamp01(Speed / walkSpeed);
            body.localPosition = new Vector3(0, bob - crouchBlend * 0.42f, 0);
            body.GetChild(0).localRotation = Quaternion.Euler(crouchBlend * 25f + (Running ? 10f : 0f), 0, 0);
            foreach (var r in bodyRenderers) r.enabled = !FirstPerson;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            var rot = Quaternion.Euler(pitch, yaw, 0);
            float eye = Mathf.Lerp(1.62f, 1.1f, crouchBlend);
            var pivot = transform.position + Vector3.up * eye;
            if (FirstPerson)
            {
                cam.transform.SetPositionAndRotation(pivot + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 0.12f, rot);
                shownDist = 0.3f;
                return;
            }
            var offset = rot * new Vector3(0.5f, 0.15f, -camDist);
            float want = offset.magnitude;
            const int mask = ~(1 << 2); // everything but the player (Ignore Raycast layer)
            if (Physics.SphereCast(pivot, 0.22f, offset / want, out var hit, want, mask, QueryTriggerInteraction.Ignore))
                want = Mathf.Max(0.3f, hit.distance - 0.05f);
            shownDist = want < shownDist ? want : Mathf.Lerp(shownDist, want, Time.deltaTime * 6f);
            cam.transform.SetPositionAndRotation(pivot + offset.normalized * shownDist, rot);
        }

        // ---------------- body: a KU student with a backpack ----------------
        void BuildBody()
        {
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            var torsoPivot = new GameObject("Torso").transform; torsoPivot.SetParent(body, false); torsoPivot.localPosition = new Vector3(0, 0.95f, 0);

            Part(PrimitiveType.Capsule, torsoPivot, new Vector3(0, 0.28f, 0), new Vector3(0.4f, 0.32f, 0.24f), shirt);          // torso
            Part(PrimitiveType.Cube, torsoPivot, new Vector3(0, 0.02f, 0), new Vector3(0.36f, 0.14f, 0.22f), jeans);             // hips
            Part(PrimitiveType.Cylinder, torsoPivot, new Vector3(0, 0.6f, 0), new Vector3(0.1f, 0.05f, 0.1f), skin);             // neck
            Part(PrimitiveType.Sphere, torsoPivot, new Vector3(0, 0.76f, 0.01f), new Vector3(0.22f, 0.25f, 0.23f), skin);        // head
            Part(PrimitiveType.Sphere, torsoPivot, new Vector3(0, 0.83f, -0.015f), new Vector3(0.235f, 0.16f, 0.245f), hair);    // hair
            Part(PrimitiveType.Cube, torsoPivot, new Vector3(0, 0.3f, -0.19f), new Vector3(0.3f, 0.38f, 0.14f), bag);            // backpack
            Part(PrimitiveType.Cube, torsoPivot, new Vector3(0.11f, 0.33f, -0.11f), new Vector3(0.04f, 0.42f, 0.02f), bag);       // straps
            Part(PrimitiveType.Cube, torsoPivot, new Vector3(-0.11f, 0.33f, -0.11f), new Vector3(0.04f, 0.42f, 0.02f), bag);

            legL = Limb(body, new Vector3(-0.1f, 0.92f, 0), 0.46f, 0.15f, jeans, shoes, true);
            legR = Limb(body, new Vector3(0.1f, 0.92f, 0), 0.46f, 0.15f, jeans, shoes, true);
            armL = Limb(torsoPivot, new Vector3(-0.26f, 0.5f, 0), 0.34f, 0.1f, shirt, skin, false);
            armR = Limb(torsoPivot, new Vector3(0.26f, 0.5f, 0), 0.34f, 0.1f, shirt, skin, false);

            foreach (var t in GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;
            bodyRenderers = body.GetComponentsInChildren<Renderer>();
        }

        Transform Limb(Transform parent, Vector3 at, float len, float thick, Material upper, Material end, bool leg)
        {
            var pivot = new GameObject(leg ? "Leg" : "Arm").transform;
            pivot.SetParent(parent, false); pivot.localPosition = at;
            Part(PrimitiveType.Capsule, pivot, new Vector3(0, -len, 0), new Vector3(thick, len, thick), upper);
            if (leg) Part(PrimitiveType.Cube, pivot, new Vector3(0, -len * 2f + 0.03f, 0.05f), new Vector3(0.12f, 0.08f, 0.27f), end);
            else Part(PrimitiveType.Sphere, pivot, new Vector3(0, -len * 2f, 0), Vector3.one * 0.09f, end);
            return pivot;
        }

        static void Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            if (m != null) go.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
    }
}
