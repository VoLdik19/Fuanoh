using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.16.0 (G3): vlastní animace všech 42 dovedností. Každá dovednost je řada klíčových póz v čase 0–1:
    /// kam míří pravá a levá ruka (v prostoru trupu; ruce dopočítá IK), kam ukazuje loket, kam míří čepel zbraně,
    /// náklon a otočení trupu, dřep, výpad, výskok a rozkročení. Mezi pózami se plynule přechází (SmoothStep).
    /// Pojistky proti průnikům: cíl ruky se vytlačí z trupu a hlavy, loket si najde nejbližší směr, ve kterém paže
    /// nejde skrz tělo, a zápěstí natočí zbraň mimo tělo, když by do něj navržený směr čepele vedl.
    /// Prostor trupu: x vpravo, y nahoru (0 = boky, ramena 0,55, hlava 0,86), z dopředu (hrudník končí na 0,14).
    /// </summary>
    public partial class HumanoidRig
    {
        public const int SkillKind = 200;
        static readonly Vector3 DefBlade = new Vector3(0.1f, 0.5f, 0.86f).normalized;   // zbraň v pohotovosti: vpřed a vzhůru

        class Key
        {
            public float t;
            public Vector3 hR = new Vector3(0.4f, 0.1f, 0.32f), pR = new Vector3(0.6f, -0.6f, -0.5f), blade = DefBlade;
            public bool hasL; public Vector3 hL, pL;
            public Vector3 torso;               // náklon dopředu, otočení (+ = doprava), úklon
            public float squat, lunge, lift, spread;
            public Key(float t) { this.t = t; }
            public Key R(float x, float y, float z, float px, float py, float pz) { hR = new Vector3(x, y, z); pR = new Vector3(px, py, pz); return this; }
            public Key Bd(float x, float y, float z) { blade = new Vector3(x, y, z).normalized; return this; }
            public Key L(float x, float y, float z, float px, float py, float pz) { hasL = true; hL = new Vector3(x, y, z); pL = new Vector3(px, py, pz); return this; }
            public Key T(float pitch, float yaw, float roll = 0f) { torso = new Vector3(pitch, yaw, roll); return this; }
            public Key Sq(float deg) { squat = deg; return this; }
            public Key Lu(float v) { lunge = v; return this; }
            public Key Up(float h) { lift = h; return this; }
            public Key Sp(float deg) { spread = deg; return this; }
        }

        // levá ruka v klidu (bojový postoj) – použije se, když póza levou ruku neurčuje
        static readonly Vector3 LIdle = new Vector3(-0.4f, 0.12f, 0.28f), LIdlePole = new Vector3(-0.7f, -0.5f, -0.4f);

        static Key G(float t) => new Key(t);   // výchozí póza: zbraň v pohotovosti před tělem
        // sura: meč volně u pravého boku hrotem dopředu dolů (když kouzlí levou rukou)
        static Key Side(float t) => new Key(t).R(0.46f, 0.02f, 0.1f, 0.6f, -0.2f, -0.8f).Bd(0.1f, -0.5f, 0.86f);

        static Dictionary<SkillId, Key[]> anims;

        /// <summary>Délka animace = délka dovednosti (LocalPlayer.skillDur), aby se zásah kryl s úderem i u ostatních hráčů.</summary>
        public static float SkillAnimDur(SkillId s)
        {
            switch (s)
            {
                case SkillId.ThreeWayCut: case SkillId.ShootingDragon: case SkillId.RepetitiveShot: return 0.9f;
                case SkillId.SwordSpin: case SkillId.RollingDagger: case SkillId.DragonSwirl: case SkillId.SummonLightning: case SkillId.ArrowShower: return 0.8f;
                case SkillId.DragonRoar: return 0.7f;
                case SkillId.Dash: case SkillId.Stealth: return 0.4f;
                case SkillId.FastAttack: return 0.45f;
                case SkillId.SwordAura: case SkillId.Berserk: case SkillId.PoisonCloud: case SkillId.FingerStrike: case SkillId.SwordStrike:
                case SkillId.Cure: case SkillId.DarkOrb: case SkillId.StrongBody: case SkillId.Swiftness: case SkillId.AttackUp:
                case SkillId.FeatherWalk: case SkillId.DarkProtection: return 0.5f;
                default: return 0.6f;
            }
        }

        /// <summary>Přehraje animaci dovednosti (délka v sekundách).</summary>
        public void PlaySkill(SkillId s, float duration)
        {
            Snapshot();
            base.PlayAttack(SkillKind + (int)s, duration);
        }

        public bool PlayingSkill => attackT >= 0f && attackKind >= SkillKind;
        public SkillId CurrentSkill => (SkillId)(attackKind - SkillKind);

        /// <summary>Čepel v ruce: hrot a konec u pěsti ve světě (pro stopu seku a záři). left = druhá dýka.</summary>
        public bool BladeSeg(bool left, out Vector3 tip, out Vector3 hilt)
        {
            var g = left ? gripL : gripR;
            tip = hilt = Vector3.zero;
            if (!g.has || g.t == null || g.t.parent == null || g.obj == null) return false;
            var par = g.t.parent; var lp = g.t.localPosition;
            Vector3 a = par.TransformPoint(lp + g.cur * g.a), b = par.TransformPoint(lp + g.cur * g.b);
            if (g.a.sqrMagnitude > g.b.sqrMagnitude) { tip = a; hilt = b; } else { tip = b; hilt = a; }
            return true;
        }

        static void Build()
        {
            anims = new Dictionary<SkillId, Key[]>();
            // ============================== VÁLEČNÍK (meč v pravé) ==============================
            // Trojitý sek: šikmo zprava shora doleva dolů (zásah 0,13), zpětný sek doprava (0,47), obouručně shora (0,8)
            anims[SkillId.ThreeWayCut] = new[]
            {
                G(0f),
                G(0.06f).R(0.48f, 0.9f, 0.1f, 0.8f, -0.3f, 0.5f).Bd(0.2f, 0.6f, -0.75f).L(-0.36f, 0.3f, 0.32f, -0.7f, -0.5f, 0.3f).T(0, 25),
                G(0.15f).R(0f, 0.24f, 0.56f, 0.8f, 0.4f, -0.4f).Bd(-0.75f, -0.35f, 0.55f).L(-0.42f, 0.2f, 0.24f, -0.8f, -0.4f, -0.3f).T(6, -25).Lu(0.6f),
                G(0.28f).R(0f, 0.34f, 0.54f, 0.8f, 0f, -0.6f).Bd(-0.8f, -0.1f, 0.55f).L(-0.42f, 0.2f, 0.24f, -0.8f, -0.4f, -0.3f).T(0, -30).Lu(0.4f),
                G(0.47f).R(0.62f, 0.44f, 0.36f, 0.6f, -0.6f, -0.5f).Bd(0.75f, 0f, 0.65f).L(-0.42f, 0.2f, 0.24f, -0.8f, -0.4f, -0.3f).T(0, 30).Lu(0.7f),
                G(0.62f).R(0.16f, 1.1f, 0.14f, 0.7f, -0.3f, 0.6f).Bd(0f, 0.45f, -0.9f).L(-0.02f, 1.04f, 0.18f, -0.7f, -0.3f, 0.6f).T(-8, 0).Lu(0.2f),
                G(0.8f).R(0.1f, 0.3f, 0.58f, 0.7f, -0.2f, -0.2f).Bd(0f, -0.5f, 0.87f).L(-0.04f, 0.32f, 0.52f, -0.7f, -0.2f, -0.2f).T(20, 0).Lu(1f).Sq(14),
                G(0.9f).R(0.1f, 0.3f, 0.58f, 0.7f, -0.2f, -0.2f).Bd(0f, -0.5f, 0.87f).L(-0.04f, 0.32f, 0.52f, -0.7f, -0.2f, -0.2f).T(18, 0).Lu(0.8f).Sq(12),
                G(1f),
            };
            // Otočka s mečem: přikrčení, meč vodorovně do strany, víc než jedna otočka (zásahy 0,3 a 0,75)
            {
                Key Spin(float t, float yaw) => G(t).R(0.86f, 0.46f, 0.24f, 0f, -0.6f, -0.8f).Bd(0.8f, 0f, 0.6f).L(-0.86f, 0.48f, 0.14f, 0f, -1f, -0.2f).T(6, yaw).Sq(22);
                anims[SkillId.SwordSpin] = new[] { G(0f), Spin(0.12f, 40f), Spin(0.3f, -110f), Spin(0.55f, -260f), Spin(0.8f, -400f), G(1f).T(0, -360f) };
            }
            // Záře čepele: meč svisle před obličejem, levá dlaň přejede po čepeli zdola nahoru, pak meč k nebi
            anims[SkillId.SwordAura] = new[]
            {
                G(0f),
                G(0.3f).R(0.1f, 0.42f, 0.44f, 0.8f, -0.5f, 0f).Bd(0f, 1f, 0.12f).L(0.03f, 0.6f, 0.48f, -0.8f, -0.4f, 0.3f).T(-4, -10),
                G(0.58f).R(0.1f, 0.42f, 0.44f, 0.8f, -0.5f, 0f).Bd(0f, 1f, 0.12f).L(0.03f, 0.92f, 0.5f, -0.8f, -0.4f, 0.3f).T(-6, -10),
                G(0.82f).R(0.26f, 1.08f, 0.24f, 0.8f, -0.3f, 0.2f).Bd(0.05f, 1f, 0.15f).L(-0.44f, 0.3f, 0.24f, -0.7f, -0.5f, -0.3f).T(-10, 0),
                G(1f),
            };
            // Berserk: přikrčení s pěstmi u sebe, pak výbuch – paže pokrčené nahoru do stran, hrudník ven, široký postoj
            anims[SkillId.Berserk] = new[]
            {
                G(0f),
                G(0.25f).R(0.24f, 0.28f, 0.38f, 0.8f, -0.5f, -0.2f).Bd(0.2f, 0.4f, 0.9f).L(-0.24f, 0.28f, 0.36f, -0.8f, -0.5f, -0.2f).T(16, 0).Sq(26),
                G(0.55f).R(0.64f, 0.86f, 0.06f, 1f, -0.5f, 0f).Bd(0.1f, 1f, 0.05f).L(-0.64f, 0.86f, 0.06f, -1f, -0.5f, 0f).T(-14, 0).Sq(6).Sp(12),
                G(0.85f).R(0.64f, 0.86f, 0.06f, 1f, -0.5f, 0f).Bd(0.1f, 1f, 0.05f).L(-0.64f, 0.86f, 0.06f, -1f, -0.5f, 0f).T(-12, 0).Sq(4).Sp(12),
                G(1f),
            };
            // Výpad: hluboký předklon v běhu, meč tažený vzadu u boku, při zásahu (0,5) sek zprava doleva
            anims[SkillId.Dash] = new[]
            {
                G(0f),
                G(0.18f).R(0.48f, 0.1f, -0.2f, 0.7f, -0.5f, 0.3f).Bd(0.1f, 0.15f, -1f).L(-0.32f, 0.42f, 0.34f, -0.7f, -0.5f, 0.2f).T(26, 12).Lu(0.8f),
                G(0.5f).R(0.12f, 0.46f, 0.58f, 0.8f, -0.3f, -0.4f).Bd(0.3f, 0.05f, 0.95f).L(-0.46f, 0.22f, 0.12f, -0.7f, -0.5f, -0.3f).T(20, -25).Lu(1.2f),
                G(0.75f).R(0f, 0.32f, 0.54f, 0.8f, 0.2f, -0.5f).Bd(-0.75f, -0.1f, 0.6f).L(-0.46f, 0.22f, 0.12f, -0.7f, -0.5f, -0.3f).T(14, -35).Lu(0.9f),
                G(1f),
            };
            // Úder ducha: obouruč nad hlavu, pak úder do země před sebou (0,5) – vlna jde od čepele
            anims[SkillId.SpiritStrike] = new[]
            {
                G(0f),
                G(0.35f).R(0.12f, 1.12f, 0.1f, 0.7f, -0.3f, 0.6f).Bd(0f, 0.45f, -0.9f).L(-0.04f, 1.06f, 0.14f, -0.7f, -0.3f, 0.6f).T(-12, 0),
                G(0.5f).R(0.06f, 0.1f, 0.62f, 0.7f, 0.2f, -0.3f).Bd(0f, -0.75f, 0.66f).L(-0.06f, 0.14f, 0.57f, -0.7f, 0.2f, -0.3f).T(30, 0).Sq(24).Lu(0.8f),
                G(0.78f).R(0.06f, 0.1f, 0.62f, 0.7f, 0.2f, -0.3f).Bd(0f, -0.75f, 0.66f).L(-0.06f, 0.14f, 0.57f, -0.7f, 0.2f, -0.3f).T(26, 0).Sq(20).Lu(0.7f),
                G(1f),
            };
            // Úder ramenem: trup natočený levým ramenem dopředu, levá pěst u hrudi, meč stažený dozadu, výpad
            anims[SkillId.Bash] = new[]
            {
                G(0f),
                G(0.3f).R(0.52f, 0.18f, -0.14f, 0.8f, -0.5f, 0.2f).Bd(0.1f, 0.3f, -0.95f).L(-0.22f, 0.38f, 0.34f, -0.7f, -0.5f, 0.4f).T(4, 50),
                G(0.5f).R(0.52f, 0.18f, -0.14f, 0.8f, -0.5f, 0.2f).Bd(0.1f, 0.3f, -0.95f).L(-0.2f, 0.42f, 0.36f, -0.7f, -0.5f, 0.4f).T(14, 58).Lu(1.25f),
                G(0.78f).R(0.52f, 0.18f, -0.14f, 0.8f, -0.5f, 0.2f).Bd(0.1f, 0.3f, -0.95f).L(-0.22f, 0.38f, 0.34f, -0.7f, -0.5f, 0.4f).T(10, 45).Lu(0.8f),
                G(1f),
            };
            // Dupnutí: přikrčení, výskok s mečem nad hlavou, dopad do dřepu s mečem zabodnutým do země (0,5)
            anims[SkillId.Stump] = new[]
            {
                G(0f),
                G(0.2f).R(0.4f, 0.5f, 0.3f, 0.8f, -0.5f, -0.2f).Bd(0f, 0.6f, 0.8f).L(-0.4f, 0.5f, 0.3f, -0.8f, -0.5f, -0.2f).T(12, 0).Sq(26),
                G(0.38f).R(0.18f, 1.1f, 0.14f, 0.7f, -0.3f, 0.6f).Bd(0f, 0.5f, -0.85f).L(-0.14f, 1.04f, 0.14f, -0.7f, -0.3f, 0.6f).T(-8, 0).Up(0.42f),
                G(0.5f).R(0.1f, 0.04f, 0.56f, 0.8f, 0.3f, -0.3f).Bd(0f, -1f, 0.15f).L(-0.1f, 0.06f, 0.52f, -0.8f, 0.3f, -0.3f).T(26, 0).Sq(36).Sp(10),
                G(0.8f).R(0.1f, 0.04f, 0.56f, 0.8f, 0.3f, -0.3f).Bd(0f, -1f, 0.15f).L(-0.1f, 0.06f, 0.52f, -0.8f, 0.3f, -0.3f).T(22, 0).Sq(28).Sp(10),
                G(1f),
            };
            // Silné tělo: široký postoj, obě paže pokrčené nahoru (ukázání svalů), meč svisle vzhůru
            anims[SkillId.StrongBody] = new[]
            {
                G(0f),
                G(0.35f).R(0.64f, 0.82f, 0.04f, 1f, -0.5f, 0f).Bd(0.1f, 1f, 0.05f).L(-0.64f, 0.82f, 0.04f, -1f, -0.5f, 0f).T(-8, 0).Sq(10).Sp(12),
                G(0.75f).R(0.64f, 0.84f, 0.04f, 1f, -0.5f, 0f).Bd(0.1f, 1f, 0.05f).L(-0.64f, 0.84f, 0.04f, -1f, -0.5f, 0f).T(-10, 0).Sq(12).Sp(12),
                G(1f),
            };
            // Bodnutí mečem: meč stažený k boku hrotem dopředu, pak dlouhý výpad s hrotem rovně vpřed (0,5)
            anims[SkillId.SwordStrike] = new[]
            {
                G(0f),
                G(0.3f).R(0.44f, 0.26f, -0.08f, 0.8f, -0.4f, -0.3f).Bd(0f, 0.1f, 1f).L(-0.26f, 0.45f, 0.38f, -0.7f, -0.5f, 0.2f).T(0, 25),
                G(0.5f).R(0.12f, 0.48f, 0.62f, 0.8f, -0.5f, -0.2f).Bd(-0.1f, 0.02f, 1f).L(-0.46f, 0.25f, 0.06f, -0.7f, -0.5f, -0.3f).T(6, -20).Lu(1.3f),
                G(0.72f).R(0.12f, 0.48f, 0.62f, 0.8f, -0.5f, -0.2f).Bd(-0.1f, 0.02f, 1f).L(-0.46f, 0.25f, 0.06f, -0.7f, -0.5f, -0.3f).T(5, -18).Lu(1.1f),
                G(1f),
            };

            // ============================== ŠAMAN (vějíř / zvonek v pravé) ==============================
            // Létající talisman: ruka k uchu, prudký hod dopředu (0,5), levá míří na cíl
            anims[SkillId.FlyingTalisman] = new[]
            {
                G(0f),
                G(0.3f).R(0.48f, 0.82f, -0.1f, 1f, -0.3f, -0.2f).Bd(0f, 0.8f, -0.5f).L(-0.2f, 0.56f, 0.46f, -0.8f, -0.4f, 0.3f).T(0, 30, -5),
                G(0.5f).R(0.08f, 0.64f, 0.62f, 0.8f, -0.4f, -0.3f).Bd(0f, 0.3f, 1f).L(-0.44f, 0.22f, 0.2f, -0.7f, -0.5f, -0.3f).T(5, -20).Lu(0.6f),
                G(0.75f).R(-0.02f, 0.45f, 0.52f, 0.8f, -0.3f, -0.4f).Bd(-0.2f, 0f, 1f).L(-0.44f, 0.22f, 0.2f, -0.7f, -0.5f, -0.3f).T(4, -22).Lu(0.4f),
                G(1f),
            };
            // Střílející drak: nabití – obě ruce u pravého boku, pak obě dlaně vpřed (0,45) a podržení
            anims[SkillId.ShootingDragon] = new[]
            {
                G(0f),
                G(0.3f).R(0.42f, 0.2f, 0.18f, 0.8f, -0.5f, -0.3f).Bd(0f, 0.3f, 1f).L(0.1f, 0.26f, 0.42f, -0.4f, -0.6f, 0.7f).T(0, 35).Sq(16),
                G(0.45f).R(0.1f, 0.52f, 0.62f, 0.8f, -0.5f, -0.2f).Bd(0f, 0.6f, 0.8f).L(-0.1f, 0.52f, 0.62f, -0.8f, -0.5f, -0.2f).T(5, -10).Lu(0.8f).Sq(6),
                G(0.78f).R(0.1f, 0.52f, 0.62f, 0.8f, -0.5f, -0.2f).Bd(0f, 0.6f, 0.8f).L(-0.1f, 0.52f, 0.62f, -0.8f, -0.5f, -0.2f).T(5, -10).Lu(0.7f).Sq(6),
                G(1f),
            };
            // Dračí řev: paže nahoru do V a záklon, pak předklon s pažemi vpřed dolů (rázová vlna 0,4)
            anims[SkillId.DragonRoar] = new[]
            {
                G(0f),
                G(0.25f).R(0.5f, 1.06f, 0.18f, 0.8f, -0.4f, -0.3f).Bd(0.2f, 1f, 0f).L(-0.5f, 1.06f, 0.18f, -0.8f, -0.4f, -0.3f).T(-15, 0),
                G(0.4f).R(0.6f, 0.22f, 0.44f, 0.8f, 0f, -0.6f).Bd(0.3f, -0.2f, 0.9f).L(-0.6f, 0.22f, 0.44f, -0.8f, 0f, -0.6f).T(22, 0).Sq(20).Lu(0.5f),
                G(0.72f).R(0.6f, 0.22f, 0.44f, 0.8f, 0f, -0.6f).Bd(0.3f, -0.2f, 0.9f).L(-0.6f, 0.22f, 0.44f, -0.8f, 0f, -0.6f).T(20, 0).Sq(18).Lu(0.4f),
                G(1f),
            };
            // Požehnání: dlaně k sobě před hrudí (modlitba), pak obě ruce nahoru
            anims[SkillId.Blessing] = new[]
            {
                G(0f),
                G(0.3f).R(0.06f, 0.48f, 0.34f, 0.8f, -0.6f, -0.1f).Bd(0f, 1f, 0.15f).L(-0.06f, 0.48f, 0.34f, -0.8f, -0.6f, -0.1f).T(8, 0).Sq(6),
                G(0.65f).R(0.38f, 1.1f, 0.2f, 0.8f, -0.4f, -0.2f).Bd(0.2f, 1f, 0.1f).L(-0.38f, 1.1f, 0.2f, -0.8f, -0.4f, -0.2f).T(-12, 0),
                G(0.85f).R(0.38f, 1.1f, 0.2f, 0.8f, -0.4f, -0.2f).Bd(0.2f, 1f, 0.1f).L(-0.38f, 1.1f, 0.2f, -0.8f, -0.4f, -0.2f).T(-12, 0),
                G(1f),
            };
            // Odraz: předloktí zkřížená do X před hrudí (pravé vpředu), pak rozevřít do stran jako štít
            anims[SkillId.Reflect] = new[]
            {
                G(0f),
                G(0.3f).R(-0.1f, 0.56f, 0.46f, 0.7f, -0.4f, 0.5f).Bd(-0.3f, 0.8f, 0.5f).L(0.12f, 0.5f, 0.32f, -0.6f, -0.5f, 0.6f).T(6, 0).Sq(8),
                G(0.55f).R(0.84f, 0.62f, 0.3f, 0f, -1f, -0.3f).Bd(0.5f, 0.5f, 0.7f).L(-0.84f, 0.62f, 0.3f, 0f, -1f, -0.3f).T(-8, 0),
                G(0.85f).R(0.84f, 0.62f, 0.3f, 0f, -1f, -0.3f).Bd(0.5f, 0.5f, 0.7f).L(-0.84f, 0.62f, 0.3f, 0f, -1f, -0.3f).T(-8, 0),
                G(1f),
            };
            // Bystré oko: levá dlaň stíní oči (vyhlížení), pravá s vějířem ukazuje dopředu
            anims[SkillId.DragonAid] = new[]
            {
                G(0f),
                G(0.35f).R(0.32f, 0.6f, 0.58f, 0.8f, -0.5f, -0.2f).Bd(0f, 0.3f, 1f).L(-0.06f, 0.92f, 0.22f, -0.8f, -0.2f, 0.6f).T(0, -10),
                G(0.75f).R(0.32f, 0.6f, 0.58f, 0.8f, -0.5f, -0.2f).Bd(0f, 0.3f, 1f).L(-0.06f, 0.92f, 0.22f, -0.8f, -0.2f, 0.6f).T(0, -14),
                G(1f),
            };
            // Hod blesku: jako oštěp – ruka vysoko vzadu, levá míří, krok a hod (0,5)
            anims[SkillId.LightningThrow] = new[]
            {
                G(0f),
                G(0.3f).R(0.52f, 1f, -0.2f, 1f, -0.3f, -0.2f).Bd(0f, 0.8f, -0.5f).L(-0.24f, 0.7f, 0.5f, -0.8f, -0.4f, 0.3f).T(-5, 35),
                G(0.5f).R(0.16f, 0.74f, 0.62f, 0.8f, -0.5f, -0.3f).Bd(0f, 0.3f, 1f).L(-0.46f, 0.22f, 0.12f, -0.7f, -0.5f, -0.3f).T(10, -25).Lu(1f),
                G(0.8f).R(-0.02f, 0.38f, 0.52f, 0.8f, -0.3f, -0.4f).Bd(-0.2f, -0.1f, 1f).L(-0.46f, 0.22f, 0.12f, -0.7f, -0.5f, -0.3f).T(8, -25).Lu(0.6f),
                G(1f),
            };
            // Přivolání blesku: obě paže vzhůru, dlaně se přiblíží, pak prudké stažení dolů před hruď a dřep (0,5)
            anims[SkillId.SummonLightning] = new[]
            {
                G(0f),
                G(0.3f).R(0.18f, 1.14f, 0.14f, 0.8f, -0.3f, -0.3f).Bd(0f, 1f, 0.1f).L(-0.18f, 1.14f, 0.14f, -0.8f, -0.3f, -0.3f).T(-12, 0),
                G(0.44f).R(0.1f, 1.17f, 0.16f, 0.8f, -0.3f, -0.3f).Bd(0f, 1f, 0.1f).L(-0.1f, 1.17f, 0.16f, -0.8f, -0.3f, -0.3f).T(-14, 0),
                G(0.55f).R(0.2f, 0.38f, 0.46f, 0.8f, -0.5f, -0.2f).Bd(0f, 0.6f, 0.8f).L(-0.2f, 0.38f, 0.46f, -0.8f, -0.5f, -0.2f).T(18, 0).Sq(22),
                G(0.8f).R(0.2f, 0.38f, 0.46f, 0.8f, -0.5f, -0.2f).Bd(0f, 0.6f, 0.8f).L(-0.2f, 0.38f, 0.46f, -0.8f, -0.5f, -0.2f).T(16, 0).Sq(18),
                G(1f),
            };
            // Bleskový spár: ruce zkřížené vysoko, pak drápnutí šikmo dolů do stran (0,5)
            anims[SkillId.LightningClaw] = new[]
            {
                G(0f),
                G(0.3f).R(-0.1f, 0.84f, 0.42f, 0.7f, -0.3f, 0.5f).Bd(-0.3f, 0.9f, 0.3f).L(0.1f, 0.8f, 0.3f, -0.6f, -0.3f, 0.6f).T(-6, 0),
                G(0.5f).R(0.62f, 0.14f, 0.4f, 0.8f, 0.2f, -0.5f).Bd(0.4f, -0.3f, 0.85f).L(-0.62f, 0.14f, 0.4f, -0.8f, 0.2f, -0.5f).T(15, 0).Sq(15).Lu(0.6f),
                G(0.8f).R(0.62f, 0.14f, 0.4f, 0.8f, 0.2f, -0.5f).Bd(0.4f, -0.3f, 0.85f).L(-0.62f, 0.14f, 0.4f, -0.8f, 0.2f, -0.5f).T(13, 0).Sq(12).Lu(0.5f),
                G(1f),
            };
            // Léčení: dlaně jako miska před hrudí, jemně je pozvedne a rozevře
            anims[SkillId.Cure] = new[]
            {
                G(0f),
                G(0.35f).R(0.08f, 0.36f, 0.4f, 0.8f, -0.6f, -0.1f).Bd(0f, 1f, 0.35f).L(-0.08f, 0.36f, 0.4f, -0.8f, -0.6f, -0.1f).T(10, 0).Sq(10),
                G(0.72f).R(0.32f, 0.78f, 0.48f, 0.8f, -0.5f, -0.2f).Bd(0.2f, 1f, 0.3f).L(-0.32f, 0.78f, 0.48f, -0.8f, -0.5f, -0.2f).T(-6, 0),
                G(1f),
            };
            // Rychlost: dřep, odraz a dva lehké poskoky s pohybem paží jako při běhu
            anims[SkillId.Swiftness] = new[]
            {
                G(0f),
                G(0.18f).R(0.4f, 0.36f, 0.32f, 0.8f, -0.5f, -0.3f).L(-0.44f, 0.04f, -0.12f, -0.7f, -0.3f, -0.6f).Sq(16),
                G(0.38f).R(0.44f, 0.04f, -0.12f, 0.7f, -0.3f, -0.6f).L(-0.4f, 0.36f, 0.32f, -0.8f, -0.5f, -0.3f).T(6, 0).Up(0.22f),
                G(0.58f).R(0.4f, 0.36f, 0.32f, 0.8f, -0.5f, -0.3f).L(-0.44f, 0.04f, -0.12f, -0.7f, -0.3f, -0.6f).Sq(10),
                G(0.78f).R(0.44f, 0.04f, -0.12f, 0.7f, -0.3f, -0.6f).L(-0.4f, 0.36f, 0.32f, -0.8f, -0.5f, -0.3f).T(4, 0).Up(0.14f),
                G(1f),
            };
            // Útok nahoru: přikrčení a vítězně vztyčená paže se zbraní, levá pěst u boku
            anims[SkillId.AttackUp] = new[]
            {
                G(0f),
                G(0.22f).R(0.38f, 0.36f, 0.32f, 0.8f, -0.5f, -0.3f).Sq(12),
                G(0.5f).R(0.4f, 1.16f, 0.18f, 0.8f, -0.3f, -0.3f).Bd(0f, 1f, 0.05f).L(-0.38f, 0.12f, 0.2f, -0.8f, -0.3f, -0.4f).T(-8, 0, 5),
                G(0.82f).R(0.4f, 1.16f, 0.18f, 0.8f, -0.3f, -0.3f).Bd(0f, 1f, 0.05f).L(-0.38f, 0.12f, 0.2f, -0.8f, -0.3f, -0.4f).T(-8, 0, 5),
                G(1f),
            };

            // ============================== NINJA (dýky / luk) ==============================
            // Přepadení: hluboký dřep, výskok s dýkou nad hlavou, bod shora dolů při dopadu (0,55)
            anims[SkillId.Ambush] = new[]
            {
                G(0f),
                G(0.25f).R(0.38f, 0.38f, 0.2f, 0.8f, -0.5f, -0.3f).Bd(0f, 0.3f, 1f).L(-0.32f, 0.22f, 0.38f, -0.7f, -0.5f, 0.2f).T(26, 0).Sq(40),
                G(0.45f).R(0.24f, 1.06f, 0.2f, 0.8f, -0.3f, 0.5f).Bd(0f, -0.3f, 0.95f).L(-0.48f, 0.7f, 0.2f, -0.9f, -0.4f, 0f).T(2, 0).Up(0.42f),
                G(0.57f).R(0.1f, 0.24f, 0.58f, 0.8f, 0.3f, -0.3f).Bd(0f, -0.85f, 0.5f).L(-0.48f, 0.4f, 0.22f, -0.9f, -0.4f, 0f).T(28, 0).Sq(30).Lu(1f),
                G(0.82f).R(0.1f, 0.24f, 0.58f, 0.8f, 0.3f, -0.3f).Bd(0f, -0.85f, 0.5f).L(-0.48f, 0.4f, 0.22f, -0.9f, -0.4f, 0f).T(24, 0).Sq(24).Lu(0.8f),
                G(1f),
            };
            // Rychlý útok: běh v předklonu s rukama nataženýma dozadu, na konci sek zprava doleva (0,6)
            anims[SkillId.FastAttack] = new[]
            {
                G(0f),
                G(0.15f).R(0.42f, 0.14f, -0.5f, 0.8f, -0.6f, 0f).Bd(0.1f, 0.2f, -1f).L(-0.42f, 0.14f, -0.5f, -0.8f, -0.6f, 0f).T(30, 0).Lu(1f),
                G(0.45f).R(0.42f, 0.14f, -0.5f, 0.8f, -0.6f, 0f).Bd(0.1f, 0.2f, -1f).L(-0.42f, 0.14f, -0.5f, -0.8f, -0.6f, 0f).T(30, 0).Lu(1f),
                G(0.52f).R(0.6f, 0.5f, 0.32f, 0.8f, -0.5f, -0.3f).Bd(0.6f, 0f, 0.8f).L(-0.42f, 0.3f, 0.14f, -0.7f, -0.5f, -0.3f).T(18, 30).Lu(1f),
                G(0.62f).R(0f, 0.42f, 0.52f, 0.8f, 0.1f, -0.5f).Bd(-0.7f, 0f, 0.7f).L(-0.42f, 0.3f, 0.14f, -0.7f, -0.5f, -0.3f).T(15, -30).Lu(1f),
                G(0.85f).R(0f, 0.42f, 0.52f, 0.8f, 0.1f, -0.5f).Bd(-0.7f, 0f, 0.7f).L(-0.42f, 0.3f, 0.14f, -0.7f, -0.5f, -0.3f).T(12, -28).Lu(0.7f),
                G(1f),
            };
            // Valivá dýka: hluboko přikrčená dvojitá otočka s rozpaženýma rukama (zásahy 0,3 a 0,75)
            {
                Key Spin(float t, float yaw) => G(t).R(0.84f, 0.36f, 0.22f, 0f, -0.6f, -0.8f).Bd(0.8f, 0f, 0.6f).L(-0.84f, 0.38f, 0.14f, 0f, -1f, -0.2f).T(14, yaw).Sq(32);
                anims[SkillId.RollingDagger] = new[] { G(0f), Spin(0.14f, 30f), Spin(0.32f, -170f), Spin(0.5f, -360f), Spin(0.7f, -540f), Spin(0.88f, -720f), G(1f).T(0, -720f) };
            }
            // Kamufláž: přikrčení, předloktí zkřížená před obličejem (skrytí)
            anims[SkillId.Stealth] = new[]
            {
                G(0f),
                G(0.5f).R(-0.08f, 0.76f, 0.44f, 0.7f, -0.3f, 0.5f).Bd(0.1f, 1f, 0.2f).L(0.08f, 0.7f, 0.32f, -0.6f, -0.4f, 0.6f).T(24, 0).Sq(42),
                G(0.85f).R(-0.08f, 0.76f, 0.44f, 0.7f, -0.3f, 0.5f).Bd(0.1f, 1f, 0.2f).L(0.08f, 0.7f, 0.32f, -0.6f, -0.4f, 0.6f).T(20, 0).Sq(36),
                G(1f),
            };
            // Jedový oblak: levá ruka se napřáhne zespodu dozadu a hodí lahvičku obloukem dopředu
            anims[SkillId.PoisonCloud] = new[]
            {
                G(0f),
                G(0.3f).L(-0.46f, -0.02f, -0.22f, -0.6f, -0.2f, -0.6f).T(0, -20).Sq(8),
                G(0.6f).L(-0.16f, 0.58f, 0.6f, -0.8f, -0.4f, 0.3f).T(5, 15).Lu(0.7f),
                G(0.85f).L(-0.18f, 0.52f, 0.54f, -0.8f, -0.4f, 0.3f).T(4, 12).Lu(0.5f),
                G(1f),
            };
            // Lehký krok: přikrčení a vysoký lehký skok s rozpaženýma rukama
            anims[SkillId.FeatherWalk] = new[]
            {
                G(0f),
                G(0.2f).R(0.66f, 0.16f, 0.12f, 0.6f, -1f, -0.2f).L(-0.66f, 0.16f, 0.12f, -0.6f, -1f, -0.2f).Sq(16),
                G(0.45f).R(0.84f, 0.5f, 0.12f, 0f, -1f, -0.3f).L(-0.84f, 0.5f, 0.12f, 0f, -1f, -0.3f).T(-4, 0).Up(0.3f),
                G(0.68f).R(0.66f, 0.16f, 0.12f, 0.6f, -1f, -0.2f).L(-0.66f, 0.16f, 0.12f, -0.6f, -1f, -0.2f).Sq(14),
                G(1f),
            };

            // ============================== SURA (meč v pravé, magie levou) ==============================
            // Prstový úder: levá ruka se dvěma prsty z hrudi rovně vpřed (0,5), meč u boku
            anims[SkillId.FingerStrike] = new[]
            {
                G(0f),
                Side(0.3f).L(-0.14f, 0.6f, 0.28f, -0.7f, -0.5f, 0.4f).T(0, 20),
                Side(0.5f).L(-0.12f, 0.66f, 0.64f, -0.8f, -0.3f, -0.2f).T(5, -25).Lu(0.9f),
                Side(0.8f).L(-0.12f, 0.66f, 0.64f, -0.8f, -0.3f, -0.2f).T(4, -22).Lu(0.7f),
                G(1f),
            };
            // Dračí vír: meč vysoko nad hlavou hrotem vpřed, dvojitá otočka (zásahy 0,3 a 0,75)
            {
                Key Spin(float t, float yaw) => G(t).R(0.3f, 1.12f, 0.14f, 0.9f, 0f, 0.3f).Bd(-0.2f, 0.15f, 1f).L(-0.86f, 0.5f, 0.1f, 0f, -1f, -0.2f).T(-4, yaw);
                anims[SkillId.DragonSwirl] = new[] { G(0f), Spin(0.14f, 30f), Spin(0.32f, -170f), Spin(0.5f, -360f), Spin(0.7f, -540f), Spin(0.88f, -720f), G(1f).T(0, -720f) };
            }
            // Pijavá čepel: meč vodorovně před hrudí (hrot doleva), levá dlaň přejede od záštity ke hrotu, pak meč vzhůru
            anims[SkillId.EnchantedBlade] = new[]
            {
                G(0f),
                G(0.3f).R(0.32f, 0.44f, 0.46f, 0.8f, -0.5f, -0.2f).Bd(-1f, 0f, 0.05f).L(0.18f, 0.53f, 0.47f, -0.8f, -0.4f, 0.3f).T(0, -8),
                G(0.68f).R(0.32f, 0.44f, 0.46f, 0.8f, -0.5f, -0.2f).Bd(-1f, 0f, 0.05f).L(-0.36f, 0.53f, 0.5f, -0.8f, -0.4f, 0.3f).T(0, -8),
                G(0.86f).R(0.38f, 0.94f, 0.32f, 0.8f, -0.4f, -0.2f).Bd(0.05f, 1f, 0.15f).L(-0.44f, 0.26f, 0.2f, -0.7f, -0.5f, -0.3f).T(-6, 0),
                G(1f),
            };
            // Strach: výhrůžný předklon, paže široce do stran, meč odtažený stranou
            anims[SkillId.Fear] = new[]
            {
                G(0f),
                G(0.35f).R(0.86f, 0.6f, 0.3f, 0f, -1f, -0.4f).Bd(0.6f, 0.2f, 0.75f).L(-0.86f, 0.64f, 0.34f, 0f, -1f, -0.3f).T(15, 0).Sq(15).Sp(8),
                G(0.8f).R(0.86f, 0.6f, 0.3f, 0f, -1f, -0.4f).Bd(0.6f, 0.2f, 0.75f).L(-0.86f, 0.64f, 0.34f, 0f, -1f, -0.3f).T(17, 0).Sq(15).Sp(8),
                G(1f),
            };
            // Runový krunýř: pěsti zkřížené před hrudí, pak paže dolů do stran a široký postoj
            anims[SkillId.EnchantedArmor] = new[]
            {
                G(0f),
                G(0.3f).R(-0.1f, 0.46f, 0.44f, 0.7f, -0.4f, 0.5f).Bd(-0.4f, 0.8f, 0.4f).L(0.1f, 0.5f, 0.32f, -0.6f, -0.5f, 0.6f).T(8, 0).Sq(8),
                G(0.6f).R(0.8f, 0.3f, 0.2f, 0f, -1f, -0.4f).Bd(0.6f, -0.6f, 0.5f).L(-0.8f, 0.3f, 0.2f, 0f, -1f, -0.4f).T(-10, 0).Sp(10),
                G(0.85f).R(0.8f, 0.3f, 0.2f, 0f, -1f, -0.4f).Bd(0.6f, -0.6f, 0.5f).L(-0.8f, 0.3f, 0.2f, 0f, -1f, -0.4f).T(-10, 0).Sp(10),
                G(1f),
            };
            // Temný úder: levá ruka se stáhne k uchu, pak dlaní vpřed (0,5)
            anims[SkillId.DarkStrike] = new[]
            {
                G(0f),
                Side(0.3f).L(-0.38f, 0.82f, -0.02f, -0.9f, -0.3f, -0.2f).T(0, -30),
                Side(0.5f).L(-0.06f, 0.6f, 0.64f, -0.8f, -0.3f, -0.2f).T(5, 25).Lu(0.9f),
                Side(0.8f).L(-0.06f, 0.6f, 0.64f, -0.8f, -0.3f, -0.2f).T(4, 22).Lu(0.7f),
                G(1f),
            };
            // Ohnivý úder: meč nápřahem přes pravé rameno, levá ruka vpředu pro rovnováhu, pak obouruč šikmo dolů doleva a poklek (0,5)
            anims[SkillId.FlameStrike] = new[]
            {
                G(0f),
                G(0.3f).R(0.46f, 1.04f, 0.04f, 1f, -0.3f, 0.3f).Bd(-0.2f, 0.3f, -0.95f).L(-0.4f, 0.62f, 0.42f, -0.8f, -0.4f, 0.3f).T(-6, 20),
                G(0.5f).R(-0.08f, 0.14f, 0.58f, 0.8f, 0.3f, -0.3f).Bd(-0.4f, -0.6f, 0.7f).L(-0.18f, 0.18f, 0.54f, -0.8f, 0.3f, -0.3f).T(24, -25).Sq(30).Lu(1f),
                G(0.8f).R(-0.08f, 0.14f, 0.58f, 0.8f, 0.3f, -0.3f).Bd(-0.4f, -0.6f, 0.7f).L(-0.18f, 0.18f, 0.54f, -0.8f, 0.3f, -0.3f).T(20, -22).Sq(26).Lu(0.8f),
                G(1f),
            };
            // Ohnivý duch: levá dlaň opíše oblouk nad hlavou a vyvolá ducha, meč u boku
            anims[SkillId.FlameSpirit] = new[]
            {
                G(0f),
                Side(0.25f).L(-0.3f, 0.7f, 0.46f, -0.8f, -0.4f, 0.3f).T(-4, 10),
                Side(0.45f).L(-0.1f, 1.08f, 0.4f, -0.8f, -0.4f, 0.3f).T(-8, 10),
                Side(0.65f).L(-0.46f, 1.08f, 0.2f, -0.9f, -0.3f, 0f).T(-8, 5),
                Side(0.85f).L(-0.3f, 0.9f, 0.42f, -0.8f, -0.4f, 0.3f).T(-5, 5),
                G(1f),
            };
            // Temná ochrana: levé předloktí vodorovně před obličejem (štít), meč hrotem dolů u boku, přikrčení
            anims[SkillId.DarkProtection] = new[]
            {
                G(0f),
                G(0.35f).R(0.44f, 0f, 0.16f, 0.6f, -0.2f, -0.8f).Bd(0f, -1f, 0.15f).L(0.04f, 0.74f, 0.4f, -0.6f, -0.2f, 0.7f).T(8, 0).Sq(16),
                G(0.8f).R(0.44f, 0f, 0.16f, 0.6f, -0.2f, -0.8f).Bd(0f, -1f, 0.15f).L(0.04f, 0.74f, 0.4f, -0.6f, -0.2f, 0.7f).T(8, 0).Sq(16),
                G(1f),
            };
            // Temná koule: levá ruka krouží před hrudí (sbírá temnotu) a pak kouli vystřelí vpřed (0,45)
            anims[SkillId.DarkOrb] = new[]
            {
                G(0f),
                Side(0.15f).L(-0.28f, 0.44f, 0.36f, -0.7f, -0.5f, 0.3f).T(4, -10),
                Side(0.3f).L(-0.04f, 0.62f, 0.4f, -0.7f, -0.5f, 0.4f).T(4, -10).Sq(10),
                Side(0.45f).L(-0.12f, 0.56f, 0.64f, -0.8f, -0.3f, -0.2f).T(6, 20).Lu(0.9f),
                Side(0.8f).L(-0.12f, 0.56f, 0.64f, -0.8f, -0.3f, -0.2f).T(5, 18).Lu(0.7f),
                G(1f),
            };
        }

        // lukostřelecké dovednosti: (výstřely v čase, náklon míření nahoru, poklek)
        static bool BowSkill(SkillId s, out float[] releases, out float aim, out float kneel)
        {
            releases = null; aim = 0f; kneel = 0f;
            switch (s)
            {
                case SkillId.RepetitiveShot: releases = new[] { 0.2f, 0.5f, 0.8f }; return true;
                case SkillId.ArrowShower: releases = new[] { 0.5f }; aim = 48f; return true;
                case SkillId.FireArrow: releases = new[] { 0.5f }; aim = 4f; return true;
                case SkillId.PoisonArrow: releases = new[] { 0.5f }; aim = -4f; kneel = 1f; return true;
            }
            return false;
        }

        Vector3 bladeTarget = DefBlade;
        bool bladeSet;

        /// <summary>Póza dovednosti v čase t (0–1). Výstup ve stejných proměnných jako běžné údery v Animate.</summary>
        float skillSpinYaw;

        void SkillPose(float t, ref Quaternion armLRot, ref Quaternion armRRot, ref float elL, ref float elR, ref Quaternion torsoRot,
                       ref float lunge, ref float bob, ref float legLX, ref float legRX, ref float kneeLX, ref float kneeRX, ref float legLZ, ref float legRZ)
        {
            if (!clipInit) InitClip();
            bladeSet = false;
            var s = (SkillId)(attackKind - SkillKind);
            if (BowSkill(s, out var rel, out float aim, out float kneel)) { BowSkillPose(t, rel, aim, kneel, ref armLRot, ref armRRot, ref elL, ref elR, ref torsoRot, ref bob, ref legLX, ref legRX, ref kneeLX, ref kneeRX); return; }
            if (anims == null) Build();
            if (!anims.TryGetValue(s, out var keys)) return;
            int i = 0;
            while (i < keys.Length - 2 && t > keys[i + 1].t) i++;
            var a = keys[i]; var b = keys[i + 1];
            float u = Mathf.Clamp01((t - a.t) / Mathf.Max(0.0001f, b.t - a.t));
            bool spin = s == SkillId.SwordSpin || s == SkillId.RollingDagger || s == SkillId.DragonSwirl;
            if (!spin || i == 0 || i == keys.Length - 2) u = Mathf.SmoothStep(0f, 1f, u);   // otočky lineárně, jinak by se točení na každé póze zastavilo

            Vector3 torsoE = Vector3.Lerp(a.torso, b.torso, u);
            if (spin) { skillSpinYaw = torsoE.y; torsoE.y = 0f; }   // otočku převezme celé tělo (Rigs.Animate)
            torsoRot = Quaternion.Euler(torsoE.x, torsoE.y, torsoE.z);
            // pravá ruka (zbraň)
            SafeSolve(armR.localPosition, ArmLen(elbowR), ForeLen(weaponHolder), Vector3.Lerp(a.hR, b.hR, u), Vector3.Lerp(a.pR, b.pR, u), out armRRot, out elR);
            bladeTarget = Vector3.Slerp(a.blade, b.blade, u); bladeSet = true;
            // levá ruka: když ji póza neurčuje, drží bojový postoj
            Vector3 hLa = a.hasL ? a.hL : LIdle, hLb = b.hasL ? b.hL : LIdle;
            Vector3 pLa = a.hasL ? a.pL : LIdlePole, pLb = b.hasL ? b.pL : LIdlePole;
            SafeSolve(armL.localPosition, ArmLen(elbowL), ForeLen(handL), Vector3.Lerp(hLa, hLb, u), Vector3.Lerp(pLa, pLb, u), out armLRot, out elL);
            // nohy: dřep (chodidla zůstanou pod boky), výskok s pokrčenými koleny, rozkročení
            float sq = Mathf.Lerp(a.squat, b.squat, u), up = Mathf.Lerp(a.lift, b.lift, u), sp = Mathf.Lerp(a.spread, b.spread, u);
            lunge = Mathf.Max(lunge, Mathf.Lerp(a.lunge, b.lunge, u));
            Squat(sq, ref bob, ref legLX, ref legRX, ref kneeLX, ref kneeRX);
            if (up > 0f)
            {
                bob += up;
                legLX -= up * 70f; legRX -= up * 55f;   // ve vzduchu kolena k hrudi
                kneeLX += up * 150f; kneeRX += up * 130f;
            }
            if (sp > 0f)
            {
                legLZ = -sp; legRZ = sp;
                bob -= LegLen() * (1f - Mathf.Cos(sp * Mathf.Deg2Rad));
            }
        }

        float LegLen() => (kneeL != null ? kneeL.localPosition.magnitude : 0.4f) * 2f;

        void Squat(float deg, ref float bob, ref float legLX, ref float legRX, ref float kneeLX, ref float kneeRX)
        {
            if (deg <= 0f) return;
            legLX -= deg; legRX -= deg;
            kneeLX += deg * 2f; kneeRX += deg * 2f;
            bob -= LegLen() * (1f - Mathf.Cos(deg * Mathf.Deg2Rad));
        }

        /// <summary>Luk: zvednutí, natažení k bradě, výstřel v časech rel (víc výstřelů = znovu natáhne bez spuštění luku),
        /// míření nahoru o aim stupňů, případně poklek.</summary>
        void BowSkillPose(float t, float[] rel, float aim, float kneel, ref Quaternion armLRot, ref Quaternion armRRot, ref float elL, ref float elR,
                          ref Quaternion torsoRot, ref float bob, ref float legLX, ref float legRX, ref float kneeLX, ref float kneeRX)
        {
            float raise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.14f));
            float back = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Mathf.Max(0.86f, rel[rel.Length - 1] + 0.1f)) / 0.14f));
            float w = raise * (1f - back);
            bowAimW = w; bowAimPitch = aim * w;
            // pravá ruka: u tětivy → natažení k bradě → výstřel (odskok dozadu) → zpět k tětivě pro další šíp
            int ph = 0; float pu = 0f;   // 0 = tětiva, 1 = natahuje, 2 = odskok, 3 = vrací se k tětivě
            float start = 0.1f;
            for (int i = 0; i < rel.Length; i++)
            {
                float r = rel[i];
                if (t < start) { ph = i == 0 ? 0 : 3; pu = i == 0 ? 0f : Mathf.Clamp01((t - (rel[i - 1] + 0.04f)) / Mathf.Max(0.02f, start - rel[i - 1] - 0.04f)); break; }
                if (t < r) { ph = 1; pu = Mathf.SmoothStep(0f, 1f, (t - start) / Mathf.Max(0.02f, r - start)); break; }
                ph = 2; pu = Mathf.Clamp01((t - r) / 0.04f);
                start = r + 0.1f;
            }
            float draw = ph == 1 ? pu : ph == 2 ? 1f : 0f;
            const float yaw = 40f;   // bokem k cíli, levé rameno vpředu
            torsoRot = Quaternion.Euler(-3f * draw * w - aim * 0.25f * w, yaw * w, 0);
            var inv = Quaternion.Inverse(Quaternion.Euler(0, yaw * w, 0));   // cíle rukou podle toho, jak je trup zrovna natočený
            var aimRot = Quaternion.Euler(-aim * 0.75f * w, 0, 0);   // zbytek náklonu dělá trup
            if (!clipInit) InitClip();
            Vector3 sh = new Vector3(0f, clipShoulderY, 0f);   // původní postavy 0,55
            Vector3 Aim(Vector3 p) => sh + aimRot * (p - sh);
            // kratší paže (nové modely): luk blíž k tělu, ať na něj ruka dosáhne a druhá ruka nejde přes hrudník
            float reach = Mathf.Clamp((ArmLen(elbowL) + ForeLen(handL)) / 0.61f, 0.6f, 1f);
            Vector3 bowHand = Aim(new Vector3(0.0f, clipShoulderY + 0.09f, 0.82f * reach));
            Vector3 atString = bowHand + aimRot * new Vector3(0.16f, -0.02f, -0.4f * reach);   // šíp založený, tětiva lehce napnutá (ruka blíž k pravému rameni)
            Vector3 anchor = new Vector3(0.06f, clipNeckY - 0.04f, 0.14f + (headR - 0.13f) * 1.3f);   // tětiva u brady (míření nahoru dělá luková ruka a záklon)
            Vector3 follow = anchor + new Vector3(0.14f, 0.02f, -0.12f);
            Vector3 handR = ph == 0 ? atString : ph == 1 ? Vector3.Lerp(atString, anchor, pu) : ph == 2 ? Vector3.Lerp(anchor, follow, pu) : Vector3.Lerp(follow, atString, Mathf.SmoothStep(0f, 1f, pu));
            var guardR = new Key(0f);
            SafeSolve(armL.localPosition, ArmLen(elbowL), ForeLen(handL), Vector3.Lerp(LIdle, inv * bowHand, w), Vector3.Lerp(LIdlePole, inv * new Vector3(-1f, -0.3f, 0f), w), out armLRot, out elL);
            SafeSolve(armR.localPosition, ArmLen(elbowR), ForeLen(weaponHolder), Vector3.Lerp(guardR.hR, inv * handR, w), Vector3.Lerp(guardR.pR, inv * new Vector3(1f, 0.15f, -0.7f), w), out armRRot, out elR);
            legLX += -10f * w; legRX += 12f * w; kneeLX += 8f * w; kneeRX += 10f * w;
            if (kneel > 0f)
            {
                // poklek na pravé koleno: levé stehno vodorovně a holeň svisle, pravé koleno na zemi
                float k = kneel * w;
                legLX -= 75f * k; kneeLX += 73f * k;
                legRX -= 12f * k; kneeRX += 85f * k;
                bob -= 0.42f * k;
            }
        }

        // ---------------------------------------------------------------- bezpečná IK paže
        const float LimbR = 0.05f;   // poloměr paže a ruky

        /// <summary>IK paže s pojistkami: cíl ruky se vytlačí z trupu a hlavy; když by paže šla skrz tělo,
        /// zkusí se loket natočit kolem osy rameno–ruka (nejmenší změna, která tělo mine).</summary>
        void SafeSolve(Vector3 shoulder, float l1, float l2, Vector3 target, Vector3 pole, out Quaternion upper, out float elbowDeg)
        {
            target = PushOut(target);
            Vector3 axis = target - shoulder;
            SolveArmE(shoulder, l1, l2, target, pole, out upper, out elbowDeg, out var e, out var h);
            float d0 = ArmDepth(shoulder, e, h);
            if (d0 <= 0f || axis.sqrMagnitude < 1e-6f) return;
            float bestD = d0;
            Vector3 bestPole = pole;
            for (int step = 1; step <= 8; step++)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    var p = Quaternion.AngleAxis(sg * step * 20f, axis) * pole;
                    SolveArmE(shoulder, l1, l2, target, p, out var q, out var el, out var e2, out var h2);
                    float d = ArmDepth(shoulder, e2, h2);
                    if (d < bestD) { bestD = d; bestPole = p; upper = q; elbowDeg = el; if (d <= 0f) return; }
                }
            // ani jiný loket nepomůže (natažená paže těsně kolem hrudníku): ruka se posune kousek od těla
            Vector3 outDir = new Vector3(Mathf.Sign(shoulder.x) * 0.5f, 0f, target.z >= torsoBox.center.z ? 1f : -1f).normalized;
            for (int step = 1; step <= 16; step++)
            {
                // ruka o kus dál od těla (až 40 cm); v každém kroku se znovu zkusí i natočení lokte (v0.22.0: užší ramena nových modelů)
                var tg = target + outDir * (step * 0.025f);
                var ax2 = tg - shoulder;
                for (int ps = 0; ps <= 8; ps++)
                    for (int sg = -1; sg <= 1; sg += 2)
                    {
                        if (ps == 0 && sg > 0) continue;
                        var p = ps == 0 ? bestPole : Quaternion.AngleAxis(sg * ps * 20f, ax2) * bestPole;
                        SolveArmE(shoulder, l1, l2, tg, p, out var q, out var el, out var e2, out var h2);
                        float d = ArmDepth(shoulder, e2, h2);
                        if (d < bestD) { bestD = d; upper = q; elbowDeg = el; if (d <= 0f) return; }
                    }
            }
        }

        /// <summary>v0.25.2: IK paže pro nářadí (ToolPose). Cíl ruky a směr lokte v prostoru rodiče paže (trup); paže neprojde tělem.</summary>
        /// <summary>Dosah paže (rameno → ruka) a poloha ramene v prostoru trupu.</summary>
        public float ArmReach(bool left, out Vector3 shoulder)
        {
            shoulder = left ? armL.localPosition : armR.localPosition;
            return left ? ArmLen(elbowL) + ForeLen(handL) : ArmLen(elbowR) + ForeLen(weaponHolder);
        }

        public void ArmIK(bool left, Vector3 target, Vector3 pole, out Quaternion upper, out float elbowDeg)
        {
            if (!clipInit) InitClip();
            if (left) SafeSolve(armL.localPosition, ArmLen(elbowL), ForeLen(handL), target, pole, out upper, out elbowDeg);
            else SafeSolve(armR.localPosition, ArmLen(elbowR), ForeLen(weaponHolder), target, pole, out upper, out elbowDeg);
        }

        /// <summary>Vytlačí bod z těla (trup + hlava) po nejkratší cestě ven, s rezervou na tloušťku ruky.</summary>
        Vector3 PushOut(Vector3 p)
        {
            const float m = LimbR + 0.02f;
            for (int it = 0; it < 3; it++)
            {
                float d = DepthLocal(p, m);
                if (d <= 0f) break;
                const float h = 0.005f;
                var g = new Vector3(DepthLocal(p + new Vector3(h, 0, 0), m) - DepthLocal(p - new Vector3(h, 0, 0), m),
                                    DepthLocal(p + new Vector3(0, h, 0), m) - DepthLocal(p - new Vector3(0, h, 0), m),
                                    DepthLocal(p + new Vector3(0, 0, h), m) - DepthLocal(p - new Vector3(0, 0, h), m));
                if (g.sqrMagnitude < 1e-10f) g = -Vector3.forward;
                p -= g.normalized * (d + 0.002f);
            }
            return p;
        }

        const float ChestRound = 0.09f;   // hrudník má zaoblené hrany (ramena a boky), ne ostré rohy krabice

        /// <summary>Hloubka koule (bod + poloměr) v těle: zaoblený kvádr trupu a koule hlavy (m, ≤ 0 = mimo).</summary>
        float DepthLocal(Vector3 p, float radius)
        {
            Vector3 d = p - torsoBox.center, e = torsoBox.extents;
            float qx = Mathf.Abs(d.x) - (e.x - ChestRound), qz = Mathf.Abs(d.z) - (e.z - ChestRound), qy = Mathf.Abs(d.y) - e.y;
            float dxz = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qz, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qz), 0f) - ChestRound;
            float sdf = new Vector2(Mathf.Max(dxz, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(dxz, qy), 0f);
            float h = headR + radius - (p - headC).magnitude;
            return Mathf.Max(radius - sdf, h);
        }

        float ArmDepth(Vector3 s, Vector3 e, Vector3 h)
        {
            float worst = -1f;
            for (int i = 2; i <= 5; i++) worst = Mathf.Max(worst, DepthLocal(Vector3.Lerp(s, e, i / 5f), LimbR));   // u ramene paže k tělu patří
            for (int i = 1; i <= 5; i++) worst = Mathf.Max(worst, DepthLocal(Vector3.Lerp(e, h, i / 5f), LimbR));
            return worst;
        }

        /// <summary>Stejná IK jako SolveArm, navíc vrátí polohu lokte a ruky (v prostoru trupu).</summary>
        static void SolveArmE(Vector3 shoulder, float l1, float l2, Vector3 target, Vector3 pole, out Quaternion upper, out float elbowDeg, out Vector3 e, out Vector3 hand)
        {
            Vector3 d = target - shoulder;
            float dist = Mathf.Clamp(d.magnitude, 0.05f, l1 + l2 - 0.002f);
            Vector3 dir = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
            float a = Mathf.Acos(Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f));
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();
            Vector3 u = dir * Mathf.Cos(a) + bend * Mathf.Sin(a);
            e = shoulder + u * l1;
            hand = shoulder + dir * dist;
            Vector3 f = (hand - e).normalized;
            Vector3 z = Vector3.ProjectOnPlane(f, u);
            if (z.sqrMagnitude < 1e-6f) z = Vector3.ProjectOnPlane(-bend, u);
            if (z.sqrMagnitude < 1e-6f) z = Vector3.ProjectOnPlane(Vector3.forward, u);
            upper = Quaternion.LookRotation(z.normalized, -u);
            elbowDeg = -Vector3.Angle(u, f);
        }

        // ---------------------------------------------------------------- zápěstí (natočení zbraně v pěsti)
        class Grip { public Transform t; public GameObject obj; public Quaternion baseRot, cur = Quaternion.identity; public Vector3 a, b; public bool has; }
        readonly Grip gripR = new Grip(), gripL = new Grip();
        static (float p, float tw)[] gripTries;

        /// <summary>Zápěstí: čepel míří, kam určuje póza; kdyby vnikla do těla nebo hlavy, zápěstí ji natočí co nejméně jinam.
        /// Pravá ruka točí úchytem zbraně, levá (druhá dýka) jen samotnou dýkou kolem rukojeti.</summary>
        void ApplyWrist(float dt, bool skill)
        {
            if (weaponHolder != null) ApplyGrip(gripR, weaponHolder, weaponObj != null && weaponObj.transform.parent == weaponHolder ? weaponObj : null, skill && bladeSet ? BladeLocal(bladeTarget) : Quaternion.identity, dt, skill);
            if (offhandObj != null) ApplyGrip(gripL, offhandObj.transform, offhandObj, Quaternion.identity, dt, skill);
        }

        Quaternion BladeLocal(Vector3 dirTorso)
        {
            var d = weaponHolder.parent.InverseTransformDirection(torso.TransformDirection(dirTorso)).normalized;
            if (d.y > 0.35f)   // čepel nemůže mířit zpátky podél předloktí k lokti
            {
                var h = new Vector3(d.x, 0f, d.z);
                if (h.sqrMagnitude < 1e-4f) h = Vector3.forward;
                d = h.normalized * 0.9367f + Vector3.up * 0.35f;
            }
            return Quaternion.FromToRotation(Vector3.forward, d);
        }

        void ApplyGrip(Grip g, Transform t, GameObject obj, Quaternion target, float dt, bool skill)
        {
            if (g.t != t || g.obj != obj) SetupGrip(g, t, obj);
            if (skill && g.has && GripDepth(g, target) > 0f)
            {
                if (gripTries == null)
                {
                    var l = new List<(float, float)>();
                    for (int p = -8; p <= 8; p++) for (int tw = -3; tw <= 3; tw++) if (p != 0 || tw != 0) l.Add((p * 15f, tw * 30f));
                    l.Sort((x, y) => (x.Item1 * x.Item1 + x.Item2 * x.Item2).CompareTo(y.Item1 * y.Item1 + y.Item2 * y.Item2));
                    gripTries = l.ToArray();
                }
                Quaternion best = target; float bestD = GripDepth(g, target);
                foreach (var (p, tw) in gripTries)
                {
                    var q = Quaternion.AngleAxis(tw, Vector3.up) * Quaternion.AngleAxis(p, Vector3.right) * target;
                    float d = GripDepth(g, q);
                    if (d < bestD) { bestD = d; best = q; if (d <= 0f) break; }
                }
                target = best;
            }
            g.cur = Quaternion.Slerp(g.cur, target, 1f - Mathf.Exp(-dt * 30f));
            t.localRotation = g.cur * g.baseRot;
        }

        void SetupGrip(Grip g, Transform t, GameObject obj)
        {
            g.t = t; g.obj = obj; g.has = false; g.cur = Quaternion.identity;
            g.baseRot = t == weaponHolder ? Quaternion.identity : t.localRotation;
            if (obj == null) return;
            if (!clipInit) InitClip();
            bool any = false; var b = new Bounds();
            foreach (var mf in obj.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name.StartsWith("fx_")) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = t.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            if (!any) return;
            // nejdelší osa zbraně (v prostoru t) → do prostoru rodiče bez natočení zápěstí
            int ax = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : b.size.y >= b.size.z ? 1 : 2;
            if (b.size[ax] < 0.08f) return;
            Vector3 pa = b.center, pb = b.center; pa[ax] = b.min[ax]; pb[ax] = b.max[ax];
            g.a = g.baseRot * pa; g.b = g.baseRot * pb;
            g.has = true;
        }

        float GripDepth(Grip g, Quaternion rot)
        {
            var par = g.t.parent;
            float worst = -1f;
            for (int i = 0; i <= 6; i++)
            {
                var lp = g.t.localPosition + rot * Vector3.Lerp(g.a, g.b, i / 6f);
                float d = Depth(par.TransformPoint(lp), 0.03f);
                if (d > worst) worst = d;
            }
            return worst;
        }

        // ---------------------------------------------------------------- objem těla
        Bounds torsoBox; float headR; Vector3 headC; bool clipInit;
        internal float clipShoulderX = 0.37f, clipShoulderY = 0.55f, clipNeckY = 0.78f, clipHeadK = 1f, clipHeadUp = 0.08f;   // nastaví UseModel

        void InitClip()
        {
            clipInit = true;
            // hrudník (bez ramenních chráničů, límce a pláště): boky až ramena, v prostoru trupu
            // v0.22.0: podle rozměrů modelu (užší ramena ženy, větší hlava) – u původních modelů vyjde stejný kvádr
            float halfW = Mathf.Min(0.23f, clipShoulderX * 0.875f);
            float top = Mathf.Min(0.66f, Mathf.Max(clipShoulderY, clipNeckY - 0.12f));   // u původních modelů krk 0.78 → 0.66
            torsoBox = new Bounds(new Vector3(0f, (0.03f + top) * 0.5f, 0f), new Vector3(halfW * 2f, top - 0.03f, 0.28f * halfW / 0.23f));
            headC = head != null ? torso.InverseTransformPoint(head.position) + new Vector3(0, clipHeadUp, 0) : new Vector3(0, 0.86f, 0);
            headR = 0.13f * clipHeadK;
        }

        float Depth(Vector3 world, float radius) => DepthLocal(torso.InverseTransformPoint(world), radius);

        /// <summary>Nejhlubší průnik paže, ruky nebo zbraně do trupu či hlavy (m, ≤ 0 = bez průniku).</summary>
        public float ClipDepth(out string what)
        {
            if (!clipInit) InitClip();
            float worst = -1f; string w = "";
            void Seg(Transform a, Transform b, float r, string n, float from)
            {
                if (a == null || b == null) return;
                for (int i = 0; i <= 5; i++)
                {
                    float k = Mathf.Lerp(from, 1f, i / 5f);
                    float d = Depth(Vector3.Lerp(a.position, b.position, k), r);
                    if (d > worst) { worst = d; w = n; }
                }
            }
            Seg(armR, elbowR, 0.045f, "paže P", 0.4f);
            Seg(armL, elbowL, 0.045f, "paže L", 0.4f);
            Seg(elbowR, weaponHolder, 0.045f, "předloktí P", 0f);
            Seg(elbowL, handL, 0.045f, "předloktí L", 0f);
            void Mesh(GameObject o, string n)
            {
                if (o == null) return;
                foreach (var mf in o.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var mb = mf.sharedMesh.bounds;
                    int ax = mb.size.x >= mb.size.y && mb.size.x >= mb.size.z ? 0 : mb.size.y >= mb.size.z ? 1 : 2;
                    for (int i = 0; i <= 8; i++)
                    {
                        var lp = mb.center; lp[ax] = Mathf.Lerp(mb.min[ax], mb.max[ax], i / 8f);
                        float d = Depth(mf.transform.TransformPoint(lp), 0.015f);
                        if (d > worst) { worst = d; w = n; }
                    }
                }
            }
            // jen viditelné věci v ruce (schovaná zbraň při těžení se nepočítá, nářadí ano)
            if (weaponHolder != null)
                foreach (Transform c in weaponHolder)
                    if (c.gameObject.activeInHierarchy) Mesh(c.gameObject, c.gameObject == weaponObj ? "zbraň" : "nářadí");
            Mesh(offhandObj, "dýka L");
            what = w;
            return worst;
        }

        /// <summary>Test: popis geometrie pro ladění (lokty a ruce v prostoru trupu).</summary>
        public string ClipInfo()
        {
            string V(Vector3 v) => "(" + v.x.ToString("0.00") + "," + v.y.ToString("0.00") + "," + v.z.ToString("0.00") + ")";
            string P(Transform t) => t != null ? V(torso.InverseTransformPoint(t.position)) : "-";
            return "lokP " + P(elbowR) + " rukaP " + P(weaponHolder) + " lokL " + P(elbowL) + " rukaL " + P(handL);
        }

        /// <summary>Test: postaví pózu dovednosti v čase t (rig musí být vypnutý, aby ji LateUpdate nepřepsal).</summary>
        public void TestPose(SkillId s, float t)
        {
            // jako ve hře: dovednost začíná z klidového bojového postoje
            attackT = -1f; gripR.cur = gripL.cur = Quaternion.identity;
            Animate(1f);
            PlaySkill(s, 1f);
            attackT = t;
            Animate(1f);
            bowAimSm = bowAimW;
            FollowHand();
        }
    }
}
