using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    public enum SfxId
    {
        Swing, Hit, Crit, MobDie, MetinBreak, Coin, Pickup, LevelUp, PlayerHurt, Refine, RefineFail, Click, Skill,
        // zvuky ze souborů Resources/SFX/<snake_case>.wav (Tools/make_sfx.py)
        SkillSlash, SkillSpin, SkillDash, SkillEarth, SkillBuff, SkillHeal, SkillFire, SkillLightning, SkillPoison, SkillArrow, SkillDark, SkillStealth,
        ExpQuarter, QuestNew, QuestAccept, QuestObjective, QuestComplete,
        StepGrass, StepDirt, StepStone, Hoof, HorseNeigh,
        ChestOpen, DuelStart, DuelWin, DuelLose, PartyJoin, Teleport, WindowOpen, Equip, Potion, PlayerDie,
        Splash,   // v0.16.0: šplouchnutí při chůzi vodou
        HitFlesh, HitMetal, HitStone, StepWood, UiClick, UiClose, Banner,   // v0.18.0 (U1, U8, U9)
        Anvil,   // v0.27.1: kovář buší do kovadliny
        TreeWake,   // v0.29.0: probuzení spícího stromu
    }

    /// <summary>Zvukové efekty generované kódem (šum, tóny) – žádné externí soubory.</summary>
    public static class Sfx
    {
        static readonly Dictionary<SfxId, AudioClip> clips = new Dictionary<SfxId, AudioClip>();
        static AudioSource src;
        public static float volume = 0.6f;
        const int Rate = 22050;

        static AudioSource Src
        {
            get
            {
                if (src == null)
                {
                    var go = new GameObject("Sfx");
                    Object.DontDestroyOnLoad(go);
                    src = go.AddComponent<AudioSource>();
                    src.playOnAwake = false;
                    src.spatialBlend = 0f;
                }
                return src;
            }
        }

        /// <summary>Zvuk dovednosti podle druhu (sek, oheň, blesk, léčení…).</summary>
        public static SfxId ForSkill(SkillId s)
        {
            switch (s)
            {
                case SkillId.SwordSpin: case SkillId.RollingDagger: case SkillId.DragonSwirl: return SfxId.SkillSpin;
                case SkillId.Dash: case SkillId.Ambush: return SfxId.SkillDash;
                case SkillId.ThreeWayCut: case SkillId.FastAttack: case SkillId.SwordStrike: case SkillId.FingerStrike: return SfxId.SkillSlash;
                case SkillId.Bash: case SkillId.Stump: case SkillId.SpiritStrike: return SfxId.SkillEarth;
                case SkillId.Cure: return SfxId.SkillHeal;
                case SkillId.FlyingTalisman: case SkillId.ShootingDragon: case SkillId.DragonRoar: case SkillId.FlameStrike: case SkillId.FlameSpirit: case SkillId.FireArrow: return SfxId.SkillFire;
                case SkillId.LightningThrow: case SkillId.SummonLightning: case SkillId.LightningClaw: return SfxId.SkillLightning;
                case SkillId.PoisonCloud: case SkillId.PoisonArrow: return SfxId.SkillPoison;
                case SkillId.RepetitiveShot: case SkillId.ArrowShower: return SfxId.SkillArrow;
                case SkillId.DarkStrike: case SkillId.DarkOrb: case SkillId.DarkProtection: case SkillId.Fear: return SfxId.SkillDark;
                case SkillId.Stealth: return SfxId.SkillStealth;
            }
            return SfxId.SkillBuff;   // aury a posílení
        }

        // pár zdrojů pro zvuky s náhodnou výškou (kroky, kopyta)
        static AudioSource[] pool;
        static int poolNext;

        /// <summary>Jako Play, ale s náhodně posunutou výškou tónu (aby kroky nezněly pořád stejně).</summary>
        public static void PlayVaried(SfxId id, float vol, float pitchJitter, Vector3? at = null)
        {
            if (!Application.isPlaying) return;
            if (at.HasValue && World.I != null && World.I.local != null)
            {
                float d = Vector3.Distance(at.Value, World.I.local.transform.position);
                if (d > 30f) return;
                vol *= Mathf.Clamp01(1.2f - d / 30f);
            }
            var c = Get(id);
            if (c == null) return;
            if (pool == null)
            {
                pool = new AudioSource[6];
                for (int i = 0; i < pool.Length; i++) { pool[i] = Src.gameObject.AddComponent<AudioSource>(); pool[i].playOnAwake = false; pool[i].spatialBlend = 0f; }
            }
            var s = pool[poolNext = (poolNext + 1) % pool.Length];
            s.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            s.PlayOneShot(c, vol * volume);
        }

        static string FileName(SfxId id)
        {
            var n = id.ToString(); var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n.Length; i++) { if (i > 0 && char.IsUpper(n[i])) sb.Append('_'); sb.Append(char.ToLowerInvariant(n[i])); }
            return sb.ToString();
        }

        public static bool HasFile(SfxId id) => Get(id) != null && Get(id).name != id.ToString();

        public static void Play(SfxId id, float vol = 1f, Vector3? at = null)
        {
            if (!Application.isPlaying) return;
            if (at.HasValue && World.I != null && World.I.local != null)
            {
                float d = Vector3.Distance(at.Value, World.I.local.transform.position);
                if (d > 40f) return;
                vol *= Mathf.Clamp01(1.2f - d / 40f);
            }
            var c = Get(id);
            if (c != null) Src.PlayOneShot(c, vol * volume);
        }

        static AudioClip Get(SfxId id)
        {
            if (clips.TryGetValue(id, out var c)) return c;
            var file = Resources.Load<AudioClip>("SFX/" + FileName(id));
            if (file != null) { clips[id] = file; return file; }
            float[] d;
            var rng = new System.Random((int)id * 977 + 3);
            float Noise() => (float)(rng.NextDouble() * 2 - 1);
            switch (id)
            {
                case SfxId.Swing:
                    d = Make(0.18f, (t, k) => { float f = Mathf.Lerp(0.2f, 1f, k) * (1 - k); return Noise() * f * 0.5f * Mathf.Sin(k * Mathf.PI); });
                    Lowpass(d, 0.25f); break;
                case SfxId.Hit:
                    d = Make(0.12f, (t, k) => (Noise() * 0.7f + Mathf.Sin(t * 2 * Mathf.PI * 140f) * 0.6f) * Mathf.Exp(-k * 7f));
                    Lowpass(d, 0.4f); break;
                case SfxId.Crit:
                    d = Make(0.2f, (t, k) => (Noise() * 0.6f + Mathf.Sin(t * 2 * Mathf.PI * 220f) * 0.5f + Mathf.Sin(t * 2 * Mathf.PI * 880f) * 0.25f) * Mathf.Exp(-k * 5f));
                    break;
                case SfxId.MobDie:
                    d = Make(0.35f, (t, k) => Mathf.Sin(t * 2 * Mathf.PI * Mathf.Lerp(260f, 90f, k)) * 0.5f * (1 - k) + Noise() * 0.15f * (1 - k));
                    Lowpass(d, 0.3f); break;
                case SfxId.MetinBreak:
                    d = Make(0.9f, (t, k) => (Noise() * 0.8f + Mathf.Sin(t * 2 * Mathf.PI * 55f) * 0.6f) * Mathf.Exp(-k * 3f));
                    Lowpass(d, 0.15f); break;
                case SfxId.Coin:
                    d = Make(0.25f, (t, k) => (Mathf.Sin(t * 2 * Mathf.PI * 2100f) * 0.3f + Mathf.Sin(t * 2 * Mathf.PI * 3150f) * 0.2f) * Mathf.Exp(-k * 6f) * (k > 0.3f ? 1f : 1f));
                    break;
                case SfxId.Pickup:
                    d = Make(0.12f, (t, k) => Mathf.Sin(t * 2 * Mathf.PI * Mathf.Lerp(500f, 900f, k)) * 0.35f * (1 - k));
                    break;
                case SfxId.LevelUp:
                    d = Make(1.1f, (t, k) =>
                    {
                        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                        int n = Mathf.Min(3, (int)(k * 5f));
                        float s = 0f;
                        for (int i = 0; i <= n; i++) s += Mathf.Sin(t * 2 * Mathf.PI * notes[i]) * 0.18f;
                        return s * (1 - k);
                    });
                    break;
                case SfxId.PlayerHurt:
                    d = Make(0.15f, (t, k) => (Mathf.Sin(t * 2 * Mathf.PI * 110f) * 0.6f + Noise() * 0.3f) * Mathf.Exp(-k * 6f));
                    Lowpass(d, 0.3f); break;
                case SfxId.Refine:
                    d = Make(0.8f, (t, k) => (Mathf.Sin(t * 2 * Mathf.PI * 1318f) * 0.25f + Mathf.Sin(t * 2 * Mathf.PI * 1975f) * 0.15f) * Mathf.Exp(-k * 3f));
                    break;
                case SfxId.RefineFail:
                    d = Make(0.6f, (t, k) => (Mathf.Sin(t * 2 * Mathf.PI * Mathf.Lerp(300f, 80f, k)) * 0.4f + Noise() * 0.3f) * (1 - k));
                    Lowpass(d, 0.3f); break;
                case SfxId.Skill:
                    d = Make(0.4f, (t, k) => (Noise() * 0.4f * Mathf.Sin(k * Mathf.PI) + Mathf.Sin(t * 2 * Mathf.PI * Mathf.Lerp(200f, 600f, k)) * 0.25f) * (1 - k * 0.7f));
                    Lowpass(d, 0.35f); break;
                default:
                    d = Make(0.05f, (t, k) => Mathf.Sin(t * 2 * Mathf.PI * 1200f) * 0.3f * (1 - k));
                    break;
            }
            c = AudioClip.Create(id.ToString(), d.Length, 1, Rate, false);
            c.SetData(d, 0);
            clips[id] = c;
            return c;
        }

        static float[] Make(float seconds, System.Func<float, float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float k = i / (float)n;
                float fade = Mathf.Clamp01((n - i) / 200f) * Mathf.Clamp01(i / 30f);
                d[i] = Mathf.Clamp(f(t, k) * fade, -1f, 1f);
            }
            return d;
        }

        static void Lowpass(float[] d, float a)
        {
            float y = 0f;
            for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y * 1.6f; }
        }
    }
}
