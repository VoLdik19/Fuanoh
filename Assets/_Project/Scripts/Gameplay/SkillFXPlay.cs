using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.16.0: efekty jednotlivých dovedností, načasované podle jejich animace (SkillAnims).
    /// Hraje se u vlastní postavy i u ostatních hráčů (z PlayRemoteFx), pozice se čtou až v čase efektu.
    /// Herní zásahy a střely (Bolt, Arrow, Lightning, PoisonCloud) zůstávají v LocalPlayer.
    /// </summary>
    public static partial class SkillFX
    {
        static readonly Color Dust = new Color(0.55f, 0.48f, 0.38f, 0.45f);
        static readonly Color DarkSmoke = new Color(0.08f, 0.07f, 0.1f, 0.75f);

        public static void Play(HumanoidRig rig, SkillId s, Color c, float dur)
        {
            if (!Application.isPlaying || rig == null || rig.reduced) return;
            var T = rig.transform;
            c.a = 1f;
            Color hot = Color.Lerp(c, Color.white, 0.5f);
            void A(float frac, System.Action a) => At(frac * dur, rig, a);
            Vector3 P() => T.position;
            Vector3 F() => T.forward;
            Vector3 Rt() => T.right;
            Vector3 Up = Vector3.up;
            Vector3 HandR() => rig.weaponHolder != null ? rig.weaponHolder.position : T.position + Up * 1.2f;
            Vector3 HandL() => rig.handL != null ? rig.handL.position : T.position + Up * 1.2f - T.right * 0.3f;
            Vector3 Hands() => (HandR() + HandL()) * 0.5f;
            Vector3 Tip() => rig.BladeSeg(false, out var tip, out _) ? tip : HandR();
            Vector3 Head() => rig.head != null ? rig.head.position : T.position + Up * 1.7f;
            Vector3 Chest() => T.position + Up * 1.25f;
            Vector3 Bow() => rig.bowMount != null ? rig.bowMount.position : HandL();
            Quaternion Roll(float deg) => Quaternion.Euler(0, 0, deg);
            var sword = new Vector3(0f, 1.15f, 0.1f);

            switch (s)
            {
                // ================================================= VÁLEČNÍK
                case SkillId.ThreeWayCut:   // zásahy 0,13 / 0,47 / 0,8
                    A(0.05f, () => Sweep(T, sword, Roll(35f), 1.55f, 0.55f, 85f, -85f, c, 0.24f));
                    A(0.13f, () => Sparks(P() + F() * 1.3f + Up, hot, 8, 5f, 0.35f, -Rt(), 0.8f));
                    A(0.38f, () => Sweep(T, sword, Roll(-18f), 1.55f, 0.5f, -85f, 85f, c, 0.24f));
                    A(0.47f, () => Sparks(P() + F() * 1.3f + Up, hot, 8, 5f, 0.35f, Rt(), 0.8f));
                    A(0.7f, () => Sweep(T, sword + Up * 0.15f, Roll(90f), 1.65f, 0.6f, 105f, -55f, hot, 0.28f));
                    A(0.8f, () =>
                    {
                        var g = P() + F() * 1.5f;
                        Ground(g, c, 0.3f, 1.3f, 1.1f, 1);
                        Flash(WorldMap.GroundAt(g) + Up * 0.2f, hot, 1.4f);
                        Sparks(WorldMap.GroundAt(g) + Up * 0.1f, hot, 14, 6f, 0.5f, Up, 0.9f);
                        Smoke(WorldMap.GroundAt(g), Dust, 5, 0.5f, 0.9f, 0.8f);
                    });
                    break;
                case SkillId.SwordSpin:   // přes jednu a půl otočky, zásahy 0,3 / 0,75
                    A(0.1f, () => Sweep(T, new Vector3(0, 1.0f, 0), Quaternion.identity, 1.75f, 0.6f, 40f, -400f, c, 0.62f * dur / 0.8f, true, 0.35f));
                    foreach (float h in new[] { 0.3f, 0.75f })
                        A(h, () =>
                        {
                            Wall(P(), c, 0.6f, 4.5f, 0.7f, 0.45f);
                            Ground(P(), c, 0.5f, 4.5f, 0.45f, 2);
                            Smoke(P(), Dust, 6, 1.6f, 0.9f, 0.7f, 0.3f);
                        });
                    break;
                case SkillId.SwordAura:   // dlaň přejede po čepeli, pak meč k nebi
                    A(0.1f, () => Motes(Tip(), c, 12, 0.5f, -0.6f, 0.35f));
                    A(0.55f, () =>
                    {
                        Flash(Tip(), hot, 1.3f, 0.35f);
                        Pillar(Tip(), c, 0.12f, 3.2f, 0.55f, false);
                        Sparks(Tip(), hot, 14, 4f, 0.5f, Up, 1.2f, 3f);
                        Ground(P(), c, 0.9f, 1.6f, 1.3f, 0, 40f);
                    });
                    break;
                case SkillId.Berserk:   // přikrčení, pak výbuch síly
                    A(0.05f, () => Motes(Chest(), c, 14, 1.0f, -0.8f, 0.35f));
                    A(0.45f, () =>
                    {
                        Wall(P(), c, 0.6f, 3.5f, 0.8f, 0.5f);
                        Ground(P(), c, 0.6f, 2.4f, 1.5f, 1);
                        Flash(Chest(), hot, 2.4f, 0.3f);
                        Sparks(Chest(), c, 20, 6f, 0.6f, Up, 1.4f);
                        Smoke(P() + Up * 0.3f, new Color(0.3f, 0.05f, 0.04f, 0.55f), 8, 0.9f, 1.0f, 0.9f);
                    });
                    break;
                case SkillId.Dash:   // výpad, sek na konci (0,5)
                    A(0f, () => Smoke(P(), Dust, 5, 0.4f, 0.7f, 0.6f, 0.2f));
                    A(0.15f, () => Sparks(P() + Up, c, 10, 7f, 0.3f, -F(), 0.35f, 0f, 0.05f));
                    A(0.3f, () => Smoke(P(), Dust, 4, 0.4f, 0.8f, 0.7f, 0.2f));
                    A(0.4f, () => Sweep(T, sword + Vector3.forward * 0.3f, Roll(12f), 1.6f, 0.5f, 85f, -85f, c, 0.22f));
                    A(0.5f, () => Sparks(P() + F() * 1.4f + Up, hot, 10, 5f, 0.35f, F(), 1f));
                    break;
                case SkillId.SpiritStrike:   // obouruč nad hlavu, úder do země (0,5), vlna vpřed
                    A(0.28f, () => Sweep(T, sword + Up * 0.2f, Roll(90f), 1.7f, 0.6f, 110f, -45f, c, 0.25f));
                    A(0.5f, () =>
                    {
                        Vector3 p0 = P(), f = F();
                        Flash(WorldMap.GroundAt(p0 + f * 1.3f) + Up * 0.2f, hot, 1.6f);
                        for (int i = 1; i <= 8; i++)
                        {
                            var pos = p0 + f * i;
                            At(i * 0.035f, rig, () =>
                            {
                                Pillar(pos, c, 0.35f, 1.6f + Random.Range(0f, 0.8f), 0.45f);
                                Ground(pos, c, 0.3f, 0.9f, 0.7f, 1);
                                Sparks(WorldMap.GroundAt(pos), hot, 3, 4f, 0.4f, Up, 0.6f);
                            });
                        }
                    });
                    break;
                case SkillId.Bash:   // úder ramenem (0,5)
                    A(0.35f, () => Sparks(Chest(), c, 8, 5f, 0.3f, -F(), 0.5f, 0f, 0.05f));
                    A(0.5f, () =>
                    {
                        var p = Chest() + F() * 0.7f;
                        Flash(p, hot, 1.6f);
                        Sparks(p, hot, 16, 7f, 0.4f, F(), 0.8f);
                        Ground(P() + F() * 1.4f, c, 0.3f, 2.6f, 0.45f, 2);
                        Smoke(P() + F() * 1.2f, Dust, 6, 0.6f, 0.9f, 0.8f, 0.3f);
                    });
                    break;
                case SkillId.Stump:   // výskok, dopad do dřepu s mečem v zemi (0,5)
                    A(0.18f, () => Smoke(P(), Dust, 5, 0.5f, 0.8f, 0.7f, 0.2f));
                    A(0.5f, () =>
                    {
                        var g = WorldMap.GroundAt(P() + F() * 0.6f);
                        Flash(g + Up * 0.3f, hot, 2.0f, 0.3f);
                        Ground(P(), c, 0.6f, 3.6f, 1.8f, 1);
                        Wall(P(), c, 0.5f, 4.5f, 0.9f, 0.55f);
                        Ground(P(), c, 0.5f, 4.5f, 0.5f, 2);
                        Sparks(g, hot, 18, 6f, 0.6f, Up, 1.3f);
                        Smoke(P(), Dust, 12, 1.8f, 1.1f, 1.0f, 0.4f);
                    });
                    break;
                case SkillId.StrongBody:   // ukázání svalů
                    A(0.05f, () => Motes(Chest(), c, 12, 1.1f, -1.0f, 0.4f));
                    A(0.5f, () =>
                    {
                        Ground(P(), c, 1.0f, 1.8f, 1.5f, 0, 30f);
                        Pillar(P(), c, 0.6f, 2.4f, 0.6f);
                        Flash(Chest(), hot, 1.8f, 0.3f);
                    });
                    break;
                case SkillId.SwordStrike:   // výpad s hrotem vpřed (0,5)
                    A(0.2f, () => Motes(Tip(), c, 8, 0.4f, -0.4f, 0.3f));
                    A(0.5f, () =>
                    {
                        var t0 = Tip();
                        Beam(t0, t0 + F() * 4f, hot, 0.4f, 0.25f);
                        Beam(t0, t0 + F() * 4.6f, c, 0.9f, 0.3f);
                        Sparks(t0, hot, 10, 6f, 0.35f, F(), 0.35f);
                        Flash(t0, hot, 1.0f);
                    });
                    break;

                // ================================================= ŠAMAN
                case SkillId.FlyingTalisman:
                    A(0.15f, () => Motes(HandR(), c, 8, 0.4f, -0.4f, 0.3f));
                    A(0.5f, () => { Flash(HandR(), hot, 0.9f); Sparks(HandR(), c, 8, 4f, 0.3f, F(), 0.6f); });
                    break;
                case SkillId.ShootingDragon:   // nabití u boku, dlaně vpřed (0,45)
                    A(0f, () => Motes(Hands(), c, 18, 0.9f, -0.6f, 0.4f * dur / 0.9f));
                    A(0.45f, () =>
                    {
                        var m = Hands();
                        Flash(m, hot, 2.0f, 0.3f);
                        Beam(m, m + F() * 10f, c, 1.0f, 0.4f);
                        Beam(m, m + F() * 10f, hot, 0.35f, 0.3f);
                        Ground(P(), c, 0.5f, 2.2f, 0.45f, 2);
                        Sparks(m, hot, 12, 5f, 0.4f, F(), 0.7f);
                    });
                    break;
                case SkillId.DragonRoar:   // paže do V, pak předklon – rázová vlna (0,4)
                    A(0.1f, () => Motes(Chest(), c, 10, 1.2f, -1f, 0.3f));
                    A(0.4f, () =>
                    {
                        Flash(Head() + F() * 0.3f, hot, 1.6f);
                        Wall(P(), c, 0.7f, 5.5f, 0.9f, 0.55f);
                        At(0.08f, rig, () => Wall(P(), hot, 0.4f, 4.5f, 0.8f, 0.5f));
                        Ground(P(), c, 1.0f, 5.5f, 0.6f, 2);
                        Ground(P(), c, 0.8f, 2.6f, 1.2f, 1);
                        Sparks(Chest() + F() * 0.4f, hot, 20, 7f, 0.5f, F(), 1.1f, 2f);
                    });
                    break;
                case SkillId.Blessing:   // modlitba, pak obě ruce nahoru
                    A(0.1f, () => Ground(P(), c, 0.8f, 1.6f, 1.6f, 0, 25f));
                    A(0.45f, () =>
                    {
                        Pillar(P(), c, 0.55f, 6f, 0.9f);
                        Motes(P(), c, 20, 0.9f, 2.4f, 1.2f, T);
                        Flash(Head() + Up * 0.45f, hot, 1.4f, 0.35f);
                    });
                    break;
                case SkillId.Reflect:   // předloktí do X, rozevření jako štít
                    A(0.25f, () => Flash(Chest() + F() * 0.3f, hot, 1.0f));
                    A(0.55f, () =>
                    {
                        Bubble(T, Up * 1.0f, c, 1.1f, 0.8f);
                        Ground(P(), c, 0.4f, 2.5f, 0.5f, 2);
                        Sparks(Chest(), hot, 14, 5f, 0.4f, default, 1f, 1f);
                    });
                    break;
                case SkillId.DragonAid:   // dlaň stíní oči, vějíř ukazuje vpřed
                    A(0.15f, () => Motes(Head(), c, 10, 0.6f, -0.5f, 0.3f));
                    A(0.5f, () =>
                    {
                        Flash(Head() + F() * 0.15f, hot, 0.9f);
                        Sparks(HandR(), hot, 8, 4f, 0.35f, F(), 0.5f, 1f);
                        Ground(P(), c, 0.6f, 1.3f, 1.0f, 0, -30f);
                    });
                    break;
                case SkillId.LightningThrow:   // jako oštěp (0,5)
                    foreach (float h in new[] { 0.08f, 0.2f, 0.32f })
                        A(h, () => { var hr = HandR(); Zap(hr, hr + Random.onUnitSphere * 0.35f, c, 0.05f, 0.1f, 3); });
                    A(0.48f, () => Flash(HandR(), hot, 1.0f));
                    break;
                case SkillId.SummonLightning:   // paže vzhůru, stažení dolů (0,5)
                    foreach (float h in new[] { 0.15f, 0.25f, 0.35f, 0.42f })
                        A(h, () => Zap(HandR(), HandL(), c, 0.06f, 0.12f, 4));
                    A(0.5f, () => { Flash(Hands(), hot, 1.4f); Ground(P(), c, 0.6f, 1.5f, 0.8f, 0, 60f); });
                    break;
                case SkillId.LightningClaw:   // drápnutí šikmo dolů do stran (0,5)
                    A(0.38f, () =>
                    {
                        Sweep(T, sword, Roll(40f), 1.4f, 0.45f, 75f, -20f, c, 0.22f);
                        Sweep(T, sword, Roll(-40f), 1.4f, 0.45f, -75f, 20f, c, 0.22f);
                    });
                    A(0.5f, () =>
                    {
                        Ground(P(), c, 0.5f, 4.5f, 0.5f, 2);
                        Ground(P(), c, 0.8f, 3.0f, 1.2f, 1);
                        for (int i = 0; i < 4; i++)
                        {
                            var d = Quaternion.Euler(0, i * 90f + 45f, 0) * F();
                            Zap(i % 2 == 0 ? HandR() : HandL(), WorldMap.GroundAt(P() + d * 3f), c, 0.08f, 0.18f, 5);
                        }
                    });
                    break;
                case SkillId.Cure:   // dlaně jako miska
                    A(0f, () => Ground(P(), c, 0.7f, 1.3f, 1.3f, 0, 20f));
                    A(0.1f, () => Motes(Hands(), c, 14, 0.25f, 1.6f, 1.0f));
                    A(0.45f, () => { Pillar(P(), c, 0.5f, 2.6f, 0.8f); Flash(Chest(), hot, 1.2f); Motes(P(), c, 12, 0.7f, 2.2f, 1.1f, T); });
                    break;
                case SkillId.Swiftness:   // dva poskoky
                    foreach (float h in new[] { 0.05f, 0.45f, 0.8f })
                        A(h, () => { Ground(P(), c, 0.3f, 1.6f, 0.4f, 2); Smoke(P(), Dust, 2, 0.3f, 0.6f, 0.5f, 0.2f); });
                    A(0.2f, () => { Motes(P() + Up * 0.2f, c, 12, 0.6f, 0.8f, 0.6f, T, 0.1f, 6f); Sparks(P() + Up * 0.6f, c, 8, 6f, 0.3f, -F(), 0.4f, 0f, 0.04f); });
                    break;
                case SkillId.AttackUp:   // vztyčená paže se zbraní
                    A(0.15f, () => Motes(HandR(), c, 10, 0.6f, -0.6f, 0.35f));
                    A(0.5f, () =>
                    {
                        var h = HandR() + Up * 0.25f;
                        Flash(h, hot, 1.4f);
                        Pillar(h, c, 0.15f, 2.5f, 0.5f, false);
                        Sparks(h, hot, 14, 5f, 0.5f, Up, 0.9f, 4f);
                        Ground(P(), c, 0.7f, 1.4f, 1.0f, 1);
                    });
                    break;

                // ================================================= NINJA
                case SkillId.Ambush:   // výskok, bod shora při dopadu (0,55)
                    A(0.15f, () => Smoke(P(), DarkSmoke, 6, 0.5f, 0.8f, 0.7f, 0.4f));
                    A(0.42f, () => Sweep(T, sword + Up * 0.25f, Roll(90f), 1.3f, 0.4f, 100f, -70f, c, 0.2f));
                    A(0.55f, () =>
                    {
                        var g = WorldMap.GroundAt(P() + F() * 0.9f);
                        Flash(g + Up * 0.4f, hot, 1.2f);
                        Ground(g, c, 0.3f, 1.3f, 1.0f, 1);
                        Sparks(g + Up * 0.2f, hot, 12, 5f, 0.4f, Up, 1f);
                        Smoke(g, Dust, 4, 0.4f, 0.7f, 0.6f);
                    });
                    break;
                case SkillId.FastAttack:   // běh v předklonu, sek na konci (0,6)
                    A(0f, () => Smoke(P() + Up * 0.8f, DarkSmoke, 5, 0.4f, 0.9f, 0.6f, 0.1f));
                    foreach (float h in new[] { 0.2f, 0.4f })
                        A(h, () => { Smoke(P() + Up * 0.9f, DarkSmoke, 3, 0.3f, 0.8f, 0.45f, 0f); Sparks(P() + Up, c, 6, 7f, 0.25f, -F(), 0.3f, 0f, 0.04f); });
                    A(0.5f, () => Sweep(T, sword, Roll(6f), 1.4f, 0.45f, 85f, -85f, c, 0.2f));
                    A(0.6f, () => Sparks(P() + F() * 1.2f + Up, hot, 10, 5f, 0.35f, F(), 1f));
                    break;
                case SkillId.RollingDagger:   // nízká dvojitá otočka
                    A(0.12f, () =>
                    {
                        Sweep(T, new Vector3(0, 0.9f, 0), Quaternion.identity, 1.35f, 0.45f, 30f, -720f, c, 0.72f * dur / 0.8f, true, 0.3f);
                        Sweep(T, new Vector3(0, 1.0f, 0), Roll(8f), 1.3f, 0.35f, 210f, -540f, hot, 0.72f * dur / 0.8f, true, 0.3f);
                    });
                    foreach (float h in new[] { 0.3f, 0.75f })
                        A(h, () => { Ground(P(), c, 0.3f, 4f, 0.45f, 2); Smoke(P(), Dust, 5, 1.4f, 0.8f, 0.6f, 0.2f); });
                    break;
                case SkillId.Stealth:   // zkřížená předloktí, zmizení v dýmu
                    A(0.25f, () =>
                    {
                        Smoke(P() + Up * 0.6f, DarkSmoke, 14, 0.7f, 1.2f, 1.2f, 0.8f);
                        Motes(P(), c, 10, 0.7f, 1.6f, 0.8f, null, 0.08f);
                    });
                    break;
                case SkillId.PoisonCloud:   // hod lahvičkou obloukem
                    A(0.4f, () => Flash(HandL(), c, 0.6f));
                    A(0.75f, () =>
                    {
                        var g = P() + F() * 2.5f;
                        Flash(WorldMap.GroundAt(g) + Up * 0.3f, c, 1.2f);
                        Sparks(WorldMap.GroundAt(g) + Up * 0.2f, c, 10, 4f, 0.4f, Up, 1.2f);
                        Ground(g, new Color(c.r, c.g, c.b, 0.45f), 0.8f, 2.6f, 2.2f, 3);
                    });
                    break;
                case SkillId.FeatherWalk:   // vysoký lehký skok
                    A(0.2f, () => { Ground(P(), c, 0.3f, 1.8f, 0.45f, 2); Smoke(P(), Dust, 3, 0.4f, 0.6f, 0.5f, 0.2f); });
                    A(0.35f, () => Sparks(P() + Up * 1.6f, new Color(1f, 1f, 1f, 0.8f), 12, 1.2f, 1.4f, default, 1f, 0.6f, 0.05f));
                    A(0.8f, () => Ground(P(), c, 0.3f, 1.2f, 0.4f, 2));
                    break;
                case SkillId.RepetitiveShot:
                    foreach (float h in new[] { 0.2f, 0.5f, 0.8f })
                    {
                        A(h - 0.12f, () => Motes(Bow(), c, 4, 0.2f, -0.2f, 0.12f, null, 0.08f));
                        A(h, () => { var b = Bow(); Flash(b + F() * 0.2f, hot, 0.7f, 0.18f); Sparks(b, c, 5, 6f, 0.25f, F(), 0.3f, 0f, 0.04f); });
                    }
                    break;
                case SkillId.ArrowShower:   // výstřel vysoko (0,5)
                    A(0.2f, () => Motes(Bow(), c, 8, 0.35f, -0.4f, 0.3f));
                    A(0.5f, () => { var b = Bow(); Flash(b, hot, 1.0f); Sparks(b, hot, 10, 7f, 0.35f, (F() + Up * 1.1f).normalized, 0.4f, 1f, 0.04f); Ground(P(), c, 0.4f, 1.6f, 0.4f, 2); });
                    break;
                case SkillId.FireArrow:
                    foreach (float h in new[] { 0.15f, 0.27f, 0.39f })
                        A(h, () => Motes(Bow() + F() * 0.25f, c, 4, 0.12f, 0.4f, 0.3f, null, 0.1f));
                    A(0.5f, () => { var b = Bow(); Flash(b + F() * 0.3f, hot, 1.1f); Sparks(b, c, 10, 6f, 0.4f, F(), 0.5f, 3f); });
                    break;
                case SkillId.PoisonArrow:
                    foreach (float h in new[] { 0.15f, 0.3f })
                        A(h, () => Motes(Bow() + F() * 0.25f, c, 4, 0.12f, 0.3f, 0.35f, null, 0.09f));
                    A(0.5f, () => { var b = Bow(); Flash(b + F() * 0.3f, c, 0.9f); Sparks(b, c, 8, 5f, 0.4f, F(), 0.5f, 3f); });
                    break;

                // ================================================= SURA
                case SkillId.FingerStrike:   // dva prsty vpřed (0,5)
                    A(0.2f, () => Motes(HandL(), c, 8, 0.4f, -0.4f, 0.3f));
                    A(0.5f, () => { var h = HandL(); Flash(h, hot, 0.9f); Beam(h, h + F() * 6f, c, 0.35f, 0.3f); Beam(h, h + F() * 6f, hot, 0.12f, 0.25f); });
                    break;
                case SkillId.DragonSwirl:   // meč nad hlavou, dvojitá otočka
                    A(0.12f, () => Sweep(T, new Vector3(0, 1.7f, 0), Quaternion.identity, 1.5f, 0.5f, 30f, -720f, c, 0.72f * dur / 0.8f, true, 0.35f));
                    foreach (float h in new[] { 0.3f, 0.75f })
                        A(h, () => { Wall(P(), c, 0.5f, 4.5f, 0.8f, 0.5f); Sparks(P() + Up * 1.5f, hot, 10, 6f, 0.5f, default, 1f, 3f); });
                    break;
                case SkillId.EnchantedBlade:   // dlaň přejede po čepeli
                    A(0.15f, () => Motes(Tip(), c, 10, 0.5f, -0.5f, 0.35f));
                    A(0.55f, () =>
                    {
                        var t0 = Tip();
                        Flash(t0, hot, 1.1f);
                        Sparks(t0, c, 12, 2f, 0.8f, Vector3.down, 1.2f, 6f);
                        Ground(P(), c, 0.9f, 1.5f, 1.2f, 0, -35f);
                    });
                    break;
                case SkillId.Fear:   // výhrůžný předklon
                    A(0.3f, () =>
                    {
                        Smoke(P() + Up * 0.3f, DarkSmoke, 16, 1.6f, 1.6f, 1.6f, 0.3f);
                        Wall(P(), c, 0.7f, 6f, 0.7f, 0.6f);
                        Ground(P(), c, 0.8f, 3.2f, 1.6f, 1);
                        Flash(Head() + F() * 0.15f, c, 0.6f, 0.5f);
                    });
                    break;
                case SkillId.EnchantedArmor:   // pěsti zkřížené, paže do stran
                    A(0.15f, () => RuneBand(T, 1.15f, c, 0.55f, 1.1f));
                    A(0.5f, () => { Ground(P(), c, 1.0f, 1.8f, 1.5f, 0, -40f); Flash(Chest(), hot, 1.4f); Sparks(Chest(), hot, 12, 4f, 0.4f, default, 1f, 2f); });
                    break;
                case SkillId.DarkStrike:   // ruka k uchu, pak dlaní vpřed (0,5)
                    A(0.1f, () => Motes(HandL(), c, 10, 0.5f, -0.5f, 0.35f));
                    A(0.5f, () => { var h = HandL(); Flash(h, c, 1.2f); Beam(h, h + F() * 1.5f, hot, 0.5f, 0.25f); Sparks(h, c, 10, 5f, 0.35f, F(), 0.6f); });
                    break;
                case SkillId.FlameStrike:   // nápřah přes rameno, sek šikmo dolů a poklek (0,5)
                    A(0.36f, () => Sweep(T, sword + Up * 0.1f, Roll(40f), 1.6f, 0.6f, 85f, -70f, c, 0.25f));
                    A(0.5f, () =>
                    {
                        Vector3 p0 = P(), f = F();
                        for (int i = 1; i <= 5; i++)
                        {
                            var pos = p0 + f * i;
                            At(i * 0.045f, rig, () =>
                            {
                                Pillar(pos, c, 0.3f, 1.3f, 0.45f);
                                Ground(pos, c, 0.3f, 0.8f, 0.9f, 1);
                                Sparks(WorldMap.GroundAt(pos), hot, 4, 3f, 0.6f, Up, 0.6f, 1f);
                            });
                        }
                    });
                    break;
                case SkillId.FlameSpirit:   // dlaň opíše oblouk nad hlavou
                    A(0.15f, () => Motes(Head() + Up * 0.4f, c, 12, 0.6f, 0.5f, 0.5f));
                    A(0.5f, () => { Flash(Head() + Up * 0.6f, hot, 1.2f); Ground(P(), c, 0.8f, 1.5f, 1.0f, 0, 50f); });
                    break;
                case SkillId.DarkProtection:   // předloktí jako štít
                    A(0.3f, () => { Bubble(T, Up * 1.0f, c, 1.0f, 0.7f); Smoke(P() + Up * 0.2f, DarkSmoke, 8, 1.0f, 1.0f, 1.0f, 0.4f); });
                    break;
                case SkillId.DarkOrb:   // krouží před hrudí, výstřel (0,45)
                    A(0f, () => Motes(HandL(), c, 16, 0.6f, -0.4f, 0.4f * dur / 0.5f));
                    A(0.45f, () => Flash(HandL(), c, 1.3f));
                    break;
            }
        }

        /// <summary>Které dovednosti máchají čepelí (stopa seku za zbraní).</summary>
        public static bool MeleeSkill(SkillId s)
        {
            switch (s)
            {
                case SkillId.ThreeWayCut: case SkillId.SwordSpin: case SkillId.Dash: case SkillId.SpiritStrike: case SkillId.Bash:
                case SkillId.Stump: case SkillId.SwordStrike: case SkillId.Ambush: case SkillId.FastAttack: case SkillId.RollingDagger:
                case SkillId.DragonSwirl: case SkillId.FlameStrike: case SkillId.LightningClaw:
                    return true;
            }
            return false;
        }
    }
}
