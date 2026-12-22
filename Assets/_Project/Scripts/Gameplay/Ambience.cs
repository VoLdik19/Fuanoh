using UnityEngine;

namespace M2
{
    /// <summary>
    /// Zvuky prostředí (S5, v0.14.0): smyčky z Resources/Ambience (vytvořené skriptem Tools/make_ambience.py) se plynule
    /// míchají podle místa – venku vítr a ptáci, ve vesnici ruch, u kováře kovárna, v podzemí Nevreth a v chrámu kapání vody.
    /// </summary>
    public class Ambience : MonoBehaviour
    {
        public static Ambience I;
        static readonly string[] Names = { "wind", "birds", "village", "forge", "drip", "whisper" };
        static readonly float[] Gain = { 0.5f, 0.45f, 1f, 0.8f, 0.9f, 0.7f };   // vyrovnání hlasitosti smyček
        public const int Wind = 0, Birds = 1, Village = 2, Forge = 3, Drip = 4, Whisper = 5;
        AudioSource[] src;
        readonly float[] target = new float[6];
        float checkT;
        public static float volume = 0.5f;

        void Awake()
        {
            I = this;
            volume = PlayerPrefs.GetFloat("vol_amb", 0.5f);
            src = new AudioSource[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.loop = true; s.playOnAwake = false; s.volume = 0f; s.spatialBlend = 0f;
                s.clip = Resources.Load<AudioClip>("Ambience/" + Names[i]);
                src[i] = s;
            }
        }

        /// <summary>Test: cílová hlasitost vrstvy (0–1, bez nastavení hlasitosti).</summary>
        public float Target(int layer) => target[layer];
        public bool Loaded(int layer) => src[layer].clip != null;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            checkT -= dt;
            if (checkT <= 0f) { checkT = 0.5f; Decide(); }
            for (int i = 0; i < src.Length; i++)
            {
                var s = src[i];
                if (s.clip == null) continue;
                float want = target[i] * Gain[i] * volume;
                s.volume = Mathf.MoveTowards(s.volume, want, dt * 0.25f);
                if (s.volume > 0.001f && !s.isPlaying) { s.time = Random.Range(0f, s.clip.length * 0.9f); s.Play(); }
                else if (s.volume <= 0.001f && want <= 0f && s.isPlaying) s.Stop();
            }
        }

        void Decide()
        {
            for (int i = 0; i < target.Length; i++) target[i] = 0f;
            var w = World.I;
            if (w == null || w.local == null) return;
            var p = w.local.transform.position;
            var m = WorldMap.At(p);
            if (m == null) return;
            if (m.IsTemple) { target[Drip] = 0.55f; target[Wind] = 0.35f; return; }
            if (m.IsSoulTree) { target[Whisper] = 0.9f; target[Wind] = 0.5f; return; }
            if (m.IsForest) { bool camp = Forest.InCamp(p - m.origin); target[Whisper] = camp ? 0.35f : 0.9f; target[Birds] = camp ? 0.4f : 0.18f; target[Wind] = 0.3f; return; }
            if (m.IsDungeon) { target[Drip] = 1f; target[Wind] = 0.12f; return; }
            if (WorldMap.InVillage(p)) { target[Village] = 0.8f; target[Birds] = 0.35f; target[Wind] = 0.15f; }
            else { target[Birds] = 0.7f; target[Wind] = 0.5f; }
            if (WorldMap.NearAnyLair(p, 30f)) target[Birds] *= 0.3f;   // u bosse ptáci ztichnou
            // kovárna: čím blíž ke kováři, tím hlasitější (do 24 m)
            float forge = 0f;
            foreach (var n in w.npcs)
                if (n != null && n.kind == NpcKind.Blacksmith)
                    forge = Mathf.Max(forge, 1f - Vector3.Distance(n.transform.position, p) / 24f);
            target[Forge] = Mathf.Clamp01(forge);
            if (forge > 0f) target[Village] *= 1f - 0.5f * forge;
        }

        public static void SetVolume(float v) { volume = v; PlayerPrefs.SetFloat("vol_amb", v); }
    }
}
