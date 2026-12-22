using UnityEngine;

namespace M2
{
    /// <summary>Postava jiného hráče (interpolovaná podle síťových zpráv).</summary>
    public class RemotePlayer : Avatar
    {
        public HumanoidRig rig;
        public int hp = 1, maxHp = 1;
        public bool dead, hidden;
        public int buffs, yangBonus;   // v0.29.1: aury a bonus na luny (hostitel je posílá dál / počítá s nimi)
        public int job;   // v0.28.0: povolání (hlasování o kořisti)
        public override bool Hidden => hidden;
        Vector3 netPos; float netRot; bool hasPos;
        string lookKey;

        public override bool IsDead => dead;
        public override float HP01 => maxHp > 0 ? hp / (float)maxHp : 0f;

        public static RemotePlayer Create(int id, string name)
        {
            var go = new GameObject("Remote " + name);
            var r = go.AddComponent<RemotePlayer>();
            r.playerId = id;
            r.playerName = name;
            r.rig = HumanoidRig.Build(go.transform, new Color(0.45f, 0.35f, 0.3f), new Color(0.25f, 0.2f, 0.18f));
            var col = go.AddComponent<CapsuleCollider>();
            col.isTrigger = true; col.radius = 0.4f; col.height = 1.9f; col.center = new Vector3(0, 0.95f, 0);
            go.layer = 2;
            World.I.Register(r);
            return r;
        }

        void OnDestroy() { if (World.I != null) World.I.Unregister(this); }

        public void Apply(PlayerStateMsg s)
        {
            playerName = s.name;
            level = s.level;
            hp = s.hp; maxHp = Mathf.Max(1, s.maxHp);
            dead = s.dead;
            if (s.hidden != hidden) { hidden = s.hidden; rig.SetGhost(hidden, 0.12f); }
            buffs = s.buffs; yangBonus = Mathf.Clamp(s.yb, 0, 100);
            rig.SetBuffFx(buffs);
            if (World.I != null && World.I.authority) World.I.EnsureMapAt(new Vector3(s.x, s.y, s.z));   // v0.17.0 (O2): hostitel potřebuje mapu, kde je klient (chrám, truhly, pasti)
            netPos = new Vector3(s.x, s.y, s.z);
            netRot = s.rot;
            if (!hasPos) { transform.position = netPos; transform.rotation = Quaternion.Euler(0, netRot, 0); hasPos = true; }
            if (!string.IsNullOrEmpty(s.look) && s.look != lookKey)
            {
                lookKey = s.look;
                var parts = s.look.Split('|');
                string[] ids = new string[4]; int[] plus = new int[4];
                for (int i = 0; i < 4 && i < parts.Length; i++)
                {
                    if (parts[i] == "-" || parts[i].Length < 2) continue;
                    // id + plus (poslední znak je číslice 0-9)
                    ids[i] = parts[i].Substring(0, parts[i].Length - 1);
                    int.TryParse(parts[i].Substring(parts[i].Length - 1), out plus[i]);
                }
                job = 0;
                if (parts.Length > 4 && parts[4].StartsWith("j")) int.TryParse(parts[4].Substring(1), out job);
                int gender = 0;
                if (parts.Length > 5 && parts[5].StartsWith("g")) int.TryParse(parts[5].Substring(1), out gender);
                rig.SetJob(job, gender);
                string[] worn = new string[2];
                for (int i = 0; i < 2 && 6 + i < parts.Length; i++)
                    if (parts[6 + i] != "-" && parts[6 + i].Length >= 2) worn[i] = parts[6 + i].Substring(0, parts[6 + i].Length - 1);
                rig.SetEquipment(ids[0], plus[0], ids[1], plus[1], ids[2], ids[3], worn[0], worn[1]);
                int hl = 0;
                if (parts.Length > 9 && parts[9].StartsWith("v")) int.TryParse(parts[9].Substring(1), out hl);
                rig.SetMounted(parts.Length > 8 && parts[8] == "h1", hl);
            }
        }

        public override void ReceiveMobAttack(Monster m, int attack)
        {
            // Host: pošli zásah klientovi, ten si spočítá obranu sám
            Net.I?.HostSendMobHit(playerId, m.id, attack);
            rig.Flash();
        }

        void Update()
        {
            if (!hasPos) return;
            Vector3 p = transform.position;
            Vector3 np = Vector3.Lerp(p, netPos, 1f - Mathf.Exp(-Time.deltaTime * 12f));
            if ((netPos - p).magnitude > 15f) np = netPos;
            float speed = Flat(np - p).magnitude / Mathf.Max(0.0001f, Time.deltaTime);
            transform.position = np;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, netRot, 0), 1f - Mathf.Exp(-Time.deltaTime * 12f));
            rig.move01 = Mathf.Lerp(rig.move01, Mathf.Clamp01(speed / 3f), Time.deltaTime * 10f);
            rig.dead = dead;
            if (!dead) Water.Step(transform, speed, ref waterT, true);   // v0.16.0 (G1): šplouchání i u ostatních hráčů
        }
        float waterT;

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    }
}
