using UnityEngine;

namespace M2
{
    /// <summary>Vlastní procedurálně složená hudba (Resources/BGM, vytvořeno skriptem compose.py) s prolínáním podle oblasti.</summary>
    public class Music : MonoBehaviour
    {
        public static Music I;
        AudioSource a, b;
        string current;
        public float volume = 0.45f;
        float fightMix;
        float checkT;

        void Awake()
        {
            I = this;
            a = gameObject.AddComponent<AudioSource>();
            b = gameObject.AddComponent<AudioSource>();
            foreach (var s in new[] { a, b }) { s.loop = true; s.playOnAwake = false; s.volume = 0f; s.spatialBlend = 0f; }
            volume = PlayerPrefs.GetFloat("music_volume", 0.45f);
        }

        public void Play(string track)
        {
            if (track == current) return;
            var clip = Resources.Load<AudioClip>("BGM/" + track);
            if (clip == null) return;
            current = track;
            var t = a; a = b; b = t; // a = nová
            a.clip = clip;
            a.volume = 0f;
            a.Play();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // v0.18.0 (U9): v boji se hudba plynule zesílí, po boji vrátí
            bool fight = World.I != null && World.I.local != null && World.I.local.InCombat;
            fightMix = Mathf.MoveTowards(fightMix, fight ? 1f : 0f, dt * (fight ? 0.8f : 0.25f));
            a.volume = Mathf.MoveTowards(a.volume, Mathf.Min(1f, volume * (1f + 0.35f * fightMix)), dt * 0.4f);
            b.volume = Mathf.MoveTowards(b.volume, 0f, dt * 0.4f);
            if (b.volume <= 0f && b.isPlaying) b.Stop();

            var w = World.I;
            if (w == null || w.local == null) return;
            var p = w.local.transform.position;
            var m = WorldMap.At(p);
            if (m != null) RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, m.fogColor, dt * 1.5f);
            // podzemí: tma, blízká mlha, světlo hlavně z pochodní
            bool under = m != null && m.IsDungeon;
            float k = Mathf.Clamp01(dt * 2f);
            if (Sky.I == null && RenderSettings.sun != null) RenderSettings.sun.intensity = Mathf.Lerp(RenderSettings.sun.intensity, under ? 0.4f : 1.25f, k);   // v0.26.0: slunce řídí Sky (G1)
            // v0.29.0: Les šepotů – přítmí pod korunami a mlha; Strom duší – tyrkysová noc s dalekým výhledem
            bool forest = m != null && m.IsForest, tree = m != null && m.IsSoulTree;
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, tree ? new Color(0.4f, 0.58f, 0.6f) : forest ? new Color(0.5f, 0.62f, 0.62f) : under ? new Color(0.34f, 0.33f, 0.42f) : new Color(0.62f, 0.7f, 0.82f), k);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, tree ? new Color(0.28f, 0.42f, 0.42f) : forest ? new Color(0.38f, 0.46f, 0.42f) : under ? new Color(0.28f, 0.26f, 0.32f) : new Color(0.5f, 0.52f, 0.48f), k);
            RenderSettings.fogStartDistance = Mathf.Lerp(RenderSettings.fogStartDistance, tree ? 45f : forest ? 28f : under ? 18f : 70f, k);
            RenderSettings.fogEndDistance = Mathf.Lerp(RenderSettings.fogEndDistance, tree ? 190f : forest ? 170f : under ? 70f : 260f, k);
            checkT -= dt;
            if (checkT > 0f) return;
            checkT = 1f;
            if (m == null) return;
            // v0.12: každá mapa má vlastní hudbu (vesnice / tábořiště a divočina); Zapečetěný chrám má zvlášť boss fight
            // v0.27.1: boss hudba až uvnitř arény (dřív už 30–45 m před ní, často za zdí nebo ještě na cestě)
            if (m.IsTemple) { Vector3 bl = Temple.W(Temple.BossLocal); Play(new Vector2(p.x - bl.x, p.z - bl.z).magnitude < Temple.ArenaRadius ? "temple_boss" : m.wildMusic); return; }
            if (m.IsSoulTree) { Play(InBossRoom(m, p) ? "forest_boss" : m.wildMusic); return; }
            if (m.IsDungeon) { if (InBossRoom(m, p)) { Play("boss_battle"); return; } }
            else if (!m.IsKaleth) { foreach (var l in m.bossLairs) if (new Vector2(p.x - l.x, p.z - l.z).magnitude < LairArena) { Play("boss_battle"); return; } }
            if (m.IsKaleth && new Vector2(p.x - Kaleth.BossWorld.x, p.z - Kaleth.BossWorld.z).magnitude < Kaleth.BossBasin - 4f) { Play("kaleth_colossus"); return; }   // v0.24.0
            if (WorldMap.InVillage(p)) { Play(m.villageMusic); return; }
            Play(m.wildMusic);
        }

        /// <summary>Poloměr doupěte bosse ve venkovní mapě (kruh menhirů a totemů má 13–14 m).</summary>
        public const float LairArena = 15f;

        /// <summary>Je hráč v síni bosse podzemí (Nevreth, doly)? Síň = oblast mapy, ve které stojí boss.</summary>
        public static bool InBossRoom(WorldMap m, Vector3 p)
        {
            if (m == null || m.bossLairs.Length == 0) return false;
            var areas = Dungeon.AreasOf(m.index);
            Vector3 bl = m.bossLairs[0] - m.origin, lp = p - m.origin;
            foreach (var a in areas)
                if (bl.x >= a.x && bl.x <= a.z && bl.z >= a.y && bl.z <= a.w)
                    return lp.x >= a.x && lp.x <= a.z && lp.z >= a.y && lp.z <= a.w;
            return false;
        }

        public void SetVolume(float v) { volume = v; PlayerPrefs.SetFloat("music_volume", v); }
    }
}
