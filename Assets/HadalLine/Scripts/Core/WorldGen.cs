using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    public sealed class Site
    {
        public SiteKind Kind; public Vector3 Pos; public int Node; public char Letter;
        public Vector2 SearchCenter; // black box only: the chart shows a circle, not the spot
    }

    public struct Species { public string Name; public bool Tall; public int Arms; public bool Eyes; }

    /// <summary>
    /// The trench, built from a seed. Both machines generate the same one, so only the seed crosses the wire.
    /// Canyons are carved along a graph of wiggling paths; everything between them is wall.
    /// </summary>
    public sealed class WorldGen
    {
        public const int N = 161; public const float Cell = 4f, Half = (N - 1) * Cell * .5f;
        public const float RimY = 45f, SurfaceDepth = 3800f, SearchRadius = 55f;
        public const int GlyphCount = 10, CodeLength = 4;

        public sealed class Edge { public int A, B; public List<Vector2> Path = new List<Vector2>(); public float Width; }

        public readonly int Seed;
        public readonly float[] H = new float[N * N];
        public readonly List<Vector2> Nodes = new List<Vector2>();
        public readonly List<Edge> Edges = new List<Edge>();
        public readonly Site[] Sites = new Site[SimState.SiteCount];
        public readonly Species[] SpeciesTable = new Species[8];
        public readonly int SpeciesIndex;            // which species lives at the specimen site
        public readonly int[] Glyphs = new int[CodeLength];
        public readonly int[,] GlyphDigits = new int[3, GlyphCount]; // [variant, glyph]
        public readonly int CodeVariant;
        public readonly int Code;
        public Vector3 Start; public Vector3 Clump; public Vector2 Abyss; public int AbyssNode, WhaleNode;

        public WorldGen(int seed)
        {
            Seed = seed; var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();

            // --- graph: start in the middle, four sites in four quadrants, filler junctions between
            Nodes.Add(new Vector2(R() * 40 - 20, R() * 40 - 20));
            float spin = R() * Mathf.PI * 2;
            for (int i = 0; i < 4; i++)
            {
                float a = spin + i * Mathf.PI * .5f + (R() - .5f) * .7f, d = 165 + R() * 80;
                Nodes.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d);
            }
            for (int tries = 0; Nodes.Count < 11 && tries < 400; tries++)
            {
                var p = new Vector2(R() * 480 - 240, R() * 480 - 240); bool ok = true;
                foreach (var q in Nodes) if ((p - q).magnitude < 85) { ok = false; break; }
                if (ok) Nodes.Add(p);
            }
            AbyssNode = Nodes.Count - 1; Abyss = Nodes[AbyssNode]; WhaleNode = Nodes.Count - 2;
            Connect(rng);

            // --- height field
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    var p = new Vector2(i * Cell - Half, j * Cell - Half);
                    float d = 1e9f;
                    foreach (var e in Edges)
                        for (int k = 1; k < e.Path.Count; k++)
                            d = Mathf.Min(d, SegDist(p, e.Path[k - 1], e.Path[k]) - e.Width);
                    foreach (var n in Nodes) d = Mathf.Min(d, (p - n).magnitude - 23f);
                    float rough = Fbm(p * .035f, seed) - .5f, fine = Fbm(p * .13f, seed + 7) - .5f;
                    float floor = -14f + rough * 16f + fine * 3f;
                    float pit = 1f - Smooth((p - Abyss).magnitude, 8f, 27f);
                    floor -= pit * 170f;
                    float wall = Smooth(d + fine * 7f, 0f, 15f);
                    float rim = RimY - 3f + rough * 26f + fine * 8f;
                    H[j * N + i] = Mathf.Lerp(floor, rim, wall);
                }

            // --- sites
            var kinds = new List<SiteKind> { SiteKind.Specimen, SiteKind.Core, SiteKind.Relay, SiteKind.BlackBox };
            Shuffle(kinds, rng);
            for (int i = 0; i < 4; i++)
            {
                var n = Nodes[i + 1]; var s = new Site { Kind = kinds[i], Node = i + 1, Letter = (char)('A' + i) };
                if (s.Kind == SiteKind.BlackBox)
                {
                    float a = R() * Mathf.PI * 2; n += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 12f * R();
                    float b = R() * Mathf.PI * 2; s.SearchCenter = n + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * (15f + 25f * R());
                }
                s.Pos = new Vector3(n.x, Height(n.x, n.y), n.y); Sites[i] = s;
            }
            var st = Nodes[0]; float hy = Height(st.x, st.y);
            Start = new Vector3(st.x, hy + 12f, st.y); Clump = new Vector3(st.x, RimY + 22f, st.y);

            // --- paperwork, different every dive so nobody can memorise it
            var names = new List<string> { "WIDOW'S CROWN", "PALE CHOIR", "SAINT'S HAND", "HOLLOW LILY", "THE PENITENT", "TOOTH MOTHER", "BLIND ORCHARD", "DROWNED BELL" };
            Shuffle(names, rng);
            for (int i = 0; i < 8; i++)
                SpeciesTable[i] = new Species { Name = names[i], Tall = (i & 1) == 1, Arms = (i & 2) == 2 ? 7 : 4, Eyes = (i & 4) == 4 };
            var sp = new List<Species>(SpeciesTable); Shuffle(sp, rng); for (int i = 0; i < 8; i++) SpeciesTable[i] = sp[i];
            SpeciesIndex = rng.Next(8);
            for (int v = 0; v < 3; v++)
            {
                var digits = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }; Shuffle(digits, rng);
                for (int g = 0; g < GlyphCount; g++) GlyphDigits[v, g] = digits[g];
            }
            CodeVariant = rng.Next(3);
            for (int i = 0; i < CodeLength; i++) { Glyphs[i] = rng.Next(GlyphCount); Code = Code * 10 + GlyphDigits[CodeVariant, Glyphs[i]]; }
        }

        void Connect(System.Random rng)
        {
            var inTree = new HashSet<int> { 0 }; var have = new HashSet<int>();
            while (inTree.Count < Nodes.Count)
            {
                int ba = -1, bb = -1; float best = 1e9f;
                foreach (int a in inTree)
                    for (int b = 0; b < Nodes.Count; b++)
                    {
                        if (inTree.Contains(b)) continue;
                        float d = (Nodes[a] - Nodes[b]).magnitude; if (d < best) { best = d; ba = a; bb = b; }
                    }
                inTree.Add(bb); have.Add(ba * 100 + bb); have.Add(bb * 100 + ba); AddEdge(ba, bb, rng);
            }
            // a few loops, so there is usually another way round
            for (int extra = 0; extra < 4; extra++)
            {
                int ba = -1, bb = -1; float best = 1e9f;
                for (int a = 0; a < Nodes.Count; a++)
                    for (int b = a + 1; b < Nodes.Count; b++)
                    {
                        if (have.Contains(a * 100 + b)) continue;
                        float d = (Nodes[a] - Nodes[b]).magnitude; if (d < best) { best = d; ba = a; bb = b; }
                    }
                if (ba < 0 || best > 220) break;
                have.Add(ba * 100 + bb); have.Add(bb * 100 + ba); AddEdge(ba, bb, rng);
            }
        }

        void AddEdge(int a, int b, System.Random rng)
        {
            var e = new Edge { A = a, B = b, Width = 8.5f + (float)rng.NextDouble() * 5f };
            Vector2 p = Nodes[a], q = Nodes[b], dir = (q - p).normalized, side = new Vector2(-dir.y, dir.x);
            float len = (q - p).magnitude, amp = len * .13f, ph = (float)rng.NextDouble() * 6.28f, fr = 1f + (float)rng.NextDouble() * 1.2f;
            int n = Mathf.Max(4, Mathf.RoundToInt(len / 9f));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                e.Path.Add(Vector2.Lerp(p, q, t) + side * (Mathf.Sin(t * Mathf.PI) * Mathf.Sin(ph + t * 6.28f * fr) * amp));
            }
            Edges.Add(e);
        }

        /// <summary>Waypoints through the canyons from a position to a node. Used by the test bots.</summary>
        public List<Vector2> Route(Vector2 from, int toNode)
        {
            int start = 0; float bd = 1e9f;
            for (int i = 0; i < Nodes.Count; i++) { float d = (Nodes[i] - from).magnitude; if (d < bd) { bd = d; start = i; } }
            var dist = new float[Nodes.Count]; var via = new Edge[Nodes.Count]; var open = new List<int>();
            for (int i = 0; i < dist.Length; i++) { dist[i] = 1e9f; open.Add(i); }
            dist[start] = 0;
            while (open.Count > 0)
            {
                open.Sort((x, y) => dist[x].CompareTo(dist[y])); int u = open[0]; open.RemoveAt(0);
                foreach (var e in Edges)
                {
                    if (e.A != u && e.B != u) continue; int v = e.A == u ? e.B : e.A;
                    float d = dist[u] + (Nodes[u] - Nodes[v]).magnitude; if (d < dist[v]) { dist[v] = d; via[v] = e; }
                }
            }
            var pts = new List<Vector2>(); int c = toNode;
            while (c != start && via[c] != null)
            {
                var e = via[c]; var seg = new List<Vector2>(e.Path); if (e.A == c) { } else seg.Reverse(); // now runs c -> other end
                pts.AddRange(seg); c = e.A == c ? e.B : e.A;
            }
            pts.Reverse(); pts.Insert(0, Nodes[start]); return pts;
        }

        public float Height(float x, float z)
        {
            float fx = Mathf.Clamp((x + Half) / Cell, 0, N - 1.001f), fz = Mathf.Clamp((z + Half) / Cell, 0, N - 1.001f);
            int i = (int)fx, j = (int)fz; fx -= i; fz -= j;
            float a = H[j * N + i], b = H[j * N + i + 1], c = H[(j + 1) * N + i], d = H[(j + 1) * N + i + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
        }
        public Vector3 Normal(float x, float z)
        {
            const float e = 1.5f;
            return new Vector3(Height(x - e, z) - Height(x + e, z), 2 * e, Height(x, z - e) - Height(x, z + e)).normalized;
        }

        public Site SiteOf(SiteKind k) { foreach (var s in Sites) if (s.Kind == k) return s; return null; }
        public int IndexOf(SiteKind k) { for (int i = 0; i < Sites.Length; i++) if (Sites[i].Kind == k) return i; return -1; }

        static void Shuffle<T>(IList<T> l, System.Random r) { for (int i = l.Count - 1; i > 0; i--) { int j = r.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } }
        static float Smooth(float v, float a, float b) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude)); return (p - a - ab * t).magnitude;
        }
        static float Hash(int x, int y, int s)
        {
            unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 982451653); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
        }
        static float Value(Vector2 p, int s)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y); float fx = p.x - x, fy = p.y - y; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(x, y, s), Hash(x + 1, y, s), fx), Mathf.Lerp(Hash(x, y + 1, s), Hash(x + 1, y + 1, s), fx), fy);
        }
        public static float Fbm(Vector2 p, int s) => Value(p, s) * .55f + Value(p * 2.1f, s + 1) * .3f + Value(p * 4.3f, s + 2) * .15f;
    }
}
