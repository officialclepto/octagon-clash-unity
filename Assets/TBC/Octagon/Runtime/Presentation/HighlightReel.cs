using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: a moment of a fight kept for its highlights: about four seconds of both fighters as they were drawn (every recorded
    /// tick, and the ground position when they were on the mat), what it was and when. The faces are one picture per moment, taken when
    /// it was kept (a cut opened later in the fight does not show in round one).
    /// </summary>
    public sealed class HighlightMoment
    {
        public string kind = "", title = "";
        /// <summary>The round, and the seconds gone in it at the moment itself (counted as the result's time is: "ROUND 1 · 0:36").</summary>
        public int round;
        public float time;
        /// <summary>How good a moment it is (the finish 100, a knockdown 80, a big counter 40-60...).</summary>
        public int score;
        /// <summary>The frame of the moment itself (it plays slowest there), who did it, the tick of the fight it happened on.</summary>
        public int hit, attacker = -1, at;
        public bool finish;
        /// <summary>The blow, to be heard and seen again at <see cref="hit"/>.</summary>
        public bool hasBlow;
        public FightEvent blow;
        public FighterState[] a, b;
        public GroundState[] ground;

        public int Frames => a != null ? a.Length : 0;

        /// <summary>"ROUND 2 · 1:34 · KNOCKDOWN · LEFT HOOK".</summary>
        public string Line
        {
            get
            {
                int s = Mathf.Max(0, Mathf.CeilToInt(time));
                return "ROUND " + round + "  ·  " + (s / 60) + ":" + (s % 60).ToString("00") + "  ·  " + title;
            }
        }

        /// <summary>The pace of the playback at a frame: slow around the moment itself, a little under real time away from it.</summary>
        public static float Speed(float frame, int hit) => Mathf.Lerp(.3f, .9f, Mathf.SmoothStep(0f, 1f, (Mathf.Abs(frame - hit) - 6f) / 30f));

        /// <summary>About how long it plays, in seconds.</summary>
        public float Seconds
        {
            get
            {
                float t = 0f;
                for (float f = 0; f < Frames - 1; ) { float v = Speed(f, hit); f += v * 2f; t += FightSim.Dt * 2f; }
                return t;
            }
        }
    }

    /// <summary>Build 014: the highlights of one fight (20 to 30 seconds), and how they are kept on the device for the career.</summary>
    public sealed class HighlightReel
    {
        /// <summary>The fighters' ids (red corner, blue corner) and a title ("CLEPTO vs TP").</summary>
        public string a = "", b = "", title = "";
        public readonly List<HighlightMoment> moments = new List<HighlightMoment>();

        public float Seconds { get { float s = 0f; foreach (var m in moments) s += m.Seconds; return s; } }

        // ------------------------------------------------------------------ saving
        // A gzip file: a header naming every field written (so a later build reads what it still has and skips the rest), then each
        // moment, its frames as 32-bit values, each one XORed with the same value in the frame before (what does not move is zero).

        const int Magic = 0x4C48434F; // "OCHL"
        const int FormatVersion = 1;

        enum Kind : byte { Int, Float, Bool, Enum, Vector3, Ref, Face }

        sealed class Layout
        {
            public readonly List<(string name, Kind kind)> header = new List<(string, Kind)>();
            public readonly List<FieldInfo> fields = new List<FieldInfo>(); // null: written by an older build, no longer here (skipped)
            public int Width;
        }

        static readonly int FaceWidth = 2 + 6 * 1 + FaceDamage.Zones * 2 + FaceDamage.Spots * 3 + FaceDamage.Streams;

        static Kind? KindOf(Type t, string name)
        {
            if (name == "stats" || name == "index" || name == "def") return null; // the stats are not drawn; who it is, is the reel's
            if (t == typeof(int)) return Kind.Int;
            if (t == typeof(float)) return Kind.Float;
            if (t == typeof(bool)) return Kind.Bool;
            if (t.IsEnum) return Kind.Enum;
            if (t == typeof(Vector3)) return Kind.Vector3;
            if (t == typeof(MoveDef) || t == typeof(StyleDef)) return Kind.Ref;
            if (t == typeof(FaceDamage)) return Kind.Face;
            return null;
        }

        static int WidthOf(Kind k) => k == Kind.Vector3 ? 3 : k == Kind.Face ? FaceWidth : 1;

        static Layout Describe(Type type)
        {
            var l = new Layout();
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.IsInitOnly || f.IsLiteral) continue;
                var k = KindOf(f.FieldType, f.Name);
                if (k == null) continue;
                l.header.Add((f.Name, k.Value)); l.fields.Add(f); l.Width += WidthOf(k.Value);
            }
            return l;
        }

        /// <summary>Strings written once (move and style ids), referred to by number.</summary>
        sealed class Names
        {
            public readonly List<string> list = new List<string>();
            readonly Dictionary<string, int> index = new Dictionary<string, int>();
            public int Of(string s)
            {
                if (s == null) return -1;
                if (!index.TryGetValue(s, out int i)) { i = list.Count; list.Add(s); index[s] = i; }
                return i;
            }
        }

        static void Encode(object o, Layout l, int[] into, Names names)
        {
            int n = 0;
            for (int i = 0; i < l.fields.Count; i++)
            {
                var f = l.fields[i]; var k = l.header[i].kind; object v = f.GetValue(o);
                switch (k)
                {
                    case Kind.Int: into[n++] = (int)v; break;
                    case Kind.Float: into[n++] = BitConverter.SingleToInt32Bits((float)v); break;
                    case Kind.Bool: into[n++] = (bool)v ? 1 : 0; break;
                    case Kind.Enum: into[n++] = Convert.ToInt32(v); break;
                    case Kind.Vector3:
                    {
                        var p = (Vector3)v;
                        into[n++] = BitConverter.SingleToInt32Bits(p.x); into[n++] = BitConverter.SingleToInt32Bits(p.y); into[n++] = BitConverter.SingleToInt32Bits(p.z);
                        break;
                    }
                    case Kind.Ref: into[n++] = names.Of(v is MoveDef m ? m.id : v is StyleDef s ? s.id : null); break;
                    case Kind.Face: n = EncodeFace(v as FaceDamage, into, n); break;
                }
            }
        }

        static int EncodeFace(FaceDamage d, int[] into, int n)
        {
            into[n++] = d != null ? 1 : 0;
            into[n++] = d != null ? d.cutsOpened : 0;
            for (int i = 0; i < 6; i++) into[n++] = 0; // room for later
            void Arr(float[] a, int len) { for (int i = 0; i < len; i++) into[n++] = d != null ? BitConverter.SingleToInt32Bits(a[i]) : 0; }
            Arr(d?.zone, FaceDamage.Zones); Arr(d?.fresh, FaceDamage.Zones);
            Arr(d?.cut, FaceDamage.Spots); Arr(d?.scar, FaceDamage.Spots); Arr(d?.fragile, FaceDamage.Spots);
            Arr(d?.blood, FaceDamage.Streams);
            return n;
        }

        /// <summary>Writes the reel (the folder is made if it is not there).</summary>
        public void Save(string path)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var fl = Describe(typeof(FighterState)); var gl = Describe(typeof(GroundState));
            var names = new Names();
            // the frames first, into memory, so every name they use is known for the header
            var body = new MemoryStream();
            using (var w = new BinaryWriter(body, System.Text.Encoding.UTF8, true))
            {
                w.Write(moments.Count);
                foreach (var m in moments)
                {
                    w.Write(m.kind ?? ""); w.Write(m.title ?? ""); w.Write(m.round); w.Write(m.time); w.Write(m.score);
                    w.Write(m.hit); w.Write(m.attacker); w.Write(m.at); w.Write(m.finish); w.Write(m.hasBlow);
                    var e = m.blow;
                    w.Write((int)e.type); w.Write(e.attacker); w.Write(e.defender); w.Write(names.Of(e.move?.id)); w.Write(e.damage);
                    w.Write(e.point.x); w.Write(e.point.y); w.Write(e.point.z); w.Write(e.counter); w.Write(e.text ?? "");
                    int frames = m.Frames;
                    w.Write(frames);
                    int[] pa = new int[fl.Width], pb = new int[fl.Width], pg = new int[gl.Width];
                    int[] ca = new int[fl.Width], cb = new int[fl.Width], cg = new int[gl.Width];
                    for (int k = 0; k < frames; k++)
                    {
                        Encode(m.a[k], fl, ca, names); Encode(m.b[k], fl, cb, names);
                        for (int i = 0; i < ca.Length; i++) { w.Write(ca[i] ^ pa[i]); }
                        for (int i = 0; i < cb.Length; i++) { w.Write(cb[i] ^ pb[i]); }
                        var g = m.ground != null && k < m.ground.Length ? m.ground[k] : null;
                        w.Write(g != null);
                        if (g != null)
                        {
                            Encode(g, gl, cg, names);
                            for (int i = 0; i < cg.Length; i++) w.Write(cg[i] ^ pg[i]);
                            (pg, cg) = (cg, pg);
                        }
                        (pa, ca) = (ca, pa); (pb, cb) = (cb, pb);
                    }
                }
            }
            using (var fs = File.Create(path))
            using (var gz = new GZipStream(fs, System.IO.Compression.CompressionLevel.Optimal))
            using (var w = new BinaryWriter(gz))
            {
                w.Write(Magic); w.Write(FormatVersion);
                w.Write(a ?? ""); w.Write(b ?? ""); w.Write(title ?? "");
                foreach (var l in new[] { fl, gl })
                {
                    w.Write(l.header.Count);
                    foreach (var (name, kind) in l.header) { w.Write(name); w.Write((byte)kind); }
                }
                w.Write(names.list.Count);
                foreach (var s in names.list) w.Write(s);
                body.Position = 0;
                body.CopyTo(gz);
            }
        }

        static Layout ReadLayout(BinaryReader r, Type type)
        {
            var l = new Layout();
            var here = new Dictionary<string, FieldInfo>();
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) here[f.Name] = f;
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                string name = r.ReadString(); var kind = (Kind)r.ReadByte();
                // a field kept only if it is still here, of the same kind
                FieldInfo f = here.TryGetValue(name, out var x) && !x.IsInitOnly && KindOf(x.FieldType, x.Name) == kind ? x : null;
                l.header.Add((name, kind)); l.fields.Add(f); l.Width += WidthOf(kind);
            }
            return l;
        }

        static void Decode(object o, Layout l, int[] from, List<string> names, CombatData data, ref FaceDamage face, ref int faceSeen)
        {
            int n = 0;
            for (int i = 0; i < l.header.Count; i++)
            {
                var k = l.header[i].kind; var f = l.fields[i];
                switch (k)
                {
                    case Kind.Int: f?.SetValue(o, from[n]); n++; break;
                    case Kind.Float: f?.SetValue(o, BitConverter.Int32BitsToSingle(from[n])); n++; break;
                    case Kind.Bool: f?.SetValue(o, from[n] != 0); n++; break;
                    case Kind.Enum: if (f != null) f.SetValue(o, Enum.ToObject(f.FieldType, from[n])); n++; break;
                    case Kind.Vector3:
                        f?.SetValue(o, new Vector3(BitConverter.Int32BitsToSingle(from[n]), BitConverter.Int32BitsToSingle(from[n + 1]), BitConverter.Int32BitsToSingle(from[n + 2])));
                        n += 3; break;
                    case Kind.Ref:
                    {
                        string id = from[n] >= 0 && from[n] < names.Count ? names[from[n]] : null; n++;
                        if (f == null) break;
                        if (f.FieldType == typeof(MoveDef)) f.SetValue(o, data != null ? data.Move(id) : null);
                        else if (f.FieldType == typeof(StyleDef)) f.SetValue(o, data != null && id != null ? data.Style(id) : null);
                        break;
                    }
                    case Kind.Face:
                    {
                        // one picture per moment: a new one only when the marks change
                        int hash = 17; for (int j = 0; j < FaceWidth; j++) hash = hash * 31 + from[n + j];
                        if (face == null || hash != faceSeen)
                        {
                            faceSeen = hash;
                            if (from[n] != 0)
                            {
                                face = new FaceDamage();
                                int m = n + 2 + 6;
                                void Arr(float[] a, int len) { for (int j = 0; j < len; j++) a[j] = BitConverter.Int32BitsToSingle(from[m++]); }
                                Arr(face.zone, FaceDamage.Zones); Arr(face.fresh, FaceDamage.Zones);
                                Arr(face.cut, FaceDamage.Spots); Arr(face.scar, FaceDamage.Spots); Arr(face.fragile, FaceDamage.Spots);
                                Arr(face.blood, FaceDamage.Streams);
                                face.cutsOpened = from[n + 1];
                                face.version = 1000000 + (hash & 0xFFFFF);
                            }
                            else face = null;
                        }
                        f?.SetValue(o, face);
                        n += FaceWidth;
                        break;
                    }
                }
            }
        }

        /// <summary>Reads a reel written by <see cref="Save"/> (null if it is not one, or it cannot be read). Who the fighters are is
        /// given by the caller (<paramref name="defA"/>, <paramref name="defB"/>), as created fighters are not in the data.</summary>
        public static HighlightReel Load(string path, CombatData data, FighterDef defA, FighterDef defB)
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (var fs = File.OpenRead(path))
                using (var gz = new GZipStream(fs, CompressionMode.Decompress))
                using (var r = new BinaryReader(gz))
                {
                    if (r.ReadInt32() != Magic) return null;
                    int version = r.ReadInt32();
                    if (version > FormatVersion) return null;
                    var reel = new HighlightReel { a = r.ReadString(), b = r.ReadString(), title = r.ReadString() };
                    var fl = ReadLayout(r, typeof(FighterState)); var gl = ReadLayout(r, typeof(GroundState));
                    int nn = r.ReadInt32(); var names = new List<string>(nn);
                    for (int i = 0; i < nn; i++) names.Add(r.ReadString());
                    int count = r.ReadInt32();
                    for (int c = 0; c < count; c++)
                    {
                        var m = new HighlightMoment
                        {
                            kind = r.ReadString(), title = r.ReadString(), round = r.ReadInt32(), time = r.ReadSingle(), score = r.ReadInt32(),
                            hit = r.ReadInt32(), attacker = r.ReadInt32(), at = r.ReadInt32(), finish = r.ReadBoolean(), hasBlow = r.ReadBoolean(),
                        };
                        var e = new FightEvent { type = (FightEventType)r.ReadInt32(), attacker = r.ReadInt32(), defender = r.ReadInt32() };
                        int mv = r.ReadInt32(); e.move = mv >= 0 && mv < names.Count && data != null ? data.Move(names[mv]) : null;
                        e.damage = r.ReadSingle(); e.point = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); e.counter = r.ReadBoolean(); e.text = r.ReadString();
                        m.blow = e;
                        int frames = r.ReadInt32();
                        if (frames < 0 || frames > 100000) return null;
                        m.a = new FighterState[frames]; m.b = new FighterState[frames]; m.ground = new GroundState[frames];
                        int[] va = new int[fl.Width], vb = new int[fl.Width], vg = new int[gl.Width];
                        FaceDamage faceA = null, faceB = null; int seenA = 0, seenB = 0;
                        FaceDamage dummy = null; int seenG = 0;
                        for (int k = 0; k < frames; k++)
                        {
                            for (int i = 0; i < va.Length; i++) va[i] ^= r.ReadInt32();
                            for (int i = 0; i < vb.Length; i++) vb[i] ^= r.ReadInt32();
                            var sa = new FighterState { index = 0, def = defA }; Decode(sa, fl, va, names, data, ref faceA, ref seenA);
                            var sb = new FighterState { index = 1, def = defB }; Decode(sb, fl, vb, names, data, ref faceB, ref seenB);
                            if (sa.style == null && defA != null && data != null) sa.style = data.Style(defA.style);
                            if (sb.style == null && defB != null && data != null) sb.style = data.Style(defB.style);
                            m.a[k] = sa; m.b[k] = sb;
                            if (r.ReadBoolean())
                            {
                                for (int i = 0; i < vg.Length; i++) vg[i] ^= r.ReadInt32();
                                var g = new GroundState(); Decode(g, gl, vg, names, data, ref dummy, ref seenG);
                                m.ground[k] = g;
                            }
                        }
                        reel.moments.Add(m);
                    }
                    return reel;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Octagon highlights: could not read " + path + ": " + e.Message);
                return null;
            }
        }
    }
}
