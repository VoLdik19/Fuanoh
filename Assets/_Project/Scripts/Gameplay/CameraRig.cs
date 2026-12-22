using UnityEngine;

namespace M2
{
    /// <summary>Kamera jako v Metin2: orbit kolem hráče, pravé tlačítko otáčí, kolečko/R/F zoom, Q/E otočení, T/G náklon.</summary>
    public class CameraRig : MonoBehaviour
    {
        public Transform target;
        public float yaw = 0f, pitch = 28f, distance = 9f;
        public Camera cam;
        public bool menuMode;
        float menuT;
        // otáčení pravým tlačítkem: začne jen mimo UI (PTM na předmět v inventáři kamerou neotočí);
        // po prvním pohybu se kurzor zamkne na místě a po puštění se vrátí tam, kde byl
        bool rmbHeld; float rmbMoved; Vector2 lockPos;
        public static bool Rotating { get; private set; }
        public static Vector2 RotateCursorPos { get; private set; }
        /// <summary>Otřes kamery (zásah, kritický úder, výbuch kamene…): síla v metrech, doznívá.</summary>
        public static float shake;
        public static void Shake(float amount) { if (SettingsUI.CameraShake) shake = Mathf.Max(shake, amount); }
        // v0.18.0 (U2): plynulý zoom (kolečko mění cíl), natáčení za postavou při běhu, průhledné překážky (shader M2/LitVC)
        float wantDist = -1f, lastDist = -1f;
        public static bool SeeThrough = true;
        static readonly int SeeId = Shader.PropertyToID("_M2See");
        Vector3 lastTargetPos;

        void Awake() { cam = GetComponent<Camera>(); }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (menuMode || target == null) Shader.SetGlobalVector(SeeId, Vector4.zero);
            if (menuMode)
            {
                // pomalý průlet nad vesnicí v menu
                menuT += dt * 0.05f;
                Vector3 c = new Vector3(0, 0, 0);
                Vector3 p = c + new Vector3(Mathf.Sin(menuT) * 30f, 16f, Mathf.Cos(menuT) * 30f);
                transform.position = p;
                transform.rotation = Quaternion.LookRotation(c + Vector3.up * 2f - p);
                return;
            }
            if (target == null) return;
            bool typing = GameUI.I != null && GameUI.I.ChatFocused;
            if (In.MouseDown(1) && (GameUI.I == null || !GameUI.I.MouseOverUI)) { rmbHeld = true; rmbMoved = 0f; lockPos = In.MousePos; }
            if (rmbHeld && In.Mouse(1))
            {
                Vector2 d = In.MouseDelta;
                rmbMoved += d.magnitude;
                if (rmbMoved > 4f)
                {
                    if (!Rotating)
                    {
                        Rotating = true; RotateCursorPos = lockPos;
                        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
                    }
                    yaw += d.x * 0.3f;
                    pitch = Mathf.Clamp(pitch - d.y * 0.2f, 5f, 75f);
                }
            }
            else if (rmbHeld) EndRotate();
            if (!typing)
            {
                if (Keybinds.Held(Act.CamLeft)) yaw -= 90f * dt;
                if (Keybinds.Held(Act.CamRight)) yaw += 90f * dt;
                if (Keybinds.Held(Act.ZoomIn)) distance -= 8f * dt;
                if (Keybinds.Held(Act.ZoomOut)) distance += 8f * dt;
                if (Keybinds.Held(Act.TiltUp)) pitch = Mathf.Clamp(pitch + 40f * dt, 5f, 75f);
                if (Keybinds.Held(Act.TiltDown)) pitch = Mathf.Clamp(pitch - 40f * dt, 5f, 75f);
                var look = In.PadLook;   // gamepad: pravá páčka otáčí kamerou, s drženým RT přibližuje
                if (look != Vector2.zero)
                {
                    if (In.PadZoomHeld) distance -= look.y * 10f * dt;
                    else { yaw += look.x * 120f * dt; pitch = Mathf.Clamp(pitch - look.y * 60f * dt, 5f, 75f); }
                }
            }
            if (wantDist < 0f || Mathf.Abs(distance - lastDist) > 0.001f) wantDist = distance;   // vzdálenost nastavená zvenku (kód, testy) platí
            if (!typing && (Keybinds.Held(Act.ZoomIn) || Keybinds.Held(Act.ZoomOut) || In.PadLook != Vector2.zero)) wantDist = distance;   // klávesy a páčka zoomují přímo
            if (GameUI.I == null || !GameUI.I.MouseOverUI)
                wantDist -= In.Scroll * 1.6f;
            wantDist = Mathf.Clamp(wantDist, 3f, 18f);
            distance = Mathf.Clamp(Mathf.Lerp(distance, wantDist, 1f - Mathf.Exp(-dt * 10f)), 3f, 18f);
            lastDist = distance;
            // natáčení za postavou: při pohybu (ne při otáčení myší) se kamera pomalu stočí za záda
            Vector3 tp = target.position;
            Vector3 mv = tp - lastTargetPos; mv.y = 0f; lastTargetPos = tp;
            if (SettingsUI.CameraFollow && !Rotating && !rmbHeld && dt > 0f && mv.magnitude / dt > 2f && mv.magnitude < 3f)
            {
                float want = target.eulerAngles.y;
                yaw = Mathf.LerpAngle(yaw, want, Mathf.Min(1f, dt * 1.3f));
            }

            Vector3 focus = target.position + Vector3.up * 1.5f;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pos = focus - rot * Vector3.forward * distance;
            // podzemí: kamera nesmí zajet do skály za stěnou chodby – přiblížit ji
            if (Dungeon.In(target.position) && !SoulTree.In(target.position) && Dungeon.Walkable(target.position, 0.1f))
                for (float d = distance; d > 2.5f; d -= 0.5f)
                {
                    pos = focus - rot * Vector3.forward * d;
                    if (pos.y > Dungeon.RockHeight + 1.5f || Dungeon.Walkable(pos, 0.6f)) break;
                }
            if (WorldMap.I != null)
            {
                float gh = WorldMap.HeightAt(pos.x, pos.z) + 0.6f;
                if (pos.y < gh) pos.y = gh;
            }
            // kamera nesmí skončit uvnitř domu nebo skály (to, co je mezi ní a postavou, se jen zprůhlední)
            const int camMask = ~((1 << 2) | (1 << 4) | (1 << 5));
            if (!Dungeon.In(target.position) && Physics.CheckSphere(pos, 0.3f, camMask, QueryTriggerInteraction.Ignore)
                && Physics.SphereCast(focus, 0.25f, pos - focus, out var hit, Vector3.Distance(pos, focus), camMask, QueryTriggerInteraction.Ignore)
                && !(hit.collider is CharacterController))
                pos = focus + (pos - focus).normalized * Mathf.Max(1.5f, hit.distance - 0.2f);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(focus - pos);
            Shader.SetGlobalVector(SeeId, SeeThrough ? new Vector4(focus.x, focus.y - 0.3f, focus.z, 1.7f) : Vector4.zero);
            if (shake > 0.001f)
            {
                float t = Time.time * 38f;
                transform.position += transform.rotation * new Vector3(Mathf.PerlinNoise(t, 1.3f) - 0.5f, Mathf.PerlinNoise(2.7f, t) - 0.5f, 0f) * shake * 2f;
                shake = Mathf.MoveTowards(shake, 0f, dt * (0.6f + shake * 6f));
            }
        }

        void EndRotate()
        {
            rmbHeld = false;
            if (!Rotating) return;
            Rotating = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            In.WarpMouse(lockPos);
        }

        void OnDisable() { if (Rotating) EndRotate(); }
    }
}
