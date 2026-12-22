using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>Základ procedurálně animovaného modelu z primitiv.</summary>
    public abstract class Rig : MonoBehaviour
    {
        public float move01;           // 0 = stojí, 1 = běží
        public float animSpeed = 1f;   // násobič rychlosti útoku
        public bool dead;
        protected float walkPhase;
        protected float attackT = -1f, attackDur = 0.5f;
        protected int attackKind, attackCount;
        protected float hitT = -1f;
        protected float deadT;
        protected readonly List<Renderer> rends = new List<Renderer>();
        readonly List<Color> baseColors = new List<Color>();
        readonly List<int> rendSlots = new List<int>();
        MaterialPropertyBlock mpb;
        float flash;
        /// <summary>v0.18.0 (U1): krátké zastavení animace při silném zásahu (hit-stop), v sekundách.</summary>
        public float hitStop;
        public void HitStop(float s) { if (SettingsUI.CameraShake) hitStop = Mathf.Max(hitStop, s); }

        public bool Attacking => attackT >= 0f;

        // ---- LOD (nastavuje World.UpdateLod): 0 = plně, 1 = animace jen každý 3. snímek, 2 = skryto a bez animace
        public static bool LodEnabled = true;
        public int lodLevel;
        float lodAcc; int lodFrame;
        bool hidden;

        public void SetLod(int level)
        {
            if (!LodEnabled) level = 0;
            if (level == lodLevel) return;
            lodLevel = level;
            bool hide = level >= 2;
            if (hide == hidden) return;
            hidden = hide;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = !hide;
        }

        // ---- v0.16.0 (G2): zjednodušení na dálku – modely mají Mesh LOD (generuje import), dál od kamery se hrubší
        // úroveň vybere dřív (bias) a postava nevrhá stín (stín malé vzdálené postavy není vidět, ale stojí draw cally)
        public static bool DetailEnabled = true;
        public const float DetailNear = 32f;
        public bool reduced;
        public static int ReducedCount;
        public void SetDetail(bool far)
        {
            if (!DetailEnabled) far = false;
            if (far == reduced) return;
            reduced = far;
            ReducedCount += far ? 1 : -1;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.sharedMaterial == null || r.sharedMaterial.renderQueue >= 2450) continue;   // průhledné (kamufláž, záře) nechat
                r.shadowCastingMode = far ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                r.meshLodSelectionBias = far ? 1.5f : 0f;
            }
        }

        public void CollectRenderers()
        {
            rends.Clear(); baseColors.Clear(); rendSlots.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                // modely z Blenderu mají víc materiálů na jednom dílu – blikání se počítá pro každý zvlášť
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    rends.Add(r); rendSlots.Add(i);
                    var m = ms[i];
                    baseColors.Add(m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);
                }
            }
        }

        readonly Dictionary<Renderer, Material[]> ghostOrig = new Dictionary<Renderer, Material[]>();

        /// <summary>Průhledná „stínová“ postava (kamufláž ninji).</summary>
        public bool ghost;   // kamufláž: třpyt předmětů se nekreslí

        public void SetGhost(bool on, float alpha)
        {
            ghost = on;
            if (on)
            {
                var gm = Res.Transparent(new Color(0.2f, 0.2f, 0.28f, alpha));
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    if (!ghostOrig.ContainsKey(r)) ghostOrig[r] = r.sharedMaterials;
                    var gms = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < gms.Length; i++) gms[i] = gm;
                    r.sharedMaterials = gms;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                foreach (var kv in ghostOrig)
                    if (kv.Key != null) { kv.Key.sharedMaterials = kv.Value; kv.Key.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
                ghostOrig.Clear();
            }
            CollectRenderers();
        }

        public void Flash()
        {
            flash = 1f;
            hitT = 0f;
        }

        public virtual void PlayAttack(int kind, float duration)
        {
            attackKind = kind;
            attackCount++;
            attackDur = Mathf.Max(0.1f, duration);
            attackT = 0f;
        }

        protected virtual void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (hitStop > 0f) { hitStop -= dt; dt *= 0.05f; }
            if (lodLevel > 0)
            {
                if (lodLevel >= 2)
                {
                    // skryté monstrum se nekreslí, ale časovače útoku a zásahu musí běžet dál – jinak by zůstalo „v útoku“ a přestalo pronásledovat
                    if (attackT >= 0f) { attackT += dt / attackDur; if (attackT >= 1f) attackT = -1f; }
                    if (hitT >= 0f) { hitT += dt * 4f; if (hitT >= 1f) hitT = -1f; }
                    return;
                }
                lodAcc += dt;
                if (++lodFrame % 3 != 0) return;
                dt = lodAcc; lodAcc = 0f;
            }
            if (dead) deadT += dt; else deadT = 0f;
            walkPhase += dt * Mathf.Lerp(0f, 9f, move01);
            if (attackT >= 0f) { attackT += dt / attackDur; if (attackT >= 1f) attackT = -1f; }
            if (hitT >= 0f) { hitT += dt * 4f; if (hitT >= 1f) hitT = -1f; }
            Animate(dt);
            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - dt * 6f);
                if (mpb == null) mpb = new MaterialPropertyBlock();
                for (int i = 0; i < rends.Count; i++)
                {
                    if (rends[i] == null) continue;
                    if (flash <= 0f) { rends[i].SetPropertyBlock(null, rendSlots[i]); continue; }
                    mpb.SetColor("_BaseColor", Color.Lerp(baseColors[i], new Color(1.6f, 1.55f, 1.5f), flash));   // v0.18.0 (U1): zbělá
                    rends[i].SetPropertyBlock(mpb, rendSlots[i]);
                }
            }
        }

        protected abstract void Animate(float dt);

        /// <summary>Herní materiál podle jména materiálu z Blenderu (Tools/blender/fuanoh_animals.py).</summary>
        protected static Material AnimalMat(string n, Color c)
        {
            c.a = 1f;
            // v0.23.0: pevné barvy z nových modelů (Col_RRGGBB) a svítící (Glow_RRGGBB) – oči, zuby, drápy, nos
            if ((n.StartsWith("Col_") || n.StartsWith("Glow_")) && ColorUtility.TryParseHtmlString("#" + n.Substring(n.IndexOf('_') + 1, 6), out var hc))
                return n.StartsWith("Glow_") ? Res.Emissive(hc, 1.6f) : Res.Lit(hc, hc.r + hc.g + hc.b > 2.4f ? 0.45f : 0.1f);
            if (n.StartsWith("Dark")) { var d = c * 0.62f; d.a = 1f; return Res.Lit(d); }
            if (n.StartsWith("Light")) return Res.Lit(Color.Lerp(c, new Color(0.92f, 0.86f, 0.74f), 0.5f));
            if (n.StartsWith("Eye")) return Res.Emissive(new Color(1f, 0.3f, 0.1f), 1.2f);
            if (n.StartsWith("Nose")) return Res.Lit(new Color(0.06f, 0.05f, 0.05f), 0.5f);
            if (n.StartsWith("Tusk")) return Res.Lit(new Color(0.95f, 0.92f, 0.82f), 0.4f);
            if (n.StartsWith("Stripe")) return Res.Lit(new Color(0.12f, 0.09f, 0.07f));
            if (n.StartsWith("Stone")) return Res.Lit(new Color(0.3f, 0.3f, 0.32f), 0.3f);
            if (n.StartsWith("Hair")) return Res.Lit(new Color(0.09f, 0.065f, 0.05f), 0.3f);
            if (n.StartsWith("Leather")) return Res.Lit(new Color(0.3f, 0.17f, 0.08f), 0.35f);
            if (n.StartsWith("Cloth")) return Res.Lit(new Color(0.52f, 0.1f, 0.09f), 0.05f);
            if (n.StartsWith("Metal")) return Res.Lit(new Color(0.75f, 0.72f, 0.66f), 0.75f);
            return Res.Lit(c);
        }

        /// <summary>
        /// Vloží model z Blenderu pod root a každý díl (Body, Head, …) pověsí na nový čistý kloub (pivot) se stejným jménem
        /// malými písmeny. Natočení importu nevadí – díly zůstanou ve světě tam, kde jsou, a kód hýbe jen klouby.
        /// Vrací null, když model chybí nebo nemá všechny díly.
        /// </summary>
        protected static Dictionary<string, Transform> PartsFromModel(Transform root, string path, Color c, params string[] names)
        {
            var model = Resources.Load<GameObject>(path);
            if (model == null) return null;
            var go = Instantiate(model, root, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            var found = new Dictionary<string, Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(names, t.name) >= 0 && !found.ContainsKey(t.name)) found[t.name] = t;
            if (found.Count != names.Length) { Destroy(go); return null; }
            // zvíře má koukat dopředu (+Z): když je hlava za tělem, otočit model
            if (root.InverseTransformPoint(found["Head"].position).z < root.InverseTransformPoint(found["Body"].position).z)
                go.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = AnimalMat(mats[i] != null ? mats[i].name : "", c);
                r.sharedMaterials = mats;
            }
            var pivots = new Dictionary<string, Transform>();
            foreach (var n in names)
            {
                var p = new GameObject(n.ToLower()).transform;
                p.SetParent(root, false);
                p.position = found[n].position;
                p.localRotation = Quaternion.identity;
                found[n].SetParent(p, true);
                pivots[n] = p;
            }
            Destroy(go);
            return pivots;
        }
    }

    public partial class HumanoidRig : Rig
    {
        public Transform body, torso, head, armL, armR, legL, legR, weaponHolder, shieldHolder, helmet;
        Transform robeF, robeB;   // v0.23.2: spodek roucha (přední díl sleduje nohu vpředu, zadní nohu vzadu)
        /// <summary>Natočí díly roucha podle stehen (úhel X: záporný = noha vpředu).</summary>
        void RobeFollow(float legLX, float legRX, float back = 1f)
        {
            if (robeF == null) return;
            robeF.localRotation = Quaternion.Euler(Mathf.Min(0f, Mathf.Min(legLX, legRX)) * 0.9f, 0, 0);
            robeB.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Max(legLX, legRX)) * 0.9f * back, 0, 0);
        }
        /// <summary>Lokty, kolena a levá ruka (dvoudílné končetiny); bowMount = úchyt luku, drží svislou polohu a jen sleduje levou ruku.</summary>
        public Transform elbowL, elbowR, kneeL, kneeR, handL, bowMount;
        bool jointed = true;   // model má předloktí a holeně zvlášť (starší modely ne → lokty a kolena se neohýbají)
        public Renderer[] armorRenderers;
        GameObject weaponObj, shieldObj, helmetObj, glowObj;
        public Color skin = new Color(0.93f, 0.76f, 0.62f);
        public float spinT = -1f;
        // v0.21.0 (G2): jemné animace NPC (nastavuje Npc.Update) – přičtou se k postoji, jen když npcIdle
        public bool npcIdle;
        public float npcHeadYaw, npcHeadPitch, npcLean, npcSeed, npcGesture;
        public int npcGestureKind;   // 1 = nabídka (obchodník), 2 = čte knihu / svitek

        public static HumanoidRig Build(Transform parent, Color armor, Color pants, float scale = 1f, bool hair = true, Color? skin = null)
        {
            var root = new GameObject("Humanoid").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;
            var rig = root.gameObject.AddComponent<HumanoidRig>();
            if (skin.HasValue) rig.skin = skin.Value;
            rig.body = Res.Pivot("body", root, new Vector3(0, 0.95f, 0));
            rig.torso = Res.Pivot("torso", rig.body, Vector3.zero);
            var chest = Res.Prim(PrimitiveType.Cube, rig.torso, new Vector3(0, 0.32f, 0), new Vector3(0.5f, 0.6f, 0.3f), armor);
            var skirt = Res.Prim(PrimitiveType.Cube, rig.torso, new Vector3(0, -0.05f, 0), new Vector3(0.54f, 0.25f, 0.34f), armor * 0.8f);
            var belt = Res.Prim(PrimitiveType.Cube, rig.torso, new Vector3(0, 0.06f, 0), new Vector3(0.52f, 0.06f, 0.32f), new Color(0.3f, 0.2f, 0.1f));
            var shoulderL = Res.Prim(PrimitiveType.Sphere, rig.torso, new Vector3(-0.3f, 0.58f, 0), new Vector3(0.22f, 0.18f, 0.24f), armor * 0.9f);
            var shoulderR = Res.Prim(PrimitiveType.Sphere, rig.torso, new Vector3(0.3f, 0.58f, 0), new Vector3(0.22f, 0.18f, 0.24f), armor * 0.9f);
            rig.armorRenderers = new[] { chest.GetComponent<Renderer>(), skirt.GetComponent<Renderer>(), shoulderL.GetComponent<Renderer>(), shoulderR.GetComponent<Renderer>() };
            rig.head = Res.Pivot("head", rig.torso, new Vector3(0, 0.78f, 0));
            Res.Prim(PrimitiveType.Sphere, rig.head, new Vector3(0, 0.08f, 0), new Vector3(0.28f, 0.32f, 0.28f), rig.skin);
            // oči
            Res.Prim(PrimitiveType.Cube, rig.head, new Vector3(-0.06f, 0.11f, 0.13f), new Vector3(0.04f, 0.025f, 0.02f), Color.black);
            Res.Prim(PrimitiveType.Cube, rig.head, new Vector3(0.06f, 0.11f, 0.13f), new Vector3(0.04f, 0.025f, 0.02f), Color.black);
            if (hair)
            {
                Res.Prim(PrimitiveType.Sphere, rig.head, new Vector3(0, 0.15f, -0.02f), new Vector3(0.3f, 0.24f, 0.3f), new Color(0.08f, 0.06f, 0.05f));
                Res.Prim(PrimitiveType.Sphere, rig.head, new Vector3(0, 0.3f, -0.03f), new Vector3(0.1f, 0.12f, 0.1f), new Color(0.08f, 0.06f, 0.05f)); // drdol
            }
            rig.helmet = Res.Pivot("helmet", rig.head, Vector3.zero);
            // ruce: rameno → loket → ruka (zbraň a štít jsou na předloktí)
            foreach (int sd in new[] { -1, 1 })
            {
                var arm = Res.Pivot(sd < 0 ? "armL" : "armR", rig.torso, new Vector3(0.33f * sd, 0.55f, 0));
                Res.Prim(PrimitiveType.Capsule, arm, new Vector3(0, -0.16f, 0), new Vector3(0.14f, 0.18f, 0.14f), armor * 0.85f);
                var elbow = Res.Pivot(sd < 0 ? "elbowL" : "elbowR", arm, new Vector3(0, -0.32f, 0));
                Res.Prim(PrimitiveType.Capsule, elbow, new Vector3(0, -0.14f, 0), new Vector3(0.13f, 0.16f, 0.13f), armor * 0.85f);
                Res.Prim(PrimitiveType.Sphere, elbow, new Vector3(0, -0.3f, 0), new Vector3(0.12f, 0.12f, 0.12f), rig.skin);
                if (sd < 0) { rig.armL = arm; rig.elbowL = elbow; } else { rig.armR = arm; rig.elbowR = elbow; }
            }
            rig.weaponHolder = Res.Pivot("weapon", rig.elbowR, new Vector3(0, -0.30f, 0.02f));
            rig.shieldHolder = Res.Pivot("shield", rig.elbowL, new Vector3(-0.07f, -0.06f, 0.05f));
            rig.handL = Res.Pivot("handL", rig.elbowL, new Vector3(0, -0.30f, 0.02f));
            // nohy: kyčel → koleno → chodidlo
            foreach (int sd in new[] { -1, 1 })
            {
                var leg = Res.Pivot(sd < 0 ? "legL" : "legR", rig.body, new Vector3(0.13f * sd, -0.12f, 0));
                Res.Prim(PrimitiveType.Capsule, leg, new Vector3(0, -0.2f, 0), new Vector3(0.17f, 0.22f, 0.17f), pants);
                var knee = Res.Pivot(sd < 0 ? "kneeL" : "kneeR", leg, new Vector3(0, -0.4f, 0));
                Res.Prim(PrimitiveType.Capsule, knee, new Vector3(0, -0.2f, 0), new Vector3(0.16f, 0.21f, 0.16f), pants);
                Res.Prim(PrimitiveType.Cube, knee, new Vector3(0, -0.4f, 0.05f), new Vector3(0.16f, 0.1f, 0.26f), new Color(0.2f, 0.14f, 0.1f));
                if (sd < 0) { rig.legL = leg; rig.kneeL = knee; } else { rig.legR = leg; rig.kneeR = knee; }
            }
            rig.CollectRenderers();
            return rig;
        }

        public void SetArmorColor(Color c)
        {
            armorCol = c;
            if (armorSlots != null)
            {
                // model z Blenderu: přebarvují se jen sloty „Armor“ a „ArmorDark“
                var dark = c * 0.72f; dark.a = 1f;
                // vylepšená zbroj je lesklejší, takže víc odráží světlo
                float sm = Mathf.Min(0.8f, 0.35f + armorShine * 0.05f);
                Material a = Res.Lit(c, sm), d = Res.Lit(dark, sm - 0.05f);
                foreach (var (r, i, isDark) in armorSlots)
                {
                    if (r == null) continue;
                    var ms = r.sharedMaterials;
                    ms[i] = isDark ? d : a;
                    r.sharedMaterials = ms;
                }
                CollectRenderers();
                return;
            }
            if (armorRenderers == null) return;
            foreach (var r in armorRenderers) if (r != null) r.sharedMaterial = Res.Lit(c, Mathf.Min(0.8f, 0.35f + armorShine * 0.05f));
            CollectRenderers();
        }

        // ---------------------------------------------------------------- modely postav z Blenderu (Tools/blender/fuanoh_humans.py)
        public string modelPath;
        Color armorCol = new Color(0.45f, 0.4f, 0.35f);
        List<(Renderer, int, bool)> armorSlots;
        readonly List<GameObject> modelParts = new List<GameObject>();
        static readonly string[] JobModelNames = { "warrior", "shaman", "ninja", "cromer" };

        /// <summary>Cesta k modelu hráče podle povolání a pohlaví (0 = muž, 1 = žena).</summary>
        public static string PlayerModelPath(int job, int gender)
        {
            job = Mathf.Clamp(job, 0, JobModelNames.Length - 1);
            return "Models/Humans/player_" + JobModelNames[job] + (gender == 1 ? "_f" : "_m");
        }

        public static Material HumanMat(string n)
        {
            int sp = n.IndexOf(' ');
            if (sp > 0) n = n.Substring(0, sp);
            bool glow = n.StartsWith("Glow_");
            if ((glow || n.StartsWith("Col_")) && n.Length >= 10 && ColorUtility.TryParseHtmlString("#" + n.Substring(n.IndexOf('_') + 1, 6), out var c))
                return glow ? Res.Emissive(c, 2.5f) : Res.Lit(c, 0.2f);
            return Res.Lit(new Color(0.8f, 0.8f, 0.8f));
        }

        static void Discard(GameObject g)
        {
            if (g == null) return;
            g.SetActive(false);
            g.transform.SetParent(null, false);
            Destroy(g);
        }

        /// <summary>
        /// Nahradí postavu z primitiv modelem z Blenderu. Díly modelu se pověsí na stávající klouby (torso, head, armL…),
        /// takže animace, zbraně i helmy fungují dál. Vrací false, když model chybí.
        /// </summary>
        public bool UseModel(string path)
        {
            if (modelPath == path) return true;
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) return false;
            var root = transform;
            var go = Instantiate(prefab, root, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            string[] names = { "Torso", "Head", "ArmL", "ArmR", "LegL", "LegR" };
            var found = new Dictionary<string, Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(names, t.name) >= 0 && !found.ContainsKey(t.name)) found[t.name] = t;
            if (found.Count != names.Length) { Discard(go); return false; }
            // dvoudílné končetiny (předloktí, holeně) – novější modely
            string[] extra = { "ForeL", "ForeR", "ShinL", "ShinR" };
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(extra, t.name) >= 0 && !found.ContainsKey(t.name)) found[t.name] = t;
            // v0.23.2: spodek roucha (šaman) – přední a zadní díl s kloubem v kyčlích, sledují nohy
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if ((t.name == "RobeF" || t.name == "RobeB") && !found.ContainsKey(t.name)) found[t.name] = t;
            bool split = found.ContainsKey("ForeL") && found.ContainsKey("ForeR") && found.ContainsKey("ShinL") && found.ContainsKey("ShinR");

            // postava má koukat dopředu (+Z): špičky bot míří dopředu od kyčle
            var leg = found["LegL"];
            var mf = leg.GetComponent<MeshFilter>();
            // v0.22.0: modely se značkami (HelmetBase) mají směr daný exportem – odhad podle stehen u sukní a boků selhával
            bool marked = false;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "HelmetBase") marked = true;
            if (!marked && mf != null && mf.sharedMesh != null &&
                root.InverseTransformPoint(leg.TransformPoint(mf.sharedMesh.bounds.center)).z < root.InverseTransformPoint(leg.position).z)
                go.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            // levá/pravá podle skutečné polohy (import může zrcadlit osu X)
            if (root.InverseTransformPoint(found["ArmL"].position).x > 0) (found["ArmL"], found["ArmR"]) = (found["ArmR"], found["ArmL"]);
            if (root.InverseTransformPoint(found["LegL"].position).x > 0) (found["LegL"], found["LegR"]) = (found["LegR"], found["LegL"]);
            if (split && root.InverseTransformPoint(found["ForeL"].position).x > 0) (found["ForeL"], found["ForeR"]) = (found["ForeR"], found["ForeL"]);
            if (split && root.InverseTransformPoint(found["ShinL"].position).x > 0) (found["ShinL"], found["ShinR"]) = (found["ShinR"], found["ShinL"]);
            // polohy kloubů v klidu (před přepojením dílů)
            var restPos = new Dictionary<string, Vector3>();
            foreach (var kv in found) restPos[kv.Key] = root.InverseTransformPoint(kv.Value.position);
            // v0.22.0: značky z Blenderu (prázdné objekty) – úchop zbraně v dlani a okraj helmy
            var marks = new Dictionary<string, Vector3>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if ((t.name == "HandL" || t.name == "HandR" || t.name == "HelmetBase" || t.name == "HelmetEdge") && !marks.ContainsKey(t.name))
                    marks[t.name] = root.InverseTransformPoint(t.position);
            if (marks.ContainsKey("HandL") && marks.ContainsKey("HandR") && marks["HandL"].x > marks["HandR"].x)
                (marks["HandL"], marks["HandR"]) = (marks["HandR"], marks["HandL"]);

            // pryč se starým vzhledem (primitiva, doplňky povolání, předchozí model)
            foreach (var g in modelParts) Discard(g);
            modelParts.Clear();
            Discard(jobObj); Discard(jobHeadObj);
            foreach (var pv in new[] { torso, head, armL, armR, legL, legR, elbowL, elbowR, kneeL, kneeR })
                for (int i = pv.childCount - 1; i >= 0; i--)
                {
                    var ch = pv.GetChild(i);
                    if (ch.GetComponent<Renderer>() != null) Discard(ch.gameObject);
                }

            // materiály
            armorSlots = new List<(Renderer, int, bool)>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string n = ms[i] != null ? ms[i].name : "";
                    if (n.StartsWith("ArmorDark")) armorSlots.Add((r, i, true));
                    else if (n.StartsWith("Armor")) armorSlots.Add((r, i, false));
                    else ms[i] = HumanMat(n);
                }
                r.sharedMaterials = ms;
            }

            // díly na klouby: kloub dostane polohu z modelu (v klidové pozici), díl sedí přesně v kloubu
            var hip = new Vector3(0, 0.95f, 0);
            var map = new List<(string, Transform, bool)> { ("Torso", torso, false), ("Head", head, true), ("ArmL", armL, true), ("ArmR", armR, true), ("LegL", legL, true), ("LegR", legR, true) };
            if (split) map.AddRange(new[] { ("ForeL", elbowL, true), ("ForeR", elbowR, true), ("ShinL", kneeL, true), ("ShinR", kneeR, true) });
            jointed = split;
            var rootRotInv = Quaternion.Inverse(root.rotation);
            foreach (var (n, pivot, move) in map)
            {
                var part = found[n];
                if (move && n.StartsWith("Fore"))
                {
                    // loket: poloha vůči ramenu; zbraň, štít a ruka zůstanou na stejném místě vůči ramenu
                    var np = restPos[n] - restPos[n == "ForeL" ? "ArmL" : "ArmR"];
                    var dlt = pivot.localPosition - np;
                    foreach (var h in new[] { weaponHolder, shieldHolder, handL })
                        if (h != null && h.parent == pivot) h.localPosition += dlt;
                    pivot.localPosition = np;
                }
                else if (move && n.StartsWith("Shin")) pivot.localPosition = restPos[n] - restPos[n == "ShinL" ? "LegL" : "LegR"];
                else if (move) pivot.localPosition = restPos[n] - hip;
                var rel = rootRotInv * part.rotation;
                var ls = part.lossyScale; var rs = root.lossyScale;
                part.SetParent(pivot, false);
                // trup: kloub zůstává v boku 0.95 (animace), díl se posune, když má model boky jinde (menší žena)
                part.localPosition = n == "Torso" ? restPos["Torso"] - hip : Vector3.zero;
                part.localRotation = rel;
                part.localScale = new Vector3(ls.x / rs.x, ls.y / rs.y, ls.z / rs.z);
                modelParts.Add(part.gameObject);
            }
            // v0.23.2: díly roucha na vlastních kloubech v trupu (výška kyčlí), natáčí je Animate podle nohou
            if (robeF != null) Discard(robeF.gameObject);
            if (robeB != null) Discard(robeB.gameObject);
            robeF = robeB = null;
            foreach (var rn in new[] { "RobeF", "RobeB" })
            {
                if (!found.ContainsKey(rn)) continue;
                var part = found[rn];
                var pv = Res.Pivot(rn == "RobeF" ? "robeF" : "robeB", body, restPos[rn] - hip);
                var rel = rootRotInv * part.rotation;
                var ls = part.lossyScale; var rs = root.lossyScale;
                part.SetParent(pv, false);
                part.localPosition = Vector3.zero;
                part.localRotation = rel;
                part.localScale = new Vector3(ls.x / rs.x, ls.y / rs.y, ls.z / rs.z);
                modelParts.Add(part.gameObject);
                if (rn == "RobeF") robeF = pv; else robeB = pv;
            }
            Discard(go);
            // hlava modelu je vyšší než koule z primitiv – helma o kus výš
            helmet.localPosition = new Vector3(0, 0.1f, 0);
            helmet.localScale = Vector3.one;
            if (split && marks.ContainsKey("HandL") && marks.ContainsKey("HandR"))
            {
                // úchop zbraně přesně ve středu dlaně (modely s jinou délkou paží); štít zůstane na předloktí
                weaponHolder.localPosition = marks["HandR"] - restPos["ForeR"] + new Vector3(0, 0, 0.02f);
                handL.localPosition = marks["HandL"] - restPos["ForeL"] + new Vector3(0, 0, 0.02f);
                if (shieldHolder != null) shieldHolder.localPosition = new Vector3(-0.07f, -0.06f, 0.05f);
            }
            if (marks.ContainsKey("HelmetBase") && marks.ContainsKey("HelmetEdge"))
            {
                // okraj helmy podle značky, velikost podle šířky hlavy (helmy mají okraj HelmetWidth)
                float k = Mathf.Max(0.5f, (marks["HelmetEdge"] - marks["HelmetBase"]).magnitude / (HelmetWidth * 0.5f));
                helmet.localScale = Vector3.one * k;
                helmet.localPosition = marks["HelmetBase"] - restPos["Head"] - new Vector3(0, HelmetLift * k, 0);
            }
            // objem těla pro hlídání průniků paží (SkillAnims.InitClip)
            clipShoulderX = Mathf.Abs(restPos["ArmL"].x);
            clipShoulderY = restPos["ArmL"].y - hip.y;
            clipNeckY = restPos["Head"].y - hip.y;
            clipHeadK = helmet.localScale.x;
            // střed hlavy: u modelů se značkou kousek pod okrajem helmy (velká hlava), jinak 8 cm nad krkem
            clipHeadUp = marks.ContainsKey("HelmetBase") ? (marks["HelmetBase"].y - restPos["Head"].y) * 0.75f : 0.08f;
            clipInit = false;
            modelPath = path;
            SetArmorColor(armorCol);
            return true;
        }

        /// <summary>Vzhled podle vybavení (zbraň, štít, helma, záře při +7 a výš).</summary>
        public void SetEquipment(string weaponId, int weaponPlus, string armorId, int armorPlus, string helmetId, string shieldId, string shoesId = null, string braceletId = null)
        {
            if (weaponObj) Destroy(weaponObj);
            foreach (var g in wornObjs) if (g) Destroy(g);
            wornObjs.Clear();
            if (shieldObj) Destroy(shieldObj);
            if (helmetObj) Destroy(helmetObj);
            if (glowObj) Destroy(glowObj);
            var wd = DB.Item(weaponId);
            BasicTrailColor = wd != null ? Color.Lerp(wd.color, new Color(0.85f, 0.9f, 1f), 0.6f) : new Color(0.85f, 0.9f, 1f);   // v0.17.0 (G1)
            weaponPlusCur = wd != null ? weaponPlus : 0;
            if (offhandObj) Destroy(offhandObj);
            if (wd != null && wd.weaponKind == 3)
            {
                // dýky: jedna v každé ruce
                Material bm = weaponPlus >= 7 ? Res.Emissive(Color.Lerp(wd.color, new Color(0.6f, 0.8f, 1f), 0.5f), 0.4f + (weaponPlus - 6) * 0.5f) : Res.Lit(wd.color, 0.8f);
                weaponObj = HandWeapon(wd, weaponPlus, weaponHolder) ?? BuildDagger(weaponHolder, bm);
                offhandObj = HandWeapon(wd, weaponPlus, shieldHolder) ?? BuildDagger(shieldHolder, bm);
                offhandObj.transform.localPosition = new Vector3(0.07f, -0.24f, -0.05f);
            }
            else if (wd != null && wd.weaponKind == 4)
            {
                // luk v levé ruce (úchyt drží luk svisle, tětivou k lučištníkovi)
                weaponObj = HandWeapon(wd, weaponPlus, BowMount);
            }
            if (weaponObj == null && wd != null && wd.weaponKind == 4)
            {
                Material bm = weaponPlus >= 7 ? Res.Emissive(Color.Lerp(wd.color, new Color(0.6f, 0.8f, 1f), 0.5f), 0.4f + (weaponPlus - 6) * 0.5f) : Res.Lit(wd.color, 0.4f);
                weaponObj = PrimitiveBow(BowMount, bm, new Color(0.3f, 0.18f, 0.1f));
            }
            else if (wd == null || wd.weaponKind >= 3) { }   // dýky a luky jsou vyřešené výš
            else if ((weaponObj = HandWeapon(wd, weaponPlus, weaponHolder)) != null) { }
            else if (wd != null && wd.weaponKind != 0)
            {
                weaponObj = new GameObject(wd.weaponKind == 1 ? "fan" : "bell");
                weaponObj.transform.SetParent(weaponHolder, false);
                Material wm = weaponPlus >= 7 ? Res.Emissive(Color.Lerp(wd.color, new Color(0.6f, 0.8f, 1f), 0.4f), 0.4f + (weaponPlus - 6) * 0.5f) : Res.Lit(wd.color, 0.5f);
                Res.Prim(PrimitiveType.Cube, weaponObj.transform, new Vector3(0, 0.05f, 0), new Vector3(0.05f, 0.25f, 0.05f), new Color(0.3f, 0.18f, 0.1f));
                if (wd.weaponKind == 1)
                {
                    // vějíř: půlkruh z lamel
                    for (int i = 0; i < 9; i++)
                    {
                        var rib = Res.Prim(PrimitiveType.Cube, weaponObj.transform, Vector3.zero, new Vector3(0.09f, 0.42f, 0.012f), wm);
                        rib.transform.localRotation = Quaternion.Euler(0, 0, -60f + i * 15f);
                        rib.transform.localPosition = rib.transform.localRotation * new Vector3(0, 0.38f, 0);
                    }
                    Res.Prim(PrimitiveType.Sphere, weaponObj.transform, new Vector3(0, 0.17f, 0), Vector3.one * 0.06f, new Color(0.85f, 0.7f, 0.3f));
                }
                else
                {
                    // zvonek: kužel s jazýčkem a stuhou
                    var bell = Res.MeshObj("bell", Res.Cone(), weaponObj.transform, new Vector3(0, 0.22f, 0), new Vector3(0.26f, 0.3f, 0.26f), wm);
                    bell.transform.localRotation = Quaternion.Euler(180f, 0, 0);
                    bell.transform.localPosition = new Vector3(0, 0.5f, 0);
                    Res.Prim(PrimitiveType.Sphere, weaponObj.transform, new Vector3(0, 0.22f, 0), Vector3.one * 0.07f, new Color(0.85f, 0.7f, 0.3f));
                    Res.Prim(PrimitiveType.Cube, weaponObj.transform, new Vector3(0.05f, -0.12f, 0), new Vector3(0.03f, 0.2f, 0.01f), new Color(0.8f, 0.15f, 0.1f));
                }
                weaponObj.transform.localRotation = Quaternion.Euler(70f, 0, 0);
            }
            else if (wd != null)
            {
                weaponObj = new GameObject("sword");
                weaponObj.transform.SetParent(weaponHolder, false);
                float len = 0.8f + Mathf.Min(0.6f, wd.level * 0.02f);
                Res.Prim(PrimitiveType.Cube, weaponObj.transform, new Vector3(0, -0.05f, 0), new Vector3(0.05f, 0.22f, 0.05f), new Color(0.25f, 0.15f, 0.08f));
                Res.Prim(PrimitiveType.Cube, weaponObj.transform, new Vector3(0, 0.07f, 0), new Vector3(0.24f, 0.04f, 0.07f), new Color(0.75f, 0.6f, 0.25f));
                var blade = Res.Prim(PrimitiveType.Cube, weaponObj.transform, new Vector3(0, 0.09f + len / 2f, 0), new Vector3(0.08f, len, 0.02f),
                    weaponPlus >= 7 ? Res.Emissive(Color.Lerp(wd.color, new Color(0.6f, 0.8f, 1f), 0.5f), 0.4f + (weaponPlus - 6) * 0.5f) : Res.Lit(wd.color, 0.8f));
                // meč míří dopředu
                weaponObj.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            }
            var sd = DB.Item(shieldId);
            if (sd != null && (wd == null || wd.weaponKind != 4))   // s lukem v levé ruce se štít nekreslí
            {
                // štít z Blenderu (Models/Gear), lícem ven od těla; bez modelu kotouč z primitiv
                shieldObj = GearModel(sd.id, shieldHolder, Quaternion.Euler(0, ShieldYaw, 0), 0.55f, false);
                if (shieldObj == null)
                {
                    shieldObj = Res.Prim(PrimitiveType.Cylinder, shieldHolder, Vector3.zero, new Vector3(0.45f, 0.03f, 0.45f), sd.color);
                    shieldObj.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                }
            }
            var hd = DB.Item(helmetId);
            if (hd != null) helmetObj = GearModel(hd.id, helmet, Quaternion.Euler(0, HelmetYaw, 0), HelmetWidth, true);
            if (helmetObj != null) helmetObj.transform.localPosition = new Vector3(0, HelmetLift, 0);
            if (hd != null && helmetObj == null)
            {
                helmetObj = new GameObject("helmetModel");
                helmetObj.transform.SetParent(helmet, false);
                Res.Prim(PrimitiveType.Sphere, helmetObj.transform, new Vector3(0, 0.15f, -0.01f), new Vector3(0.33f, 0.26f, 0.33f), hd.color);
                Res.Prim(PrimitiveType.Cube, helmetObj.transform, new Vector3(0, 0.32f, 0), new Vector3(0.04f, 0.14f, 0.2f), new Color(0.75f, 0.2f, 0.15f));
            }
            // boty na obě nohy a náramek na obě zápěstí (modely z Blenderu, bez modelu nic)
            var shd = DB.Item(shoesId);
            if (shd != null)
                foreach (var leg in jointed ? new[] { kneeL, kneeR } : new[] { legL, legR })
                {
                    var b = WornBoot(shd.id, leg);
                    if (b != null) wornObjs.Add(b);
                }
            var brd = DB.Item(braceletId);
            if (brd != null)
                foreach (var arm in jointed ? new[] { elbowL, elbowR } : new[] { armL, armR })
                {
                    var b = WornBracelet(brd.id, arm);
                    if (b != null) wornObjs.Add(b);
                }
            // třpyt podle stupně + jen na zbrani (od +1) a zbroji (odlesky od +1, hvězdičky od +4); vidí ho i ostatní hráči
            if (armorSparkleObj) Destroy(armorSparkleObj);
            if (weaponObj != null) ItemSparkle.Attach(weaponObj, weaponPlus, false);
            if (offhandObj != null) ItemSparkle.Attach(offhandObj, weaponPlus, false);
            armorShine = DB.Item(armorId) != null ? armorPlus : 0;
            if (DB.Item(armorId) != null && armorPlus >= 1)
            {
                armorSparkleObj = new GameObject("armorSparkle");
                armorSparkleObj.transform.SetParent(torso, false);
                ItemSparkle.Attach(armorSparkleObj, armorPlus, true);
            }
            var ad = DB.Item(armorId);
            SetArmorColor(ad != null ? ad.color : new Color(0.45f, 0.4f, 0.35f));
            // v0.14.0 (G2): průsvitná koule kolem trupu u +7 až +9 zrušena – zakrývala zbroj; vylepšení ukazuje lesk a jiskry (armorShine, ItemSparkle)
            CollectRenderers();
        }

        // natočení modelů výbavy vůči kloubu (líc štítu míří ven od těla, nánosník helmy dopředu)
        public static float ShieldYaw = 90f, HelmetYaw = 180f, HelmetWidth = 0.4f, HelmetLift = 0.03f;

        /// <summary>
        /// Model helmy/štítu z Resources/Models/Gear. Zmenší se na danou velikost (u helmy šířka, u štítu největší rozměr)
        /// a usadí: helma spodním okrajem na kloub, štít středem do kloubu. Vrací null, když model chybí.
        /// </summary>
        public static GameObject GearModel(string id, Transform parent, Quaternion rot, float size, bool sitOnBase)
        {
            var prefab = Resources.Load<GameObject>("Models/Gear/" + id);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent, false);
            go.name = id;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = rot * go.transform.localRotation;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rs)
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = HumanMat(ms[i] != null ? ms[i].name : "");
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            // rozměry v prostoru kloubu
            Bounds Measure()
            {
                var b = new Bounds();
                bool first = true;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var mb = mf.sharedMesh.bounds;
                    for (int k = 0; k < 8; k++)
                    {
                        var c = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                        var lp = parent.InverseTransformPoint(mf.transform.TransformPoint(c));
                        if (first) { b = new Bounds(lp, Vector3.zero); first = false; } else b.Encapsulate(lp);
                    }
                }
                return b;
            }
            if (sitOnBase)
            {
                // helmy mají v Blenderu stejnou kopuli (průměr okraje 0.318 m) a počátek ve spodním okraji – rohy ani chochol velikost neovlivní
                go.transform.localScale *= size / 0.318f;
                return go;
            }
            var bb = Measure();
            float cur = Mathf.Max(bb.size.x, bb.size.y, bb.size.z);
            if (cur > 0.001f) go.transform.localScale *= size / cur;
            bb = Measure();
            go.transform.localPosition -= bb.center;
            return go;
        }

        /// <summary>Instance modelu z Resources s herními materiály (Col_/Glow_ podle názvu). Null, když model chybí.</summary>
        public static GameObject LoadModel(string path, Transform parent, string name)
        {
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent, false);
            go.name = name;
            go.transform.localPosition = Vector3.zero;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = HumanMat(ms[i] != null ? ms[i].name : "");
                r.sharedMaterials = ms;
            }
            return go;
        }

        /// <summary>Obal modelu v prostoru daného transformu (z vrcholů obalů jednotlivých meshů).</summary>
        public static Bounds LocalBounds(GameObject go, Transform space)
        {
            var b = new Bounds();
            bool first = true;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    var lp = space.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (first) { b = new Bounds(lp, Vector3.zero); first = false; } else b.Encapsulate(lp);
                }
            }
            return b;
        }

        public static float HandWeaponScale = 1f;

        /// <summary>
        /// Zbraň v ruce z modelu Models/Weapons/&lt;id&gt; (Tools/blender/fuanoh_weapons.py: počátek = úchop u záštity, ostří míří nahoru).
        /// Drží se stejně jako dřívější zbraně z primitiv. Od +7 září kovové části. Null, když model chybí.
        /// </summary>
        public static GameObject HandWeapon(ItemDef wd, int plus, Transform hand)
        {
            if (wd == null || Resources.Load<GameObject>("Models/Weapons/" + wd.id) == null) return null;
            var holder = new GameObject("weapon_" + wd.id).transform;
            holder.SetParent(hand, false);
            var go = LoadModel("Models/Weapons/" + wd.id, holder, wd.id);
            go.transform.localScale *= HandWeaponScale;
            switch (wd.weaponKind)
            {
                case 0: // meč míří dopředu, záštita nad pěstí
                    go.transform.localPosition = new Vector3(0, 0.07f, 0);
                    holder.localRotation = Quaternion.Euler(90f, 0, 0);
                    break;
                case 3: // dýka
                    go.transform.localPosition = new Vector3(0, 0.06f, 0);
                    holder.localRotation = Quaternion.Euler(90f, 0, 0);
                    break;
                case 1: // vějíř
                    go.transform.localPosition = new Vector3(0, 0.06f, 0);
                    holder.localRotation = Quaternion.Euler(70f, 0, 0);
                    break;
                case 2: // zvonek: rukojeť v pěsti, zvon nahoře
                    go.transform.localRotation = Quaternion.Euler(180f, 0, 0) * go.transform.localRotation;
                    go.transform.localPosition = new Vector3(0, 0.02f, 0);
                    holder.localRotation = Quaternion.Euler(70f, 0, 0);
                    break;
                case 4: // luk (úchyt bowMount: +Y nahoru, +Z k cíli): ramena svisle, tětiva míří k lučištníkovi, pěst drží rukojeť
                {
                    var b = LocalBounds(go, holder);
                    // tětiva leží na straně, kam obal nepřesahuje rukojeť; otočit ji k -Z (dozadu, k lučištníkovi)
                    bool stringPlusX = b.center.x < 0;
                    go.transform.localRotation = Quaternion.Euler(0, stringPlusX ? 90f : -90f, 0) * go.transform.localRotation;
                    b = LocalBounds(go, holder);
                    // rukojeť = nejvzdálenější bod od tětivy (vpředu) → do pěsti
                    go.transform.localPosition += new Vector3(-b.center.x, -b.center.y, -(b.max.z - 0.03f));
                    break;
                }
            }
            if (plus >= 7)
            {
                float k = 0.4f + (plus - 6) * 0.5f;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        if (ms[i] == null || !ms[i].HasProperty("_BaseColor")) continue;
                        var c = ms[i].GetColor("_BaseColor");
                        if (c.grayscale > 0.45f) ms[i] = Res.Emissive(Color.Lerp(c, new Color(0.6f, 0.8f, 1f), 0.5f), k);
                    }
                    r.sharedMaterials = ms;
                }
            }
            return holder.gameObject;
        }

        GameObject jobObj, jobHeadObj, offhandObj, armorSparkleObj;
        readonly List<GameObject> wornObjs = new List<GameObject>();
        int armorShine;

        /// <summary>Obal vlastních meshů kloubu (bez výbavy) v jeho prostoru – podle toho se usadí boty a náramky.</summary>
        static Bounds PartBounds(Transform pivot)
        {
            var b = new Bounds(); bool first = true;
            foreach (var mf in pivot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.GetComponentInParent<WornGear>() != null) continue;
                if (mf.transform != pivot && mf.transform.parent != pivot) continue;   // jen díl těla, ne zbraň ani štít
                var mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    var lp = pivot.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (first) { b = new Bounds(lp, Vector3.zero); first = false; } else b.Encapsulate(lp);
                }
            }
            return b;
        }

        static GameObject LoadGear(string res, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(res);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent, false);
            go.AddComponent<WornGear>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = HumanMat(ms[i] != null ? ms[i].name : "");
                r.sharedMaterials = ms;
            }
            return go;
        }

        static Bounds GearBounds(GameObject go, Transform space)
        {
            var b = new Bounds(); bool first = true;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    var lp = space.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (first) { b = new Bounds(lp, Vector3.zero); first = false; } else b.Encapsulate(lp);
                }
            }
            return b;
        }

        public static float BootScale = 1.12f, BootWidth = 1.12f, BraceletScale = 1.3f, BraceletUp = 0.17f;

        /// <summary>Jedna bota (Models/Gear/&lt;id&gt;_worn) na chodidlo nohy: špičkou dopředu, podrážkou na zem, o kus větší než chodidlo.</summary>
        GameObject WornBoot(string id, Transform leg)
        {
            var foot = PartBounds(leg);
            var go = LoadGear("Models/Gear/" + id + "_worn", leg);
            if (go == null) return null;
            go.name = id;
            // v Blenderu je počátek pod holení a špička k -X: natočit tak, aby špička mířila dopředu postavy
            var gb = GearBounds(go, leg);
            Vector3 toe = gb.center - go.transform.localPosition; toe.y = 0;
            // klouby mají v klidu stejné osy jako postava, dopředu je +Z (počítá se v klidových osách, i když noha zrovna kráčí)
            if (toe.sqrMagnitude > 1e-6f)
                go.transform.localRotation = Quaternion.FromToRotation(toe.normalized, Vector3.forward) * go.transform.localRotation;
            gb = GearBounds(go, leg);
            // bota musí obalit chodidlo i holeň modelu (ten má vlastní holínky): větší z poměrů délky a šířky
            float len = Mathf.Max(0.05f, gb.size.z), wid = Mathf.Max(0.03f, gb.size.x);
            float footLen = Mathf.Max(0.12f, foot.size.z), footWid = Mathf.Max(0.06f, foot.size.x);
            go.transform.localScale *= Mathf.Max(footLen * BootScale / len, footWid * BootWidth / wid);
            gb = GearBounds(go, leg);
            var pos = go.transform.localPosition;
            pos += new Vector3(foot.center.x - gb.center.x, foot.min.y - 0.005f - gb.min.y, foot.center.z - gb.center.z);
            go.transform.localPosition = pos;
            return go;
        }

        /// <summary>Náramek na zápěstí: prstenec kolem paže kousek nad rukou.</summary>
        GameObject WornBracelet(string id, Transform arm)
        {
            var a = PartBounds(arm);
            var go = LoadGear("Models/Gear/" + id, arm);
            if (go == null) return null;
            go.name = id;
            var gb = GearBounds(go, arm);
            // osa prstence míří podél paže (v Blenderu Z = v Unity Y)
            float ring = Mathf.Max(gb.size.x, gb.size.z);
            float wrist = Mathf.Min(a.size.x, a.size.z);
            if (ring > 0.001f) go.transform.localScale *= wrist * BraceletScale / ring;
            gb = GearBounds(go, arm);
            float y = a.min.y + a.size.y * BraceletUp;
            go.transform.localPosition += new Vector3(a.center.x - gb.center.x, y - gb.center.y, a.center.z - gb.center.z);
            return go;
        }

        static GameObject BuildDagger(Transform hand, Material blade)
        {
            var g = new GameObject("dagger");
            g.transform.SetParent(hand, false);
            Res.Prim(PrimitiveType.Cube, g.transform, new Vector3(0, -0.03f, 0), new Vector3(0.045f, 0.16f, 0.045f), new Color(0.2f, 0.12f, 0.08f));
            Res.Prim(PrimitiveType.Cube, g.transform, new Vector3(0, 0.06f, 0), new Vector3(0.14f, 0.03f, 0.05f), new Color(0.6f, 0.5f, 0.25f));
            Res.Prim(PrimitiveType.Cube, g.transform, new Vector3(0, 0.27f, 0), new Vector3(0.07f, 0.4f, 0.015f), blade);
            Res.MeshObj("tip", Res.Cone(), g.transform, new Vector3(0, 0.47f, 0), new Vector3(0.07f, 0.1f, 0.02f), blade);
            g.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            return g;
        }

        /// <summary>Vzhled podle povolání: šaman má dlouhé vlasy, čelenku a dlouhé roucho.</summary>
        public void SetJob(int job, int gender = 0)
        {
            auraJob = job;   // v0.25.0 (G2): barva záře zbraně +7 / +9
            // model z Blenderu má doplňky povolání v sobě
            if (UseModel(PlayerModelPath(job, gender))) return;
            if (jobObj) Destroy(jobObj);
            if (jobHeadObj) Destroy(jobHeadObj);
            if (job == DB.JobNinja)
            {
                // ninja: maska přes spodní část obličeje, čelenka s cípy, šerpa
                jobHeadObj = new GameObject("ninjaHead");
                jobHeadObj.transform.SetParent(head, false);
                var cloth = new Color(0.12f, 0.12f, 0.16f);
                Res.Prim(PrimitiveType.Cube, jobHeadObj.transform, new Vector3(0, 0.0f, 0.06f), new Vector3(0.3f, 0.14f, 0.2f), cloth);
                Res.Prim(PrimitiveType.Cube, jobHeadObj.transform, new Vector3(0, 0.2f, 0), new Vector3(0.31f, 0.06f, 0.31f), new Color(0.7f, 0.1f, 0.1f));
                for (int s = -1; s <= 1; s += 2)
                {
                    var tail = Res.Prim(PrimitiveType.Cube, jobHeadObj.transform, new Vector3(0.04f * s, 0.12f, -0.22f), new Vector3(0.05f, 0.22f, 0.02f), new Color(0.7f, 0.1f, 0.1f));
                    tail.transform.localRotation = Quaternion.Euler(30f, 0, 15f * s);
                }
                jobObj = new GameObject("ninjaSash");
                jobObj.transform.SetParent(torso, false);
                var sash = Res.Prim(PrimitiveType.Cube, jobObj.transform, new Vector3(0, 0.32f, 0.01f), new Vector3(0.12f, 0.75f, 0.33f), new Color(0.7f, 0.1f, 0.1f));
                sash.transform.localRotation = Quaternion.Euler(0, 0, 35f);
                return;
            }
            if (job == DB.JobSura)
            {
                // sura: rohaté nárameníky, plášť, rudě zářící oči
                jobObj = new GameObject("suraLook");
                jobObj.transform.SetParent(torso, false);
                var horn = Res.Lit(new Color(0.25f, 0.2f, 0.22f));
                for (int s = -1; s <= 1; s += 2)
                {
                    var sp = Res.MeshObj("spike", Res.Cone(), jobObj.transform, new Vector3(0.32f * s, 0.7f, 0), new Vector3(0.1f, 0.25f, 0.1f), horn);
                    sp.transform.localRotation = Quaternion.Euler(0, 0, -30f * s);
                }
                Res.Prim(PrimitiveType.Cube, jobObj.transform, new Vector3(0, 0.05f, -0.2f), new Vector3(0.55f, 1.05f, 0.04f), new Color(0.35f, 0.05f, 0.08f));
                jobHeadObj = new GameObject("suraEyes");
                jobHeadObj.transform.SetParent(head, false);
                var eye = Res.Emissive(new Color(1f, 0.15f, 0.1f), 3f);
                Res.Prim(PrimitiveType.Cube, jobHeadObj.transform, new Vector3(-0.06f, 0.11f, 0.135f), new Vector3(0.045f, 0.03f, 0.02f), eye);
                Res.Prim(PrimitiveType.Cube, jobHeadObj.transform, new Vector3(0.06f, 0.11f, 0.135f), new Vector3(0.045f, 0.03f, 0.02f), eye);
                CollectRenderers();
                return;
            }
            if (job != DB.JobShaman) return;
            jobObj = new GameObject("shamanRobe");
            jobObj.transform.SetParent(torso, false);
            var robe = Res.Prim(PrimitiveType.Cube, jobObj.transform, new Vector3(0, -0.42f, 0), new Vector3(0.56f, 0.7f, 0.36f), new Color(0.55f, 0.15f, 0.2f));
            Res.Prim(PrimitiveType.Cube, jobObj.transform, new Vector3(0, 0.07f, 0), new Vector3(0.55f, 0.08f, 0.35f), new Color(0.9f, 0.75f, 0.3f));
            jobHeadObj = new GameObject("shamanHair");
            jobHeadObj.transform.SetParent(head, false);
            Res.Prim(PrimitiveType.Capsule, jobHeadObj.transform, new Vector3(0, -0.12f, -0.14f), new Vector3(0.24f, 0.3f, 0.12f), new Color(0.1f, 0.07f, 0.06f));
            Res.Prim(PrimitiveType.Cube, jobHeadObj.transform, new Vector3(0, 0.2f, 0.12f), new Vector3(0.26f, 0.04f, 0.04f), new Color(0.9f, 0.75f, 0.3f));
            armorRenderers = new[] { armorRenderers[0], armorRenderers[1], armorRenderers[2], armorRenderers[3], robe.GetComponent<Renderer>() };
            CollectRenderers();
        }

        public void PlaySpin(float duration) { Snapshot(); spinT = 0f; attackDur = duration; attackKind = 3; attackT = 0f; }

        // v0.14.0 (G3): plynulé přechody – nový úder začíná z pózy, ve které postava právě je (konec předchozího úderu),
        // a během prvních BlendIn (podíl délky úderu) do své pózy přejde, místo aby skočil.
        const float BlendIn = 0.16f;
        Quaternion fromArmL, fromArmR, fromTorso, fromElL = Quaternion.identity, fromElR = Quaternion.identity;
        void Snapshot()
        {
            if (armL == null) return;
            fromArmL = armL.localRotation; fromArmR = armR.localRotation; fromTorso = torso.localRotation;
            if (elbowL != null) { fromElL = elbowL.localRotation; fromElR = elbowR.localRotation; }
        }
        public override void PlayAttack(int kind, float duration) { Snapshot(); base.PlayAttack(kind, duration); }

        /// <summary>v0.26.0 (G3): při smrti postava pustí zbraň (meč z ruky, luk z úchytu) – vrátí ji odpojenou od těla.</summary>
        public Transform DetachWeapon()
        {
            Transform w = weaponObj != null ? weaponObj.transform : bowMount != null && bowMount.childCount > 0 ? bowMount.GetChild(0) : null;
            if (w == null) return null;
            w.SetParent(null, true);
            weaponObj = null;
            return w;
        }

        /// <summary>Úchyt luku: dítě kořene postavy (svisle, +Z = směr pohledu), každý snímek se přesune do levé ruky.</summary>
        public Transform BowMount
        {
            get
            {
                if (bowMount == null)
                {
                    bowMount = new GameObject("bowMount").transform;
                    bowMount.SetParent(transform, false);
                    FollowHand();
                }
                return bowMount;
            }
        }

        /// <summary>v0.16.0: jak moc je luk zvednutý ke střelbě (0 = nesený v ruce, 1 = míří) a náklon míření nahoru (stupně).</summary>
        public float bowAimW, bowAimPitch;
        float bowAimSm;

        void FollowHand()
        {
            if (bowMount == null) return;
            var hand = handL != null ? handL : shieldHolder;
            if (hand != null) bowMount.position = hand.position;
            // střelba: ramena svisle (mírně nakloněná), +Z k cíli, celý luk se skloní podle míření
            var aim = transform.rotation * Quaternion.Euler(-bowAimPitch, 0, 0) * Quaternion.Euler(0, 0, 8f);
            // nesení: luk v pěsti napříč předloktím – horní rameno šikmo vpřed, tětiva k tělu, houpe se s paží;
            // spodní rameno odkloněné od nohy ven
            var carry = aim;
            if (elbowL != null && hand != null)
            {
                Vector3 fore = (hand.position - elbowL.position).normalized;        // směr předloktí k pěsti
                Vector3 fwd = transform.forward, up = transform.up, right = transform.right;
                // skoro svisle, horní rameno mírně vpřed, spodní od nohy ven; náklon se houpe s předloktím
                Vector3 axis = (up * 0.93f + fwd * 0.34f + right * 0.1f).normalized;   // vršek k tělu = spodek od nohy ven
                var sway = Quaternion.FromToRotation(-up, fore);
                axis = Quaternion.Slerp(Quaternion.identity, sway, 0.8f) * axis;
                Vector3 face = Vector3.Cross(right, axis);                             // +Z luku: kolmo na ramena ve svislé rovině
                if (face.sqrMagnitude > 1e-4f) carry = Quaternion.LookRotation(face.normalized, axis);
            }
            // plynulý přechod, aby luk při zvednutí neskočil
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.1f);
            bowAimSm = Mathf.Max(bowAimW, Mathf.MoveTowards(bowAimSm, bowAimW, dt * 5f));
            if (!Application.isPlaying) bowAimSm = bowAimW;
            float k = Mathf.SmoothStep(0f, 1f, bowAimSm);
            bowMount.rotation = Quaternion.Slerp(carry, aim, k);
        }

        /// <summary>Luk z primitiv (když chybí model): tětiva vzadu (-Z), ramena se ohýbají dopředu.</summary>
        public static GameObject PrimitiveBow(Transform mount, Material limbs, Color grip)
        {
            var bow = new GameObject("bow").transform;
            bow.SetParent(mount, false);
            Res.Prim(PrimitiveType.Cube, bow, Vector3.zero, new Vector3(0.05f, 0.35f, 0.05f), grip);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var limb = Res.Prim(PrimitiveType.Cube, bow, new Vector3(0, 0.36f * sd, -0.08f), new Vector3(0.04f, 0.4f, 0.04f), limbs);
                limb.transform.localRotation = Quaternion.Euler(25f * sd, 0, 0);
            }
            Res.Prim(PrimitiveType.Cube, bow, new Vector3(0, 0, -0.17f), new Vector3(0.01f, 1.1f, 0.01f), new Color(0.9f, 0.9f, 0.85f));
            return bow.gameObject;
        }

        /// <summary>
        /// Dvoukloubová IK ruky v prostoru trupu: rameno (shoulder), délky paže l1 a předloktí l2, cíl ruky, směr lokte (pole).
        /// Vrací natočení ramene a ohnutí lokte (záporné = předloktí dopředu).
        /// </summary>
        static void SolveArm(Vector3 shoulder, float l1, float l2, Vector3 target, Vector3 pole, out Quaternion upper, out float elbowDeg)
        {
            Vector3 d = target - shoulder;
            float dist = Mathf.Clamp(d.magnitude, 0.05f, l1 + l2 - 0.002f);
            Vector3 dir = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
            float a = Mathf.Acos(Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f));
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();
            Vector3 u = dir * Mathf.Cos(a) + bend * Mathf.Sin(a);
            Vector3 e = shoulder + u * l1;
            Vector3 f = (shoulder + dir * dist - e).normalized;
            Vector3 z = Vector3.ProjectOnPlane(f, u);
            if (z.sqrMagnitude < 1e-6f) z = Vector3.ProjectOnPlane(-bend, u);
            if (z.sqrMagnitude < 1e-6f) z = Vector3.ProjectOnPlane(Vector3.forward, u);
            upper = Quaternion.LookRotation(z.normalized, -u);
            elbowDeg = -Vector3.Angle(u, f);
        }

        float ArmLen(Transform elbow) => elbow != null ? elbow.localPosition.magnitude : 0.32f;
        float ForeLen(Transform hand) => hand != null ? Mathf.Max(0.2f, Mathf.Abs(hand.localPosition.y)) : 0.3f;

        // ---------------------------------------------------------------- kůň
        public QuadrupedRig horse;
        public static float SaddleLift = 1.0f, HorseScale = 1.15f, RiderLegPitch = -35f, RiderLegSpread = 40f;
        public static readonly Color HorseColor = new Color(0.52f, 0.32f, 0.17f);
        /// <summary>v0.27.0: 5 vzhledů koně (Tools/blender/mobs/horses.py) – každý má vlastní srst, sedlo a postroj.</summary>
        public const int HorseLooks = 5;
        public static readonly string[] HorseLookNames = { "Hnědák z Reeky", "Stříbrný bělouš", "Válečný oř", "Pouštní plavák", "Horský fjord" };
        public static string HorseModel(int look) => "Models/Animals/horse_" + (char)('a' + Mathf.Clamp(look, 0, HorseLooks - 1));
        public int horseLook = -1;
        bool horseBraced;

        /// <summary>Jezdec na koni: kůň (Models/Animals/horse_x) se postaví pod postavu, postava se zvedne do sedla.
        /// Jiný vzhled za jízdy = kůň se postaví znovu.</summary>
        public void SetMounted(bool on, int look = 0)
        {
            look = Mathf.Clamp(look, 0, HorseLooks - 1);
            if (on && horse != null && look != horseLook) { Destroy(horse.gameObject); horse = null; }
            if (on == (horse != null)) return;
            if (on)
            {
                horseLook = look;
                horse = QuadrupedRig.Build(transform.parent, ModelKind.Horse, HorseColor, HorseScale, HorseModel(look));
                horse.Rear();
                horse.name = "Horse";
                transform.localPosition = new Vector3(0, SaddleLift, 0);
            }
            else
            {
                Destroy(horse.gameObject);
                horse = null;
                transform.localPosition = Vector3.zero;
            }
        }

        void RiderPose()
        {
            // kůň běží s jezdcem, jezdec sedí: nohy dopředu a do stran, ruce drží otěže, mírné houpání v sedle
            horse.move01 = move01;
            horse.dead = dead;
            if (dead) return;
            // jezdec se houpe s hřbetem koně (ve cvalu se předkloní a zhoupne do kroku)
            body.localPosition = new Vector3(0, 0.95f + horse.saddleBob * HorseScale, 0);
            // v0.27.0: náklon s koněm do zatáček; při úderu ze sedla se trup natočí doprava, ať čepel jde mimo koňskou hlavu
            float atkW = attackT >= 0f ? Mathf.Sin(Mathf.Clamp01(attackT) * Mathf.PI) : 0f;
            if (attackT >= 0f && !horseBraced) { horse.Brace(); horseBraced = true; }   // i u vzdálených hráčů
            else if (attackT < 0f) horseBraced = false;
            body.localRotation = Quaternion.Euler(6f * move01 + horse.saddlePitch * 0.7f, 24f * atkW, -horse.turnRoll * 0.8f);
            legL.localRotation = Quaternion.Euler(RiderLegPitch, 0, -RiderLegSpread);
            legR.localRotation = Quaternion.Euler(RiderLegPitch, 0, RiderLegSpread);
            RobeFollow(RiderLegPitch, RiderLegPitch);
            if (jointed && kneeL != null) { kneeL.localRotation = Quaternion.Euler(55f, 0, 0); kneeR.localRotation = Quaternion.Euler(55f, 0, 0); }
            if (attackT < 0f)
            {
                armL.localRotation = Quaternion.Euler(-25f, 0, -6f);
                armR.localRotation = Quaternion.Euler(-25f, 0, 6f);
                if (jointed && elbowL != null) { elbowL.localRotation = Quaternion.Euler(-45f, 0, 0); elbowR.localRotation = Quaternion.Euler(-45f, 0, 0); }
            }
            FollowHand();
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (horse == null) FollowHand();
            else RiderPose();
            UpdateSkillFx(Time.deltaTime);   // v0.16.0: stopa čepele a aury buffů
        }

        protected override void Animate(float dt)
        {
            bowAimW = 0f; bowAimPitch = 0f;   // nastaví pózy střelby z luku
            if (spinT >= 0f) { spinT += dt / attackDur; if (spinT >= 1f) spinT = -1f; }
            if (dead)
            {
                float f = Mathf.Clamp01(deadT * 3f);
                body.localRotation = Quaternion.Euler(-85f * f, 0, 0);
                body.localPosition = new Vector3(0, Mathf.Lerp(0.95f, 0.2f, f), 0);
                if (jointed && kneeL != null) { kneeL.localRotation = Quaternion.Euler(25f * f, 0, 0); kneeR.localRotation = Quaternion.Euler(10f * f, 0, 0); }
                return;
            }
            float bob = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.06f * move01 + Mathf.Sin(Time.time * 2f) * 0.01f;
            body.localRotation = Quaternion.Euler(move01 * 8f, 0, 0);
            // v0.23.2: v dlouhém rouchu kratší kroky (o 30 %)
            float stride = robeF != null ? 0.7f : 1f;
            float sw = Mathf.Sin(walkPhase) * 35f * move01 * stride;
            float legLX = sw, legRX = -sw;
            // kolena: noha, která jde dozadu a zvedá se, se ohne
            float kneeLX = 4f + Mathf.Max(0f, Mathf.Sin(walkPhase - 1.1f)) * 60f * move01 * stride;
            float kneeRX = 4f + Mathf.Max(0f, Mathf.Sin(walkPhase + Mathf.PI - 1.1f)) * 60f * move01 * stride;
            Quaternion armLRot = Quaternion.Euler(-sw * 0.8f + 10f, 0, -8f);
            // bojový postoj: paže mírně dopředu, předloktí se zbraní míří vpřed
            Quaternion armRRot = Quaternion.Euler(-18f + sw * 0.5f, 0, 10f);
            float elL = -14f - Mathf.Max(0f, sw) * 0.5f, elR = -32f;
            Quaternion torsoRot = Quaternion.identity;
            float lunge = 0f, legLZ = 0f, legRZ = 0f;
            float spinYaw = 0f;   // otočky: točí se celá postava (tělo i s nohama), ne jen trup
            skillSpinYaw = 0f;

            if (attackT >= 0f && attackKind >= SkillKind)
                SkillPose(attackT, ref armLRot, ref armRRot, ref elL, ref elR, ref torsoRot, ref lunge, ref bob, ref legLX, ref legRX, ref kneeLX, ref kneeRX, ref legLZ, ref legRZ);
            else if (attackT >= 0f)
            {
                float t = attackT;
                float wind = Mathf.Clamp01(t / 0.35f);
                float swing = Mathf.Clamp01((t - 0.35f) / 0.4f);
                swing = 1f - (1f - swing) * (1f - swing);
                // výpad: krok vpřed levou nohou a snížení těžiště v okamžiku úderu
                float step = Mathf.Sin(Mathf.Clamp01((t - 0.15f) / 0.75f) * Mathf.PI);
                switch (attackKind >= 4 ? attackKind : attackKind % 4)
                {
                    case 4: // šaman: mávnutí vějířem/zvonkem dopředu
                        armRRot = Quaternion.Slerp(Quaternion.Slerp(armRRot, Quaternion.Euler(-120f, 40f, 40f), wind), Quaternion.Euler(-85f, -15f, -5f), swing);
                        elR = Mathf.Lerp(Mathf.Lerp(elR, -95f, wind), -12f, swing);
                        torsoRot = Quaternion.Euler(0, Mathf.Lerp(Mathf.Lerp(0, 20f, wind), -15f, swing), 0);
                        armLRot = Quaternion.Euler(-30f * wind, 0, -20f);
                        elL = -40f;
                        lunge = step * 0.6f;
                        break;
                    case 5: // šaman: kouzlo – obě ruce nahoru a dopředu, dlaně se otevřou
                        armRRot = Quaternion.Slerp(Quaternion.Euler(-160f, 0, 20f), Quaternion.Euler(-90f, 0, 0f), swing);
                        armLRot = Quaternion.Slerp(Quaternion.Euler(-160f, 0, -20f), Quaternion.Euler(-90f, 0, 0f), swing);
                        elR = elL = Mathf.Lerp(-75f * wind, -8f, swing);
                        torsoRot = Quaternion.Euler(Mathf.Lerp(-8f * wind, 6f, swing), 0, 0);
                        lunge = step * 0.3f;
                        break;
                    case 6: // luk: zvednout, natáhnout tětivu k bradě, vystřelit (t≈0,45), vrátit
                        {
                            float raise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.14f));
                            float draw = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.14f) / 0.28f));
                            float rel = Mathf.Clamp01((t - 0.45f) / 0.07f);
                            float back = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.72f) / 0.28f));
                            float w = raise * (1f - back);
                            bowAimW = w;
                            const float yaw = 40f;   // bokem k cíli, levé rameno vpředu
                            torsoRot = Quaternion.Euler(-3f * draw * w, yaw * w, 0);
                            var inv = Quaternion.Inverse(Quaternion.Euler(0, yaw, 0));
                            // cíle rukou v prostoru těla (boky = 0, +Z k cíli) → do prostoru trupu
                            Vector3 bowHand = new Vector3(0.0f, 0.64f, 0.82f);
                            Vector3 atString = bowHand + new Vector3(0.02f, 0.02f, -0.16f);
                            Vector3 anchor = new Vector3(0.05f, 0.76f, 0.1f);                 // tětiva u brady
                            Vector3 follow = anchor + new Vector3(0.14f, 0.02f, -0.12f);       // po výstřelu ruka odskočí dozadu
                            Vector3 handR = Vector3.Lerp(Vector3.Lerp(atString, anchor, draw), follow, rel);
                            SolveArm(armL.localPosition, ArmLen(elbowL), ForeLen(handL), inv * bowHand, inv * new Vector3(-1f, -0.3f, 0f), out var ikL, out float ikElL);
                            SolveArm(armR.localPosition, ArmLen(elbowR), ForeLen(weaponHolder), inv * handR, inv * new Vector3(1f, 0.15f, -0.7f), out var ikR, out float ikElR);
                            armLRot = Quaternion.Slerp(armLRot, ikL, w);
                            armRRot = Quaternion.Slerp(armRRot, ikR, w);
                            elL = Mathf.Lerp(elL, ikElL, w);
                            elR = Mathf.Lerp(elR, ikElR, w);
                            // rozkročení při střelbě
                            legLX += -10f * w; legRX += 12f * w; kneeLX += 8f * w; kneeRX += 10f * w;
                        }
                        break;
                    case 7: // šaman: široký švih vějířem/zvonem zprava doleva kolem sebe
                        armRRot = Quaternion.Slerp(Quaternion.Slerp(armRRot, Quaternion.Euler(-80f, 95f, 0f), wind), Quaternion.Euler(-80f, -85f, 0f), swing);
                        elR = Mathf.Lerp(Mathf.Lerp(elR, -70f, wind), -15f, swing);
                        torsoRot = Quaternion.Euler(0, Mathf.Lerp(Mathf.Lerp(0, 45f, wind), -55f, swing), 0);
                        armLRot = Quaternion.Euler(-20f, 0, -35f);
                        lunge = step * 0.5f;
                        break;
                    case 8: // šaman: zpětný švih zleva doprava
                        armRRot = Quaternion.Slerp(Quaternion.Slerp(armRRot, Quaternion.Euler(-80f, -80f, 0f), wind), Quaternion.Euler(-80f, 100f, 0f), swing);
                        elR = Mathf.Lerp(Mathf.Lerp(elR, -70f, wind), -15f, swing);
                        torsoRot = Quaternion.Euler(0, Mathf.Lerp(Mathf.Lerp(0, -45f, wind), 55f, swing), 0);
                        armLRot = Quaternion.Euler(-20f, 0, -35f);
                        lunge = step * 0.5f;
                        break;
                    case 9: // šaman: otočka s rozpaženýma rukama
                        armRRot = Quaternion.Euler(-10f, 0, 85f);
                        armLRot = Quaternion.Euler(-10f, 0, -85f);
                        elR = elL = -6f;
                        spinYaw = (Mathf.Lerp(0, -360f, Mathf.SmoothStep(0, 1, t)));
                        break;
                    case 0: // šikmý sek zprava doleva před tělem: nápřah vpravo nahoře, sek končí vpředu vlevo (čepel nejde přes trup)
                        {
                            var mid = Quaternion.Euler(-95f, 5f, 10f);   // v půlce seku ruka natažená přímo dopředu
                            var a0 = Quaternion.Slerp(armRRot, Quaternion.Euler(-110f, 55f, 50f), wind);
                            armRRot = swing < 0.5f ? Quaternion.Slerp(a0, mid, swing * 2f) : Quaternion.Slerp(mid, Quaternion.Euler(-78f, -28f, -12f), (swing - 0.5f) * 2f);
                        }
                        elR = Mathf.Lerp(Mathf.Lerp(elR, -85f, wind), -10f, swing);
                        torsoRot = Quaternion.Euler(0, Mathf.Lerp(Mathf.Lerp(0, 25f, wind), -20f, swing), 0);
                        armLRot = Quaternion.Euler(-25f * wind * (1f - swing) - 10f * swing, 0, -18f);
                        elL = -45f;
                        lunge = step;
                        break;
                    case 1: // zpětný sek
                        {
                            var mid = Quaternion.Euler(-95f, 0f, 5f);
                            var a0 = Quaternion.Slerp(armRRot, Quaternion.Euler(-95f, -30f, -25f), wind);   // nápřah vpředu vlevo (ne přes trup)
                            armRRot = swing < 0.5f ? Quaternion.Slerp(a0, mid, swing * 2f) : Quaternion.Slerp(mid, Quaternion.Euler(-85f, 65f, 45f), (swing - 0.5f) * 2f);
                        }
                        elR = Mathf.Lerp(Mathf.Lerp(elR, -60f, wind), -10f, swing);
                        torsoRot = Quaternion.Euler(0, Mathf.Lerp(Mathf.Lerp(0, -22f, wind), 30f, swing), 0);
                        armLRot = Quaternion.Euler(-15f, 0, -25f);
                        elL = -40f;
                        lunge = step * 0.8f;
                        break;
                    case 2: // úder shora: zbraň za hlavou, pak celým tělem dolů
                        armRRot = Quaternion.Slerp(Quaternion.Slerp(armRRot, Quaternion.Euler(-165f, 0, 18f), wind), Quaternion.Euler(-55f, 0, 6f), swing);
                        elR = Mathf.Lerp(Mathf.Lerp(elR, -95f, wind), -6f, swing);
                        armLRot = Quaternion.Slerp(Quaternion.Slerp(armLRot, Quaternion.Euler(-150f, 0, -10f), wind), Quaternion.Euler(-30f, 0, -15f), swing);
                        elL = Mathf.Lerp(-90f * wind, -30f, swing);
                        torsoRot = Quaternion.Euler(Mathf.Lerp(-10f * wind, 22f, swing), 0, 0);
                        lunge = step * 1.2f;
                        break;
                    case 10: // kovář: buší kladivem – hýbe se jen pravá ruka (nápřah nahoru, úder dolů na kovadlinu)
                        {
                            float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.45f));
                            float hit = Mathf.Clamp01((t - 0.45f) / 0.2f); hit = hit * hit;
                            float back = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.75f) / 0.25f));
                            armRRot = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(-50f, 0, 8f), Quaternion.Euler(-115f, 0, 14f), up), Quaternion.Euler(-45f, 0, 6f), hit), Quaternion.Euler(-50f, 0, 8f), back);
                            elR = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(-60f, -100f, up), -45f, hit), -60f, back);
                            armLRot = Quaternion.Euler(-35f, 0, -12f);   // levá drží kus železa na kovadlině
                            elL = -50f;
                        }
                        break;
                    case 11: // válečník: vodorovný sek nízko kolem sebe s dlouhým výkrokem
                        {
                            var mid = Quaternion.Euler(-88f, 5f, 5f);
                            var a0 = Quaternion.Slerp(armRRot, Quaternion.Euler(-80f, 80f, 30f), wind);
                            armRRot = swing < 0.5f ? Quaternion.Slerp(a0, mid, swing * 2f) : Quaternion.Slerp(mid, Quaternion.Euler(-80f, -70f, 0f), (swing - 0.5f) * 2f);
                        }
                        elR = Mathf.Lerp(Mathf.Lerp(elR, -50f, wind), -8f, swing);
                        torsoRot = Quaternion.Euler(4f * swing, Mathf.Lerp(Mathf.Lerp(0, 40f, wind), -45f, swing), 0);
                        armLRot = Quaternion.Euler(-20f, 0, -40f * swing - 15f);
                        elL = -35f;
                        lunge = step * 0.9f;
                        break;
                    case 12: // ninja: rychlý bod vpřed (nápřah k boku, výpad)
                        armRRot = Quaternion.Slerp(Quaternion.Slerp(armRRot, Quaternion.Euler(-40f, 20f, 25f), wind), Quaternion.Euler(-92f, -5f, 0f), swing);
                        elR = Mathf.Lerp(Mathf.Lerp(elR, -110f, wind), -4f, swing);
                        torsoRot = Quaternion.Euler(0, Mathf.Lerp(Mathf.Lerp(0, 15f, wind), -12f, swing), 0);
                        armLRot = Quaternion.Euler(-50f, 0, -25f);
                        elL = -70f;
                        lunge = step * 1.1f;
                        break;
                    case 13: // ninja: sek zespodu nahoru (z podřepu zleva dole doprava nahoru)
                        armRRot = Quaternion.Slerp(Quaternion.Slerp(armRRot, Quaternion.Euler(-20f, -35f, -10f), wind), Quaternion.Euler(-150f, 40f, 30f), swing);
                        elR = Mathf.Lerp(Mathf.Lerp(elR, -40f, wind), -15f, swing);
                        torsoRot = Quaternion.Euler(Mathf.Lerp(12f * wind, -8f, swing), Mathf.Lerp(-20f * wind, 20f, swing), 0);
                        armLRot = Quaternion.Euler(-35f, 0, -30f);
                        elL = -60f;
                        lunge = step * 0.7f * (1f - swing) + 0.2f * step;
                        break;
                    case 14: // ninja: dokončení – výskok s rychlou otočkou, obě ruce roztažené
                        armRRot = Quaternion.Euler(-85f, 0, 75f);
                        armLRot = Quaternion.Euler(-60f, 0, -70f);
                        elR = -10f; elL = -20f;
                        spinYaw = (Mathf.Lerp(0, -360f, Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.15f) / 0.7f))));
                        bob += Mathf.Sin(Mathf.Clamp01((t - 0.1f) / 0.8f) * Mathf.PI) * 0.2f;
                        kneeLX += 30f * step; kneeRX += 30f * step;
                        break;
                    case 15: // sura: úder dlaní levé ruky (temná energie), meč stažený u boku
                        armRRot = Quaternion.Slerp(armRRot, Quaternion.Euler(-30f, 30f, 20f), Mathf.Max(wind, swing));
                        elR = Mathf.Lerp(elR, -70f, Mathf.Max(wind, swing));
                        armLRot = Quaternion.Slerp(Quaternion.Slerp(armLRot, Quaternion.Euler(-60f, 0f, -30f), wind), Quaternion.Euler(-92f, 15f, 0f), swing);
                        elL = Mathf.Lerp(Mathf.Lerp(elL, -100f, wind), -5f, swing);
                        torsoRot = Quaternion.Euler(0, Mathf.Lerp(Mathf.Lerp(0, -20f, wind), 25f, swing), 0);
                        lunge = step * 0.9f;
                        break;
                    case 16: // sura: dokončení – sek zespodu nad hlavu a hned celou vahou dolů
                        {
                            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.1f) / 0.35f));
                            float slam = Mathf.Clamp01((t - 0.5f) / 0.18f); slam = 1f - (1f - slam) * (1f - slam);
                            armRRot = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Slerp(armRRot, Quaternion.Euler(-25f, -30f, -10f), Mathf.Clamp01(t / 0.1f)), Quaternion.Euler(-165f, 0, 18f), rise), Quaternion.Euler(-50f, 0, 6f), slam);
                            elR = Mathf.Lerp(Mathf.Lerp(-40f, -95f, rise), -6f, slam);
                            armLRot = Quaternion.Slerp(Quaternion.Slerp(armLRot, Quaternion.Euler(-150f, 0, -10f), rise), Quaternion.Euler(-30f, 0, -15f), slam);
                            elL = Mathf.Lerp(-90f * rise, -30f, slam);
                            torsoRot = Quaternion.Euler(Mathf.Lerp(-12f * rise, 25f, slam), 0, 0);
                            lunge = slam * 1.2f * (1f - Mathf.Clamp01((t - 0.8f) / 0.2f));
                        }
                        break;
                    case 17: // šaman: rozmáchnutí obou rukou ze zkřížení před tělem do stran
                        armRRot = Quaternion.Slerp(Quaternion.Slerp(armRRot, Quaternion.Euler(-100f, -40f, 0f), wind), Quaternion.Euler(-70f, 70f, 60f), swing);
                        armLRot = Quaternion.Slerp(Quaternion.Slerp(armLRot, Quaternion.Euler(-100f, 40f, 0f), wind), Quaternion.Euler(-70f, -70f, -60f), swing);
                        elR = elL = Mathf.Lerp(-60f * wind, -10f, swing);
                        torsoRot = Quaternion.Euler(Mathf.Lerp(-5f * wind, 8f, swing), 0, 0);
                        lunge = step * 0.4f;
                        break;
                    case 3: // otočka
                        armRRot = Quaternion.Euler(-90f, 0, 80f);
                        elR = -8f;
                        armLRot = Quaternion.Euler(-20f, 0, -60f);
                        spinYaw = (Mathf.Lerp(0, -360f, Mathf.SmoothStep(0, 1, t)));
                        break;
                }
            }
            if (npcIdle && attackT < 0f) NpcIdlePose(ref armRRot, ref elR, ref torsoRot, ref bob);
            if (lunge > 0f)
            {
                legLX -= 28f * lunge; kneeLX += 22f * lunge;
                legRX += 18f * lunge; kneeRX += 28f * lunge;
                bob -= 0.07f * lunge;
                torsoRot = Quaternion.Euler(6f * lunge, 0, 0) * torsoRot;
            }
            body.localPosition = new Vector3(0, 0.95f + bob, 0);
            if (npcIdle)
            {
                // přenášení váhy: tělo se pomalu nakloní na stranu (o 1 stupeň), hlava se rozhlíží
                float sway = Mathf.Sin(Time.time * 0.42f + npcSeed) * 1.1f;
                body.localRotation = Quaternion.Euler(move01 * 8f, 0, sway);
                legLZ -= sway; legRZ -= sway;   // nohy zůstanou svisle, chodidla se nehýbou
                if (head != null) head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(npcHeadPitch, npcHeadYaw, 0), 1f - Mathf.Exp(-dt * 5f));
            }
            legL.localRotation = Quaternion.Euler(legLX, 0, legLZ);
            legR.localRotation = Quaternion.Euler(legRX, 0, legRZ);
            RobeFollow(legLX, legRX);
            if (skillSpinYaw != 0f) spinYaw = skillSpinYaw;
            if (spinYaw != 0f && attackT >= 0f)
            {
                // celá postava se otočí kolem své osy; trup jen o kousek předbíhá boky, ať to vypadá živě
                float lead = -20f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(attackT));
                body.localRotation = Quaternion.Euler(0, spinYaw - lead, 0) * body.localRotation;
                torsoRot = Quaternion.Euler(0, lead, 0) * torsoRot;
            }
            if (hitT >= 0f) torsoRot *= Quaternion.Euler(-17f * Mathf.Sin(hitT * Mathf.PI), 0, 0);
            float k = 1f - Mathf.Exp(-dt * 25f);
            bool atk = attackT >= 0f;
            float bin = atk ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(attackT / BlendIn)) : 1f;
            bool leftAnim = atk && attackKind >= 4;   // levá ruka se hýbe jen u úderů 4+ (u 0–3 drží postoj)
            armL.localRotation = leftAnim ? Quaternion.Slerp(fromArmL, armLRot, bin) : Quaternion.Slerp(armL.localRotation, armLRot, k);
            armR.localRotation = atk ? Quaternion.Slerp(fromArmR, armRRot, bin) : Quaternion.Slerp(armR.localRotation, armRRot, k);
            torso.localRotation = atk ? Quaternion.Slerp(fromTorso, torsoRot, bin) : hitT >= 0f ? torsoRot : Quaternion.Slerp(torso.localRotation, torsoRot, k);
            if (jointed && elbowL != null)
            {
                elbowL.localRotation = leftAnim ? Quaternion.Slerp(fromElL, Quaternion.Euler(elL, 0, 0), bin) : Quaternion.Slerp(elbowL.localRotation, Quaternion.Euler(elL, 0, 0), k);
                elbowR.localRotation = atk ? Quaternion.Slerp(fromElR, Quaternion.Euler(elR, 0, 0), bin) : Quaternion.Slerp(elbowR.localRotation, Quaternion.Euler(elR, 0, 0), k);
                kneeL.localRotation = Quaternion.Euler(kneeLX, 0, 0);
                kneeR.localRotation = Quaternion.Euler(kneeRX, 0, 0);
            }
            else if (elbowL != null)
            {
                elbowL.localRotation = elbowR.localRotation = kneeL.localRotation = kneeR.localRotation = Quaternion.identity;
            }
            ApplyWrist(dt, atk && attackKind >= SkillKind);
        }
    }

    public partial class HumanoidRig
    {
        /// <summary>v0.21.0 (G2): dýchání, předklon a gesto pravé ruky u NPC (malé úhly, ať nic neprochází tělem).</summary>
        void NpcIdlePose(ref Quaternion armRRot, ref float elR, ref Quaternion torsoRot, ref float bob)
        {
            float t = Time.time + npcSeed;
            float breath = Mathf.Sin(t * 1.6f);
            torsoRot = Quaternion.Euler(npcLean + breath * 0.8f, 0, 0) * torsoRot;
            bob += breath * 0.004f;
            if (npcGesture <= 0.001f) return;
            float w = Mathf.SmoothStep(0f, 1f, npcGesture);
            switch (npcGestureKind)
            {
                case 1:   // obchodník: pravá ruka mírně vpřed, dlaní nahoru („podívej se“)
                    armRRot = Quaternion.Slerp(armRRot, Quaternion.Euler(-40f, -6f, 12f), w);
                    elR = Mathf.Lerp(elR, -58f, w);
                    break;
                case 2:   // kniha / svitek před hrudí
                    armRRot = Quaternion.Slerp(armRRot, Quaternion.Euler(-46f, -14f, 16f), w);
                    elR = Mathf.Lerp(elR, -82f, w);
                    break;
            }
        }
    }

    public class QuadrupedRig : Rig
    {
        void OnDestroy() => RigJobs.Remove(this);

        public Transform body, head, tail;
        public Transform[] legs = new Transform[4];
        float legLen;
        float bodyBaseY = -1f;

        // ---- kůň: krk, holeně, vlastní chůze/cval a klid (jezdec čte saddleBob/saddlePitch)
        public Transform neck;
        public Transform[] shins = new Transform[4];
        internal bool isHorse;
        // v0.23.0: nová zvířata – posun těla (move), čelist, styl útoku podle druhu
        public Transform mover, jaw;
        bool isBeast;
        RigJobs.Style style;
        float seed, gait, move, nextToss = 4f, tossT = -1f, swatT = -1f, nextSwat = 3f;
        /// <summary>Zvednutí a náklon hřbetu koně (m, stupně) – jezdec se houpe s ním.</summary>
        public float saddleBob, saddlePitch;

        // v0.27.0: plnohodnotné animace jezdeckého koně – krok (4 doby) plynule přechází do cvalu, náklon do zatáček,
        // zabrzdění, vzepětí při nasednutí, reakce na úder jezdce a živý klid (dech, přešlapování, hrabání kopytem, ocas).
        float turnLean, lastYaw = float.NaN, prevMove, brakeT = -1f, rearT = -1f, braceT = -1f, pawT = -1f, nextPaw = 7f, idleT;
        /// <summary>Náklon do zatáčky (stupně, + = doprava) – jezdec se naklání s koněm.</summary>
        public float turnRoll;
        /// <summary>Vzepětí (nasednutí, nový kůň).</summary>
        public void Rear() { rearT = 0f; }
        /// <summary>Jezdec útočí ze sedla: kůň skloní hlavu a uhne s ní doleva, ať čepel nejde přes ni.</summary>
        public void Brace() { braceT = 0f; }
        /// <summary>0–1: jak moc kůň právě uhýbá hlavou před úderem jezdce.</summary>
        public float BraceW => braceT < 0f ? 0f : Mathf.Sin(Mathf.Clamp01(braceT) * Mathf.PI) * (braceT < 0.25f ? Mathf.SmoothStep(0, 1, braceT / 0.25f) : 1f);

        void AnimateHorse(float dt)
        {
            if (bodyBaseY < 0f) bodyBaseY = body.localPosition.y;
            if (dead) return;
            move = Mathf.MoveTowards(move, move01, dt * 2.5f);          // plynulý rozjezd i zastavení
            float t = Time.time + seed;
            // ---- zatáčky: rychlost otáčení kořene → náklon těla a krk do zatáčky
            float yaw = transform.eulerAngles.y;
            float yawRate = float.IsNaN(lastYaw) || dt <= 0f ? 0f : Mathf.DeltaAngle(lastYaw, yaw) / dt;
            lastYaw = yaw;
            turnLean = Mathf.Lerp(turnLean, Mathf.Clamp(yawRate * 0.045f, -9f, 9f) * Mathf.Clamp01(move * 1.5f), 1f - Mathf.Exp(-dt * 6f));
            turnRoll = turnLean;
            // ---- zabrzdění: rychlý pokles rychlosti z klusu/cvalu
            if (prevMove - move01 > 0.45f && move > 0.4f) brakeT = 0f;
            prevMove = move01;
            float brake = 0f;
            if (brakeT >= 0f) { brakeT += dt * 2f; brake = Mathf.Sin(Mathf.Clamp01(brakeT) * Mathf.PI); if (brakeT >= 1f) brakeT = -1f; }
            // ---- krok → cval: frekvence a fáze nohou (pořadí: přední L, přední P, zadní L, zadní P)
            float gal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.8f, move));
            float freq = Mathf.Lerp(0.85f, 1.85f, gal) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(move * 3f));
            if (move > 0.01f) gait += dt * freq * Mathf.PI * 2f;
            float[] walkOff = { 0.25f, 0.75f, 0.0f, 0.5f };             // krok: čtyři doby (zadní L, přední L, zadní P, přední P)
            float[] galOff = { 0.6f, 0.1f, 0.5f, 0.0f };              // cval
            float amp = Mathf.Lerp(24f, 36f, gal) * move;
            for (int i = 0; i < 4; i++)
            {
                float th = gait + Mathf.Lerp(walkOff[i], galOff[i], gal) * Mathf.PI * 2f;
                float swing = Mathf.Sin(th) * amp;
                float lift = Mathf.Max(0f, -Mathf.Cos(th)) * move;      // noha jde dopředu = zvednutá a pokrčená
                bool front = i < 2;
                float lx = swing + (front ? -lift * 12f : lift * 8f);
                float sx = front ? lift * Mathf.Lerp(60f, 85f, gal) : -lift * Mathf.Lerp(45f, 65f, gal);
                // zabrzdění: přední nohy se zapřou dopředu, zadní podsunou
                lx += brake * (front ? -14f : 10f);
                legs[i].localRotation = Quaternion.Euler(lx, 0, (i % 2 == 0 ? 1f : -1f) * turnLean * 0.25f);
                shins[i].localRotation = Quaternion.Euler(sx + (front ? 0f : -brake * 12f), 0, 0);
            }
            // ---- klid: odpočívající zadní noha, přešlápnutí a občas hrabání přední nohou
            if (move < 0.05f)
            {
                idleT += dt;
                float rest = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(t * 0.07f, 1f));
                shins[2].localRotation = Quaternion.Euler(-14f * rest, 0, 0);
                legs[2].localRotation = Quaternion.Euler(-4f * rest, 0, 0);
                if (pawT < 0f && idleT > 3f && t > nextPaw && rearT < 0f) { pawT = 0f; nextPaw = t + 9f + Random.value * 10f; }
                if (pawT >= 0f)
                {
                    pawT += dt * 0.8f;
                    float w = Mathf.Sin(Mathf.Clamp01(pawT) * Mathf.PI);
                    float scrape = Mathf.Sin(pawT * Mathf.PI * 6f);
                    legs[1].localRotation = Quaternion.Euler(-18f * w + scrape * 10f * w, 0, 0);
                    shins[1].localRotation = Quaternion.Euler(70f * w - scrape * 15f * w, 0, 0);
                    if (pawT >= 1f) pawT = -1f;
                }
            }
            else { idleT = 0f; pawT = -1f; }
            // ---- hřbet: krok = mírné kývání, cval = houpání; v klidu dech
            float rock = Mathf.Cos(gait) * move;
            float walkBob = Mathf.Abs(Mathf.Sin(gait * 2f)) * 0.018f * move * (1f - gal);
            float breath = Mathf.Sin(t * 1.7f) * 0.006f;
            saddleBob = (Mathf.Sin(gait * 2f) * 0.025f + rock * 0.035f) * move * gal + walkBob + breath;
            saddlePitch = (rock * 6f - move * 2f) * gal + Mathf.Sin(gait * 2f) * 1.2f * move * (1f - gal) + brake * 5f;
            // ---- vzepětí: tělo se zvedne na zadní, přední nohy se skrčí, krk nahoru
            float rear = 0f;
            if (rearT >= 0f) { rearT += dt * 0.9f; rear = Mathf.Sin(Mathf.Clamp01(rearT) * Mathf.PI); rear = rear * rear * (3f - 2f * rear); if (rearT >= 1f) rearT = -1f; }
            if (rear > 0f)
            {
                for (int i = 0; i < 2; i++)
                {
                    float kick = Mathf.Sin(t * 9f + i * 1.7f) * 8f;
                    legs[i].localRotation = Quaternion.Euler(-55f * rear + kick * rear, 0, 0);
                    shins[i].localRotation = Quaternion.Euler(95f * rear, 0, 0);
                }
                for (int i = 2; i < 4; i++) { legs[i].localRotation = Quaternion.Euler(28f * rear, 0, 0); shins[i].localRotation = Quaternion.Euler(-22f * rear, 0, 0); }
                saddlePitch -= 24f * rear;
                saddleBob += 0.32f * rear;
            }
            body.localPosition = new Vector3(0, bodyBaseY + saddleBob, 0);
            body.localRotation = Quaternion.Euler(saddlePitch, Mathf.Sin(gait) * 2f * move * gal, -turnLean);
            // ---- krk a hlava: krok = kývání 2× za krok, cval = proti hřbetu, v klidu rozhlížení a pohození hlavou
            if (tossT < 0f && move < 0.05f && t > nextToss && rearT < 0f) { tossT = 0f; nextToss = t + 6f + Random.value * 8f; }
            float toss = 0f;
            if (tossT >= 0f) { tossT += dt * 1.6f; toss = Mathf.Sin(Mathf.Clamp01(tossT) * Mathf.PI * 2f) * 14f; if (tossT >= 1f) tossT = -1f; }
            float look = Mathf.Sin(t * 0.31f) * 12f * (1f - move) + turnLean * 2.2f;
            float nod = Mathf.Sin(gait * 2f) * 7f * move * (1f - gal);
            if (braceT >= 0f) { braceT += dt * 1.8f; if (braceT >= 1f) braceT = -1f; }
            float bw = BraceW;
            float paw = pawT >= 0f ? Mathf.Sin(Mathf.Clamp01(pawT) * Mathf.PI) : 0f;
            neck.localRotation = Quaternion.Euler(-rock * 9f * gal + move * 8f + nod + Mathf.Sin(t * 0.5f) * 3f * (1f - move) + toss - rear * 28f + brake * -10f + bw * 16f + paw * 10f,
                                                  look - bw * 22f, 0);
            head.localRotation = Quaternion.Euler(rock * 6f * gal - nod * 0.5f - toss * 0.6f + rear * 12f + brake * 8f + bw * 10f, look * 0.6f - bw * 12f, Mathf.Sin(t * 0.23f) * 3f * (1f - move));
            // ---- ocas: ve cvalu vlaje, v kroku se houpe, v klidu plácne po mouše; při vzepětí visí
            if (swatT < 0f && move < 0.05f && t > nextSwat) { swatT = 0f; nextSwat = t + 2.5f + Random.value * 5f; }
            float swat = 0f;
            if (swatT >= 0f) { swatT += dt * 2.2f; swat = Mathf.Sin(Mathf.Clamp01(swatT) * Mathf.PI * 3f) * 30f * (1f - swatT); if (swatT >= 1f) swatT = -1f; }
            tail.localRotation = Quaternion.Euler(-38f * move * gal - 8f * move * (1f - gal) + Mathf.Sin(t * 11f) * 6f * move * gal + rear * 25f,
                                                  Mathf.Sin(t * 1.1f) * 8f * (1f - move) + swat + Mathf.Sin(t * 7f) * 10f * move * gal + Mathf.Sin(gait) * 9f * move * (1f - gal) - turnLean * 2f, 0);
        }

        public static QuadrupedRig Build(Transform parent, ModelKind kind, Color c, float scale, string model = null)
        {
            var root = new GameObject("Quadruped").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;
            var rig = root.gameObject.AddComponent<QuadrupedRig>();
            if (kind == ModelKind.Horse)
            {
                // kůň má krk a dvoudílné nohy (Tools/blender/fuanoh_animals.py → horse)
                var hp = PartsFromModel(root, model ?? "Models/Animals/horse", c, "Body", "Neck", "Head", "Tail", "Leg0", "Leg1", "Leg2", "Leg3", "Shin0", "Shin1", "Shin2", "Shin3");
                if (hp != null)
                {
                    rig.body = hp["Body"];
                    rig.neck = hp["Neck"]; rig.neck.SetParent(rig.body, true);
                    rig.head = hp["Head"]; rig.head.SetParent(rig.neck, true);
                    rig.tail = hp["Tail"]; rig.tail.SetParent(rig.body, true);
                    for (int i = 0; i < 4; i++) { rig.legs[i] = hp["Leg" + i]; rig.shins[i] = hp["Shin" + i]; rig.shins[i].SetParent(rig.legs[i], true); }
                    rig.legLen = rig.legs[0].localPosition.y;
                    rig.isHorse = true;
                    rig.seed = Random.value * 100f;
                    rig.CollectRenderers();
                    return rig;
                }
            }
            // v0.23.0: zvíře s krkem, čelistí a dvoudílnými nohami (Tools/blender/mobs/beasts.py)
            var bp = PartsFromModel(root, model ?? "Models/Animals/" + kind.ToString().ToLower(), c, "Body", "Neck", "Head", "Jaw", "Tail", "Leg0", "Leg1", "Leg2", "Leg3", "Shin0", "Shin1", "Shin2", "Shin3");
            if (bp != null)
            {
                rig.mover = new GameObject("move").transform; rig.mover.SetParent(root, false);
                rig.body = bp["Body"]; rig.body.SetParent(rig.mover, true);
                rig.neck = bp["Neck"]; rig.neck.SetParent(rig.body, true);
                rig.head = bp["Head"]; rig.head.SetParent(rig.neck, true);
                rig.jaw = bp["Jaw"]; rig.jaw.SetParent(rig.head, true);
                rig.tail = bp["Tail"]; rig.tail.SetParent(rig.body, true);
                for (int i = 0; i < 4; i++)
                {
                    rig.legs[i] = bp["Leg" + i]; rig.shins[i] = bp["Shin" + i];
                    rig.legs[i].SetParent(rig.body, true);       // nohy jsou pod tělem – medvěd se zvedne na zadní, tygr skočí i s tlapami
                    rig.shins[i].SetParent(rig.legs[i], true);
                }
                // přední/zadní a levá/pravá podle skutečné polohy (import může zrcadlit osy)
                System.Array.Sort(rig.legs, (a, b) => { float za = root.InverseTransformPoint(a.position).z, zb = root.InverseTransformPoint(b.position).z; return Mathf.Abs(za - zb) > 0.05f ? zb.CompareTo(za) : root.InverseTransformPoint(a.position).x.CompareTo(root.InverseTransformPoint(b.position).x); });
                for (int i = 0; i < 4; i++) rig.shins[i] = rig.legs[i].GetChild(rig.legs[i].childCount - 1);
                rig.legLen = root.InverseTransformPoint(rig.legs[0].position).y;
                rig.isBeast = true;
                rig.seed = Random.value * 100f;
                rig.style = kind == ModelKind.Boar ? RigJobs.Style.Charge : kind == ModelKind.Bear ? RigJobs.Style.Bear : kind == ModelKind.Tiger ? RigJobs.Style.Pounce : RigJobs.Style.Bite;
                rig.CollectRenderers();
                return rig;
            }
            // starší model z Blenderu (Resources/Models/Animals/<druh>.fbx), jinak náhradní zvíře z primitiv
            var parts = PartsFromModel(root, "Models/Animals/" + kind.ToString().ToLower(), c, "Body", "Head", "Tail", "Leg0", "Leg1", "Leg2", "Leg3");
            if (parts != null)
            {
                rig.body = parts["Body"];
                rig.head = parts["Head"]; rig.head.SetParent(rig.body, true);
                rig.tail = parts["Tail"]; rig.tail.SetParent(rig.body, true);
                for (int i = 0; i < 4; i++) rig.legs[i] = parts["Leg" + i];
                rig.legLen = rig.legs[0].localPosition.y;
                rig.CollectRenderers();
                return rig;
            }
            Vector3 bodySize; float legH; Vector3 headSize; float headY; bool tusk = false, stripes = false, ears = true;
            switch (kind)
            {
                case ModelKind.Dog: bodySize = new Vector3(0.45f, 0.42f, 1.0f); legH = 0.45f; headSize = new Vector3(0.32f, 0.32f, 0.45f); headY = 0.25f; break;
                case ModelKind.Boar: bodySize = new Vector3(0.7f, 0.65f, 1.3f); legH = 0.35f; headSize = new Vector3(0.45f, 0.45f, 0.55f); headY = 0.05f; tusk = true; ears = false; break;
                case ModelKind.Bear: bodySize = new Vector3(0.95f, 0.9f, 1.6f); legH = 0.55f; headSize = new Vector3(0.5f, 0.48f, 0.55f); headY = 0.3f; break;
                case ModelKind.Tiger: bodySize = new Vector3(0.6f, 0.55f, 1.6f); legH = 0.55f; headSize = new Vector3(0.45f, 0.42f, 0.45f); headY = 0.25f; stripes = true; break;
                default: bodySize = new Vector3(0.5f, 0.48f, 1.25f); legH = 0.55f; headSize = new Vector3(0.34f, 0.34f, 0.55f); headY = 0.3f; break; // vlk
            }
            rig.legLen = legH;
            rig.body = Res.Pivot("body", root, new Vector3(0, legH + bodySize.y * 0.45f, 0));
            Res.Prim(PrimitiveType.Sphere, rig.body, Vector3.zero, bodySize, c);
            if (stripes)
                for (int i = -2; i <= 2; i++)
                    Res.Prim(PrimitiveType.Cube, rig.body, new Vector3(0, 0.12f, i * 0.25f), new Vector3(bodySize.x * 0.9f, bodySize.y * 0.7f, 0.06f), new Color(0.12f, 0.1f, 0.08f));
            rig.head = Res.Pivot("head", rig.body, new Vector3(0, headY, bodySize.z * 0.48f));
            Res.Prim(PrimitiveType.Sphere, rig.head, new Vector3(0, 0, headSize.z * 0.3f), headSize, c * 1.05f);
            Res.Prim(PrimitiveType.Cube, rig.head, new Vector3(0, -0.05f, headSize.z * 0.75f), new Vector3(headSize.x * 0.5f, headSize.y * 0.4f, headSize.z * 0.5f), c * 0.85f);
            Res.Prim(PrimitiveType.Sphere, rig.head, new Vector3(0, 0, headSize.z), new Vector3(0.08f, 0.07f, 0.06f), new Color(0.05f, 0.05f, 0.05f));
            Res.Prim(PrimitiveType.Sphere, rig.head, new Vector3(-headSize.x * 0.3f, headSize.y * 0.2f, headSize.z * 0.55f), Vector3.one * 0.06f, Res.Emissive(new Color(1f, 0.3f, 0.1f), 1.2f));
            Res.Prim(PrimitiveType.Sphere, rig.head, new Vector3(headSize.x * 0.3f, headSize.y * 0.2f, headSize.z * 0.55f), Vector3.one * 0.06f, Res.Emissive(new Color(1f, 0.3f, 0.1f), 1.2f));
            if (ears)
            {
                var e1 = Res.MeshObj("ear", Res.Cone(), rig.head, new Vector3(-headSize.x * 0.32f, headSize.y * 0.4f, headSize.z * 0.1f), new Vector3(0.12f, 0.2f, 0.08f), Res.Lit(c * 0.9f));
                var e2 = Res.MeshObj("ear", Res.Cone(), rig.head, new Vector3(headSize.x * 0.32f, headSize.y * 0.4f, headSize.z * 0.1f), new Vector3(0.12f, 0.2f, 0.08f), Res.Lit(c * 0.9f));
            }
            if (tusk)
            {
                Res.Prim(PrimitiveType.Cube, rig.head, new Vector3(-0.12f, -0.08f, headSize.z * 0.85f), new Vector3(0.04f, 0.15f, 0.04f), new Color(0.95f, 0.92f, 0.8f)).transform.localRotation = Quaternion.Euler(-30, 0, 0);
                Res.Prim(PrimitiveType.Cube, rig.head, new Vector3(0.12f, -0.08f, headSize.z * 0.85f), new Vector3(0.04f, 0.15f, 0.04f), new Color(0.95f, 0.92f, 0.8f)).transform.localRotation = Quaternion.Euler(-30, 0, 0);
            }
            rig.tail = Res.Pivot("tail", rig.body, new Vector3(0, bodySize.y * 0.2f, -bodySize.z * 0.48f));
            Res.Prim(PrimitiveType.Capsule, rig.tail, new Vector3(0, 0, -0.2f), new Vector3(0.08f, kind == ModelKind.Bear ? 0.08f : 0.25f, 0.08f), c * 0.9f).transform.localRotation = Quaternion.Euler(70, 0, 0);
            float lx = bodySize.x * 0.32f, lz = bodySize.z * 0.32f;
            Vector3[] lp = { new Vector3(-lx, 0, lz), new Vector3(lx, 0, lz), new Vector3(-lx, 0, -lz), new Vector3(lx, 0, -lz) };
            for (int i = 0; i < 4; i++)
            {
                rig.legs[i] = Res.Pivot("leg" + i, root, new Vector3(lp[i].x, legH + 0.05f, lp[i].z));
                Res.Prim(PrimitiveType.Capsule, rig.legs[i], new Vector3(0, -legH * 0.5f, 0), new Vector3(bodySize.x * 0.28f, legH * 0.55f, bodySize.x * 0.28f), c * 0.8f);
            }
            rig.CollectRenderers();
            return rig;
        }

        protected override void Animate(float dt)
        {
            // v0.17.0 (O2): póza se počítá v Burst jobu (RigJobs) – tady jen vstupy
            if (isBeast && RigJobs.Enabled)
            {
                if (RigJobs.Has(this) || RigJobs.Register(this, (transform, RigJobs.Kind.QRoot, legLen), (mover, RigJobs.Kind.BMove, 0f), (body, RigJobs.Kind.BBody, 0f),
                        (neck, RigJobs.Kind.BNeck, 0f), (head, RigJobs.Kind.BHead, 0f), (jaw, RigJobs.Kind.BJaw, 0f), (tail, RigJobs.Kind.BTail, 0f),
                        (legs[0], RigJobs.Kind.BLeg, 0f), (legs[1], RigJobs.Kind.BLeg, 1f), (legs[2], RigJobs.Kind.BLeg, 2f), (legs[3], RigJobs.Kind.BLeg, 3f),
                        (shins[0], RigJobs.Kind.BShin, 0f), (shins[1], RigJobs.Kind.BShin, 1f), (shins[2], RigJobs.Kind.BShin, 2f), (shins[3], RigJobs.Kind.BShin, 3f)))
                { RigJobs.Submit(this, walkPhase, move01, attackT, hitT, deadT, dead, (byte)style, attackKind, attackCount, seed); return; }
            }
            if (isBeast)
            {
                // záloha bez jobů (RigJobs vypnuté): jen chůze a smrt
                transform.localRotation = dead ? Quaternion.Euler(0, 0, 90f * Mathf.Clamp01(deadT * 3f)) : Quaternion.identity;
                transform.localPosition = dead ? new Vector3(0, legLen * 0.6f * Mathf.Clamp01(deadT * 3f), 0) : Vector3.zero;
                float s = Mathf.Sin(walkPhase * 1.3f) * 30f * move01;
                legs[0].localRotation = legs[3].localRotation = Quaternion.Euler(s, 0, 0);
                legs[1].localRotation = legs[2].localRotation = Quaternion.Euler(-s, 0, 0);
                return;
            }
            if (!isHorse && RigJobs.Enabled)
            {
                if (bodyBaseY < 0f && !dead) bodyBaseY = body.localPosition.y;
                if (bodyBaseY >= 0f && (RigJobs.Has(this) || RigJobs.Register(this, (transform, RigJobs.Kind.QRoot, legLen),
                        (legs[0], RigJobs.Kind.QLegA, 0f), (legs[3], RigJobs.Kind.QLegA, 0f), (legs[1], RigJobs.Kind.QLegB, 0f), (legs[2], RigJobs.Kind.QLegB, 0f),
                        (tail, RigJobs.Kind.QTail, 0f), (head, RigJobs.Kind.QHead, 0f), (body, RigJobs.Kind.QBody, bodyBaseY))))
                { RigJobs.Submit(this, walkPhase, move01, attackT, hitT, deadT, dead); return; }
            }
            if (dead)
            {
                float f = Mathf.Clamp01(deadT * 3f);
                transform.localRotation = Quaternion.Euler(0, 0, 90f * f);
                transform.localPosition = new Vector3(0, legLen * 0.6f * f, 0);
                return;
            }
            transform.localRotation = Quaternion.identity;
            transform.localPosition = Vector3.zero;
            if (isHorse) { AnimateHorse(dt); return; }
            float sw = Mathf.Sin(walkPhase * 1.3f) * 40f * move01;
            legs[0].localRotation = Quaternion.Euler(sw, 0, 0);
            legs[3].localRotation = Quaternion.Euler(sw, 0, 0);
            legs[1].localRotation = Quaternion.Euler(-sw, 0, 0);
            legs[2].localRotation = Quaternion.Euler(-sw, 0, 0);
            if (bodyBaseY < 0f) bodyBaseY = body.localPosition.y;
            float bob = Mathf.Abs(Mathf.Sin(walkPhase * 1.3f)) * 0.05f * move01;
            tail.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 6f) * 20f, 0);
            float headPitch = Mathf.Sin(Time.time * 1.5f) * 4f;
            float lunge = 0f;
            if (attackT >= 0f)
            {
                float t = attackT;
                lunge = t < 0.4f ? -t / 0.4f * 0.3f : Mathf.Sin((t - 0.4f) / 0.6f * Mathf.PI) * 0.5f;
                headPitch += t < 0.4f ? -25f * t / 0.4f : Mathf.Lerp(-25f, 20f, (t - 0.4f) / 0.6f);
            }
            if (hitT >= 0f) lunge -= Mathf.Sin(hitT * Mathf.PI) * 0.32f;
            body.localPosition = new Vector3(0, bodyBaseY + bob, lunge);
            head.localRotation = Quaternion.Euler(headPitch, 0, 0);
        }
    }

    public class ApeRig : Rig
    {
        public Transform body, armL, armR, legL, legR, head;
        float bodyBaseY = -1f;

        public static ApeRig Build(Transform parent, Color c, float scale, string model = "Models/Animals/ape")
        {
            var root = new GameObject("Ape").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;
            var rig = root.gameObject.AddComponent<ApeRig>();
            var parts = PartsFromModel(root, model, c, "Body", "Head", "ArmL", "ArmR", "LegL", "LegR");
            if (parts != null)
            {
                rig.body = parts["Body"];
                foreach (var n in new[] { "Head", "ArmL", "ArmR", "LegL", "LegR" }) parts[n].SetParent(rig.body, true);
                rig.head = parts["Head"]; rig.armL = parts["ArmL"]; rig.armR = parts["ArmR"]; rig.legL = parts["LegL"]; rig.legR = parts["LegR"];
                // levá/pravá podle skutečné polohy (import může zrcadlit osu X)
                if (rig.armL.localPosition.x > rig.armR.localPosition.x) { var t = rig.armL; rig.armL = rig.armR; rig.armR = t; }
                if (rig.legL.localPosition.x > rig.legR.localPosition.x) { var t = rig.legL; rig.legL = rig.legR; rig.legR = t; }
                rig.CollectRenderers();
                return rig;
            }
            rig.body = Res.Pivot("body", root, new Vector3(0, 1.0f, 0));
            Res.Prim(PrimitiveType.Sphere, rig.body, new Vector3(0, 0.35f, 0.1f), new Vector3(1.1f, 1.1f, 0.85f), c);
            Res.Prim(PrimitiveType.Sphere, rig.body, new Vector3(0, 0.3f, 0.38f), new Vector3(0.7f, 0.7f, 0.3f), c * 1.25f);
            rig.head = Res.Pivot("head", rig.body, new Vector3(0, 0.95f, 0.25f));
            Res.Prim(PrimitiveType.Sphere, rig.head, Vector3.zero, new Vector3(0.5f, 0.45f, 0.5f), c * 0.9f);
            Res.Prim(PrimitiveType.Sphere, rig.head, new Vector3(-0.1f, 0.05f, 0.22f), Vector3.one * 0.08f, Res.Emissive(new Color(1f, 0.2f, 0.05f), 2f));
            Res.Prim(PrimitiveType.Sphere, rig.head, new Vector3(0.1f, 0.05f, 0.22f), Vector3.one * 0.08f, Res.Emissive(new Color(1f, 0.2f, 0.05f), 2f));
            // kamenné hroty na zádech
            for (int i = 0; i < 4; i++)
                Res.MeshObj("spike", Res.Cone(), rig.body, new Vector3((i - 1.5f) * 0.22f, 0.8f, -0.2f), new Vector3(0.2f, 0.45f, 0.2f), Res.Lit(new Color(0.3f, 0.3f, 0.32f)));
            rig.armL = Res.Pivot("armL", rig.body, new Vector3(-0.6f, 0.65f, 0.1f));
            Res.Prim(PrimitiveType.Capsule, rig.armL, new Vector3(0, -0.55f, 0), new Vector3(0.32f, 0.6f, 0.32f), c * 0.95f);
            Res.Prim(PrimitiveType.Sphere, rig.armL, new Vector3(0, -1.15f, 0), Vector3.one * 0.38f, c * 0.8f);
            rig.armR = Res.Pivot("armR", rig.body, new Vector3(0.6f, 0.65f, 0.1f));
            Res.Prim(PrimitiveType.Capsule, rig.armR, new Vector3(0, -0.55f, 0), new Vector3(0.32f, 0.6f, 0.32f), c * 0.95f);
            Res.Prim(PrimitiveType.Sphere, rig.armR, new Vector3(0, -1.15f, 0), Vector3.one * 0.38f, c * 0.8f);
            rig.legL = Res.Pivot("legL", rig.body, new Vector3(-0.3f, -0.1f, 0));
            Res.Prim(PrimitiveType.Capsule, rig.legL, new Vector3(0, -0.45f, 0), new Vector3(0.3f, 0.45f, 0.3f), c * 0.85f);
            rig.legR = Res.Pivot("legR", rig.body, new Vector3(0.3f, -0.1f, 0));
            Res.Prim(PrimitiveType.Capsule, rig.legR, new Vector3(0, -0.45f, 0), new Vector3(0.3f, 0.45f, 0.3f), c * 0.85f);
            rig.CollectRenderers();
            return rig;
        }

        void OnDestroy() => RigJobs.Remove(this);

        protected override void Animate(float dt)
        {
            if (bodyBaseY < 0f) bodyBaseY = body.localPosition.y;
            // v0.17.0 (O2): póza v Burst jobu (RigJobs)
            if (RigJobs.Enabled && (RigJobs.Has(this) || RigJobs.Register(this, (body, RigJobs.Kind.ABody, bodyBaseY),
                    (legL, RigJobs.Kind.ALegL, 0f), (legR, RigJobs.Kind.ALegR, 0f), (armL, RigJobs.Kind.AArmL, 0f), (armR, RigJobs.Kind.AArmR, 0f))))
            { RigJobs.Submit(this, walkPhase, move01, attackT, hitT, deadT, dead, 0, attackKind, attackCount, 0f); return; }
            if (dead)
            {
                float f = Mathf.Clamp01(deadT * 2f);
                body.localRotation = Quaternion.Euler(-80f * f, 0, 0);
                body.localPosition = new Vector3(0, Mathf.Lerp(bodyBaseY, bodyBaseY * 0.45f, f), 0);
                return;
            }
            float sw = Mathf.Sin(walkPhase * 0.8f) * 30f * move01;
            legL.localRotation = Quaternion.Euler(sw, 0, 0);
            legR.localRotation = Quaternion.Euler(-sw, 0, 0);
            float aL = -sw - 10f, aR = sw - 10f;
            float bodyPitch = 15f + move01 * 10f;
            if (attackT >= 0f)
            {
                float t = attackT;
                float up = t < 0.5f ? t / 0.5f : 1f - (t - 0.5f) / 0.5f;
                float a = t < 0.5f ? Mathf.Lerp(0, -170f, t / 0.5f) : Mathf.Lerp(-170f, -20f, (t - 0.5f) / 0.5f * 2f);
                aL = aR = a;
                bodyPitch = t < 0.5f ? Mathf.Lerp(15f, -10f, up) : Mathf.Lerp(-10f, 35f, Mathf.Clamp01((t - 0.5f) * 4f));
            }
            armL.localRotation = Quaternion.Euler(aL, 0, 0);
            armR.localRotation = Quaternion.Euler(aR, 0, 0);
            body.localRotation = Quaternion.Euler(bodyPitch, 0, 0);
            body.localPosition = new Vector3(0, bodyBaseY + Mathf.Abs(Mathf.Sin(walkPhase * 0.8f)) * 0.08f * move01, 0);
        }
    }

    /// <summary>v0.29.0 (L2): vznášející se bytosti – duch (Models/Animals/ghost: roucho s cípy) a bludička (svítící koule s jiskrami).</summary>
    public class FloatRig : Rig
    {
        Transform body, head, armL, armR;
        readonly Transform[] tails = new Transform[3];
        readonly Transform[] sparks = new Transform[5];
        float baseY, seed;
        bool wisp;

        public static FloatRig Build(Transform parent, Color c, float scale, bool wisp)
        {
            var root = new GameObject(wisp ? "Wisp" : "Ghost").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;
            var rig = root.gameObject.AddComponent<FloatRig>();
            rig.wisp = wisp; rig.seed = Random.value * 20f;
            var parts = wisp ? null : PartsFromModel(root, "Models/Animals/ghost", c, "Body", "Head", "ArmL", "ArmR", "Tail0", "Tail1", "Tail2");
            if (parts != null)
            {
                rig.body = parts["Body"]; rig.head = parts["Head"]; rig.armL = parts["ArmL"]; rig.armR = parts["ArmR"];
                foreach (var n in new[] { "Head", "ArmL", "ArmR", "Tail0", "Tail1", "Tail2" }) parts[n].SetParent(rig.body, true);
                for (int i = 0; i < 3; i++) rig.tails[i] = parts["Tail" + i];
            }
            else
            {
                rig.body = Res.Pivot("body", root, new Vector3(0, 1.25f, 0));
                rig.head = Res.Pivot("head", rig.body, Vector3.zero);
                Res.Prim(PrimitiveType.Sphere, rig.head, Vector3.zero, Vector3.one * 0.34f, Res.Emissive(Color.Lerp(c, Color.white, 0.55f), 3f));
                Res.Prim(PrimitiveType.Sphere, rig.head, Vector3.zero, Vector3.one * 0.7f, Res.Transparent(new Color(c.r, c.g, c.b, 0.3f)));
                Res.Prim(PrimitiveType.Sphere, rig.head, Vector3.zero, Vector3.one * 1.15f, Res.Transparent(new Color(c.r, c.g, c.b, 0.12f)));
                for (int i = 0; i < rig.sparks.Length; i++)
                    rig.sparks[i] = Res.Prim(PrimitiveType.Sphere, rig.body, Vector3.zero, Vector3.one * (0.07f + (i % 3) * 0.025f), Res.Emissive(c, 2.6f)).transform;
            }
            rig.baseY = rig.body.localPosition.y;
            rig.CollectRenderers();
            return rig;
        }

        protected override void Animate(float dt)
        {
            float t = Time.time + seed;
            if (dead)
            {
                // duch se stočí k zemi, bludička zhasne
                float f = Mathf.Clamp01(deadT * 1.4f);
                body.localPosition = new Vector3(0, Mathf.Lerp(baseY, baseY * 0.25f, f), 0);
                if (wisp) body.localScale = Vector3.one * Mathf.Max(0.05f, 1f - f); else body.localRotation = Quaternion.Euler(-55f * f, 40f * f, 0);
                return;
            }
            float atk = attackT >= 0f ? Mathf.Sin(Mathf.Clamp01(attackT) * Mathf.PI) : 0f;
            body.localPosition = new Vector3(Mathf.Sin(t * 0.9f) * 0.06f, baseY + Mathf.Sin(t * 1.7f) * 0.12f + atk * 0.15f, wisp ? atk * 0.5f : atk * 0.25f);
            if (wisp)
            {
                head.localScale = Vector3.one * (1f + Mathf.Sin(t * 5f) * 0.06f + atk * 0.5f);
                for (int i = 0; i < sparks.Length; i++)
                {
                    float a = t * (1.6f + i * 0.35f) * (i % 2 == 0 ? 1f : -1f) + i * 1.3f, r = 0.45f + 0.12f * Mathf.Sin(t * 2f + i) + atk * 0.35f;
                    sparks[i].localPosition = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a * 0.7f + i) * 0.35f, Mathf.Sin(a) * r);
                }
                return;
            }
            body.localRotation = Quaternion.Euler(6f + move01 * 20f - atk * 14f, Mathf.Sin(t * 0.8f) * 5f, Mathf.Sin(t * 1.1f) * 3f);
            head.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 5f - move01 * 12f, Mathf.Sin(t * 0.6f) * 12f * (1f - move01), 0);
            float arm = attackT >= 0f ? (attackT < 0.5f ? Mathf.Lerp(-20f, -150f, attackT * 2f) : Mathf.Lerp(-150f, 10f, Mathf.Clamp01((attackT - 0.5f) * 3f))) : -18f + Mathf.Sin(t * 1.4f) * 8f - move01 * 25f;
            armL.localRotation = Quaternion.Euler(arm, 0, -8f); armR.localRotation = Quaternion.Euler(arm + Mathf.Sin(t) * 5f, 0, 8f);
            for (int i = 0; i < 3; i++) tails[i].localRotation = Quaternion.Euler(move01 * 28f + Mathf.Sin(t * 2.1f + i * 1.7f) * 12f, 0, Mathf.Sin(t * 1.6f + i * 2.3f) * 14f);
        }
    }

    public class MetinRig : Rig
    {
        Transform stone;
        readonly List<Transform> floats = new List<Transform>();
        readonly List<Vector3> floatBase = new List<Vector3>();

        /// <summary>Barva záře run pro jednotlivé kameny (modely z Tools/blender/fuanoh_stones.py).</summary>
        static readonly Dictionary<string, Color> GlowColors = new Dictionary<string, Color>
        {
            { "metin_sorrow", new Color(0.35f, 0.7f, 1f) },
            { "metin_combat", new Color(1f, 0.28f, 0.08f) },
            { "metin_battle", new Color(0.45f, 0.9f, 1f) },
            { "metin_greed", new Color(1f, 0.78f, 0.15f) },
            { "metin_black", new Color(1f, 0.42f, 0.08f) },
            { "metin_darkness", new Color(0.72f, 0.35f, 1f) },
            { "metin_jealousy", new Color(0.4f, 1f, 0.3f) },
            { "metin_war", new Color(1f, 0.55f, 0.15f) },
            { "metin_blood", new Color(1f, 0.12f, 0.1f) },
            { "metin_ruin", new Color(0.7f, 1f, 0.2f) },
            { "metin_curse", new Color(0.85f, 0.3f, 1f) },
            { "metin_ash", new Color(1f, 0.45f, 0.1f) },
            { "metin_temple", new Color(1f, 0.62f, 0.22f) },
            { "metin_whisper", new Color(0.45f, 1f, 0.8f) },
            { "metin_roots", new Color(1f, 0.72f, 0.25f) },
        };

        public static MetinRig Build(Transform parent, Color c, float scale, string id = null)
        {
            var root = new GameObject("FuanohStone").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;
            var rig = root.gameObject.AddComponent<MetinRig>();
            rig.stone = Res.Pivot("stone", root, new Vector3(0, 0, 0));
            var model = id != null ? Resources.Load<GameObject>("Models/Stones/" + id) : null;
            if (model != null && rig.BuildFromModel(model, c, GlowColors.TryGetValue(id, out var g) ? g : new Color(1f, 0.55f, 0.15f)))
            {
                rig.CollectRenderers();
                return rig;
            }
            // náhradní kámen z kostek (když model chybí)
            var main = Res.Prim(PrimitiveType.Cube, rig.stone, new Vector3(0, 2.0f, 0), new Vector3(1.5f, 4f, 1.5f), Res.Lit(c, 0.5f));
            main.transform.localRotation = Quaternion.Euler(4f, 45f, 3f);
            var top = Res.Prim(PrimitiveType.Cube, rig.stone, new Vector3(0, 4.1f, 0), new Vector3(1.05f, 1.05f, 1.05f), Res.Lit(c * 0.9f, 0.5f));
            top.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            var glow = Res.Emissive(new Color(1f, 0.55f, 0.15f), 3f);
            for (int side = 0; side < 4; side++)
            {
                var face = Res.Pivot("face", main.transform, Vector3.zero);
                face.localRotation = Quaternion.Euler(0, side * 90f, 0);
                for (int i = 0; i < 5; i++)
                {
                    // „runy“ – tenké svítící čárky
                    float y = -0.35f + i * 0.17f;
                    var r = Res.Prim(PrimitiveType.Cube, face, new Vector3((i % 2 == 0 ? -0.1f : 0.12f), y, 0.505f), new Vector3(i % 2 == 0 ? 0.35f : 0.15f, 0.025f, 0.01f), glow);
                    r.transform.localRotation = Quaternion.Euler(0, 0, i * 25f);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                Res.Prim(PrimitiveType.Sphere, root, new Vector3(Mathf.Cos(a) * 1.3f, 0.1f, Mathf.Sin(a) * 1.3f), new Vector3(0.6f, 0.4f, 0.5f), new Color(0.35f, 0.32f, 0.3f));
            }
            rig.CollectRenderers();
            return rig;
        }

        protected override void Animate(float dt)
        {
            if (dead)
            {
                float f = Mathf.Clamp01(deadT * 1.5f);
                stone.localScale = new Vector3(1f, 1f - f * 0.9f, 1f);
                return;
            }
            float shake = hitT >= 0f ? Mathf.Sin(hitT * 40f) * 0.03f : 0f;
            stone.localPosition = new Vector3(shake, 0, 0);
            // úlomky pomalu krouží kolem kamene a pohupují se
            float tm = Time.time;
            for (int i = 0; i < floats.Count; i++)
            {
                Vector3 b = floatBase[i];
                float ang = tm * 0.5f;
                floats[i].localPosition = Quaternion.Euler(0, ang * Mathf.Rad2Deg, 0) * new Vector3(b.x, 0, b.z) + Vector3.up * (b.y + Mathf.Sin(tm * 1.6f + i * 1.3f) * 0.15f);
                floats[i].Rotate(0, 60f * Time.deltaTime, 0, Space.Self);
            }
        }

        /// <summary>Kámen z modelu z Blenderu: materiály Rock/Glow/Base se nahradí herními.</summary>
        bool BuildFromModel(GameObject model, Color rockColor, Color glowColor)
        {
            var go = Instantiate(model, stone, false);
            go.name = "model";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            // materiály z fuanoh_stones.py (remaster v0.21.1): Rock / Dark / Light / Glow / Base / Metal / Wood / Bone
            var rock = Res.Lit(rockColor, 0.35f);
            var dark = Res.Lit(rockColor * 0.5f, 0.3f);
            var light = Res.Lit(new Color(Mathf.Min(1f, rockColor.r * 1.35f + 0.07f), Mathf.Min(1f, rockColor.g * 1.35f + 0.07f), Mathf.Min(1f, rockColor.b * 1.35f + 0.07f)), 0.4f);
            var glow = Res.Emissive(glowColor, 1.1f);
            var rubble = Res.Lit(new Color(0.36f, 0.34f, 0.31f));
            var metal = Res.Lit(new Color(0.42f, 0.34f, 0.24f), 0.6f);
            var wood = Res.Lit(new Color(0.34f, 0.23f, 0.14f));
            var bone = Res.Lit(new Color(0.84f, 0.79f, 0.66f), 0.4f);
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : "";
                    mats[i] = n.StartsWith("Glow") ? glow : n.StartsWith("Base") ? rubble : n.StartsWith("Dark") ? dark
                            : n.StartsWith("Light") ? light : n.StartsWith("Metal") ? metal : n.StartsWith("Wood") ? wood
                            : n.StartsWith("Bone") ? bone : rock;
                }
                r.sharedMaterials = mats;
                any = true;
                if (r.name.StartsWith("Float"))
                {
                    floats.Add(r.transform);
                    floatBase.Add(r.transform.localPosition);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            if (!any) Destroy(go);
            return any;
        }
    }
}
