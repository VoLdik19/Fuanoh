using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace M2
{
    /// <summary>
    /// Úspora dat v síti (O12, v0.14.0):
    /// 1) dlouhé řádky se komprimují (Deflate + Base64, začínají znakem '~'),
    /// 2) stav monster má místo JSON kompaktní textový zápis „F|id,def,x,y,z,r,hp,anim,d;…“.
    /// Funguje stejně přes TCP i přes relay (relay jen přeposílá text).
    /// </summary>
    public static class NetCodec
    {
        public const int PackMin = 400;   // kratší řádky se nevyplatí komprimovat
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Pack(string line)
        {
            if (line.Length < PackMin) return line;
            var raw = Encoding.UTF8.GetBytes(line);
            using (var ms = new MemoryStream(raw.Length / 3 + 16))
            {
                using (var ds = new DeflateStream(ms, CompressionLevel.Fastest, true)) ds.Write(raw, 0, raw.Length);
                if (ms.Length * 4 / 3 + 1 >= raw.Length) return line;   // nezmenšilo se (už komprimovaná nebo náhodná data)
                return "~" + Convert.ToBase64String(ms.GetBuffer(), 0, (int)ms.Length);
            }
        }

        /// <summary>Rozbalí '~' řádek; maxBytes chrání proti „zip bombě“. Při chybě vrátí null.</summary>
        public static string Unpack(string line, int maxBytes)
        {
            if (line.Length == 0 || line[0] != '~') return line;
            try
            {
                var packed = Convert.FromBase64String(line.Substring(1));
                using (var ds = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress))
                using (var outMs = new MemoryStream(packed.Length * 4))
                {
                    var buf = new byte[16384];
                    int n;
                    while ((n = ds.Read(buf, 0, buf.Length)) > 0)
                    {
                        outMs.Write(buf, 0, n);
                        if (outMs.Length > maxBytes) return null;
                    }
                    return Encoding.UTF8.GetString(outMs.GetBuffer(), 0, (int)outMs.Length);
                }
            }
            catch { return null; }
        }

        static string F(float v) => v.ToString("0.##", Inv);

        public static string EncodeMobs(MobsMsg m)
        {
            var sb = new StringBuilder(16 + m.list.Length * 40);
            sb.Append(m.full ? '1' : '0').Append('|');
            for (int i = 0; i < m.list.Length; i++)
            {
                var s = m.list[i];
                if (i > 0) sb.Append(';');
                sb.Append(s.id).Append(',').Append(s.def).Append(',').Append(F(s.x)).Append(',').Append(F(s.y)).Append(',').Append(F(s.z))
                  .Append(',').Append(Math.Round(s.r)).Append(',').Append(s.hp).Append(',').Append(s.anim).Append(',').Append(s.dead ? '1' : '0');
            }
            return sb.ToString();
        }

        public static MobsMsg DecodeMobs(string s)
        {
            var m = new MobsMsg { full = s.Length > 0 && s[0] == '1' };
            int bar = s.IndexOf('|');
            string body = bar >= 0 ? s.Substring(bar + 1) : "";
            if (body.Length == 0) { m.list = new MobNet[0]; return m; }
            var parts = body.Split(';');
            var list = new MobNet[parts.Length];
            int n = 0;
            foreach (var p in parts)
            {
                var f = p.Split(',');
                if (f.Length < 9) continue;
                var mn = new MobNet { def = f[1], anim = 0 };
                int.TryParse(f[0], out mn.id);
                float.TryParse(f[2], NumberStyles.Float, Inv, out mn.x);
                float.TryParse(f[3], NumberStyles.Float, Inv, out mn.y);
                float.TryParse(f[4], NumberStyles.Float, Inv, out mn.z);
                float.TryParse(f[5], NumberStyles.Float, Inv, out mn.r);
                int.TryParse(f[6], out mn.hp);
                int.TryParse(f[7], out mn.anim);
                mn.dead = f[8] == "1";
                list[n++] = mn;
            }
            if (n < list.Length) Array.Resize(ref list, n);
            m.list = list;
            return m;
        }
    }
}
