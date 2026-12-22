using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.15.0 (O5/O8): mapy leží vedle sebe po 1000 m a dřív se kreslily (resp. procházely ořezem kamery a stínů) všechny najednou.
    /// Po stavbě světa se statické renderery rozdělí podle mapy a ty z map, na kterých hráč není, se vypnou přes
    /// forceRenderingOff (nesahá na enabled, takže nekoliduje s ničím, co renderery zapíná a vypíná samo).
    /// </summary>
    public static class MapCulling
    {
        static readonly List<Renderer>[] perMap = new List<Renderer>[12];
        static int shownMap = -1;
        public static int Hidden { get; private set; }
        public static bool Enabled = true;
        public static int Total { get; private set; }

        public static int MapOf(Vector3 p) => Mathf.Clamp(Mathf.RoundToInt(p.x / WorldMap.MapSpacing), 0, perMap.Length - 1);

        public static void Collect(Transform world)
        {
            for (int i = 0; i < perMap.Length; i++) perMap[i] = new List<Renderer>();
            Total = 0;
            foreach (var r in world.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                perMap[MapOf(r.bounds.center)].Add(r);
                Total++;
            }
            shownMap = -1;
        }

        /// <summary>Volá World.UpdateLod (4× za sekundu); přepíná jen při změně mapy.</summary>
        public static void Show(int map)
        {
            if (!Enabled || map == shownMap || perMap[0] == null) return;
            shownMap = map;
            Hidden = 0;
            for (int i = 0; i < perMap.Length; i++)
            {
                bool off = i != map;
                foreach (var r in perMap[i])
                {
                    if (r == null) continue;
                    r.forceRenderingOff = off;
                    if (off) Hidden++;
                }
            }
        }
    }
}
