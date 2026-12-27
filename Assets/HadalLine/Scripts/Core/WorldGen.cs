using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    public sealed class Site
    {
        public SiteKind Kind; public Vector3 Pos; public int Node;
    }

    /// <summary>What makes the three depths different. Depths are in metres, for the dials.</summary>
    public sealed class Biome_
    {
        public string Name, Line; public float Top, Floor, Rough, Wall; public Color Water, Rock; public float Fog;
        public static readonly Biome_[] All =
        {
            new Biome_ { Name = "THE GRAVEYARD", Line = "EVERY SHIP THAT NEVER CAME HOME", Top = 0, Floor = 640, Rough = .8f, Wall = 19, Water = new Color(.0040f, .021f, .024f), Rock = new Color(.95f, 1.06f, .92f), Fog = .023f },
            new Biome_ { Name = "THE FURNACE", Line = "THE SEA FLOOR IS BURNING", Top = 640, Floor = 3900, Rough = 1, Wall = 15, Water = new Color(.0100f, .0022f, .0008f), Rock = new Color(1.05f, .68f, .55f), Fog = .026f },
            new Biome_ { Name = "THE CATHEDRAL", Line = "SOMETHING BUILT THIS", Top = 3900, Floor = 10400, Rough = 1.25f, Wall = 9, Water = new Color(.0030f, .0018f, .0070f), Rock = new Color(1.35f, 1.28f, 1.45f), Fog = .025f }
        };
        public const float Bottom = 10935;
    }

    public struct Species { public bool Tall; public int Arms; public bool Eyes; }

    /// <summary>
    /// One biome of the trench, built from a seed. Both machines generate the same one, so only the seed crosses the wire.
    /// Canyons are carved along a graph of wiggling paths; everything between them is wall.
    /// </summary>
    public sealed class WorldGen
    {
        public const int N = 121; public const float Cell = 4f, Half = (N - 1) * Cell * .5f;
        public const float RimY = 45f, Fall = 900f;
        public const int CodeLength = 3;

        public sealed class Edge { public int A, B; public List<Vector2> Path = new List<Vector2>(); public float Width, Length; }

        public readonly int Seed, Biome; public readonly Biome_ B;
        public readonly float[] H = new float[N * N];
        public readonly List<Vector2> Nodes = new List<Vector2>();
        public readonly List<Edge> Edges = new List<Edge>();
        public readonly Site[] Sites = new Site[SimState.SiteCount];
        public readonly Species Creature;            // what lives at the specimen site this time
        public readonly int[] Code = new int[2];     // what each seat has to type. Only ever shown to the other one
        /// <summary>Which job comes first, second... The drop is always last.</summary>
        public readonly int[] Order = new int[SimState.SiteCount];
        public Vector3 Start; public Vector2 Abyss, Landmark; public readonly bool HasLandmark;
        /// <summary>Where the waves are, above the first biome. The other two have no sky.</summary>
        public float SurfaceY => Start.y + Fall;

        /// <summary>Same seed, same run: the biome picks which part of it.</summary>
        public WorldGen(int seed, int biome = 0)
        {
            Seed = seed * 3 + biome; Biome = biome; B = Biome_.All[biome]; var rng = new System.Random(Seed); seed = Seed & 0xffff;
            float R() => (float)rng.NextDouble();

            // --- graph: start in the middle, two jobs and the drop around it, filler junctions between
            Nodes.Add(new Vector2(R() * 30 - 15, R() * 30 - 15));
            float spin = R() * Mathf.PI * 2;
            for (int i = 0; i < 3; i++)
            {
                float a = spin + i * Mathf.PI * 2 / 3 + (R() - .5f) * .5f, d = 105 + R() * 55 + (i == 2 ? 25 : 0);
                Nodes.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d);
            }
            for (int tries = 0; Nodes.Count < 7 && tries < 400; tries++)
            {
                var p = new Vector2(R() * 340 - 170, R() * 340 - 170); bool ok = true;
                foreach (var q in Nodes) if ((p - q).magnitude < 72) { ok = false; break; }
                if (ok) Nodes.Add(p);
            }
            Abyss = Nodes[3]; Landmark = Nodes[Nodes.Count - 1]; HasLandmark = Nodes.Count > 4;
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
                    float floor = -14f + (rough * 16f + fine * 3f) * B.Rough;
                    float pit = 1f - Smooth((p - Abyss).magnitude, 9f, 19f);
                    floor -= pit * 170f;
                    float wall = Smooth(d + fine * 7f, 0f, B.Wall);
                    float rim = RimY - 3f + rough * 26f + fine * 8f;
                    H[j * N + i] = Mathf.Lerp(floor, rim, wall);
                }

            // --- jobs: all four kinds turn up once in the first two biomes, the last one is a fresh pair
            var deck = new List<SiteKind> { SiteKind.Specimen, SiteKind.Core, SiteKind.Relay, SiteKind.BlackBox }; Shuffle(deck, new System.Random((Seed - biome) * 7 + (biome == 2 ? 99 : 1)));
            for (int i = 0; i < 2; i++)
            {
                var n = Nodes[i + 1]; var s = new Site { Kind = deck[biome == 1 ? i + 2 : i], Node = i + 1 };
                if (s.Kind == SiteKind.BlackBox) { float a = R() * Mathf.PI * 2; n += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 12f * R(); }
                s.Pos = new Vector3(n.x, Height(n.x, n.y), n.y); Sites[i] = s;
            }
            var st = Nodes[0]; float hy = Height(st.x, st.y);
            Start = new Vector3(st.x, hy + 8f, st.y); Sites[2] = new Site { Kind = SiteKind.Drop, Node = 3, Pos = new Vector3(Abyss.x, hy, Abyss.y) };

            // --- different every dive, so nobody can memorise it
            Creature = new Species { Tall = rng.Next(2) == 1, Arms = rng.Next(2) == 1 ? 7 : 4, Eyes = rng.Next(3) > 0 };
            for (int k = 0; k < 2; k++) for (int i = 0; i < CodeLength; i++) Code[k] = Code[k] * 10 + rng.Next(1, 10);
            var to0 = FlowTo(1).Dist[0]; var to1 = FlowTo(2).Dist[0]; bool swap = Sites[0].Kind == SiteKind.BlackBox || to1 < to0 && Sites[1].Kind != SiteKind.BlackBox; Order[0] = swap ? 1 : 0; Order[1] = swap ? 0 : 1; Order[2] = 2; // nearest first, never the swim as the opener
        }

        /// <summary>The site you are being sent to now, or -1 when there is nothing left.</summary>
        public int Current(SimState s) { foreach (int i in Order) if (!s.IsDone(i)) return i; return -1; }
        /// <summary>How close the ball has to be before a job can start.</summary>
        public static float Reach(SiteKind k) => k == SiteKind.Specimen ? 21f : k == SiteKind.BlackBox ? 10f : k == SiteKind.Drop ? 9f : 13f;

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
            for (int extra = 0; extra < 2; extra++)
            {
                int ba = -1, bb = -1; float best = 1e9f;
                for (int a = 0; a < Nodes.Count; a++)
                    for (int b = a + 1; b < Nodes.Count; b++)
                    {
                        if (have.Contains(a * 100 + b)) continue;
                        float d = (Nodes[a] - Nodes[b]).magnitude; if (d < best) { best = d; ba = a; bb = b; }
                    }
                if (ba < 0 || best > 190) break;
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
            for (int i = 1; i <= n; i++) e.Length += (e.Path[i] - e.Path[i - 1]).magnitude;
            Edges.Add(e);
        }

        sealed class Flow { public float[] Dist; public Edge[] Next; }
        readonly Dictionary<int, Flow> flows = new Dictionary<int, Flow>();
        /// <summary>From every junction: how far to the target through the canyons, and which canyon to take.</summary>
        Flow FlowTo(int node)
        {
            if (flows.TryGetValue(node, out var f)) return f;
            f = new Flow { Dist = new float[Nodes.Count], Next = new Edge[Nodes.Count] }; var open = new List<int>(); for (int i = 0; i < Nodes.Count; i++) { f.Dist[i] = 1e9f; open.Add(i); } f.Dist[node] = 0;
            while (open.Count > 0)
            {
                open.Sort((x, y) => f.Dist[x].CompareTo(f.Dist[y])); int u = open[0]; open.RemoveAt(0);
                foreach (var e in Edges) { if (e.A != u && e.B != u) continue; int v = e.A == u ? e.B : e.A; float d = f.Dist[u] + e.Length; if (d < f.Dist[v]) { f.Dist[v] = d; f.Next[v] = e; } }
            }
            return flows[node] = f;
        }

        /// <summary>The whole way to a site along the canyon floor, starting at the nearest point of the nearest canyon.</summary>
        public List<Vector2> Plan(Vector3 from, Site to)
        {
            var p = new Vector2(from.x, from.z); Edge e = null; int k = 0; float near = 1e9f; foreach (var c in Edges) for (int i = 0; i < c.Path.Count; i++) { float d = (c.Path[i] - p).sqrMagnitude; if (d < near) { near = d; e = c; k = i; } }
            var f = FlowTo(to.Node); float toA = 0; for (int i = 1; i <= k; i++) toA += (e.Path[i] - e.Path[i - 1]).magnitude; int dir = e.Length - toA + f.Dist[e.B] < toA + f.Dist[e.A] ? 1 : -1;
            var pts = new List<Vector2> { e.Path[k] };
            for (int guard = 0; guard < 500; guard++)
            {
                int j = k + dir; if (j >= 0 && j < e.Path.Count) { pts.Add(e.Path[j]); k = j; continue; }
                int at = dir > 0 ? e.B : e.A; if (at == to.Node) break; e = f.Next[at]; dir = e.A == at ? 1 : -1; k = dir > 0 ? 0 : e.Path.Count - 1;
            }
            pts.Add(new Vector2(to.Pos.x, to.Pos.z)); return pts;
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

    /// <summary>The pilot's arrow. It commits to one route, so it never flips between two that are equally long.</summary>
    public sealed class Navigator
    {
        readonly WorldGen w; int job = -1; List<Vector2> pts; public float Distance { get; private set; } public Vector2 Aim { get; private set; }
        public Navigator(WorldGen world) { w = world; }
        public void Tick(Vector3 pos, int site)
        {
            if (site < 0) { job = -1; return; } var p = new Vector2(pos.x, pos.z); if (site != job) { job = site; pts = w.Plan(pos, w.Sites[site]); }
            int k = Nearest(p, out float off); if (off > 32) { pts = w.Plan(pos, w.Sites[site]); k = Nearest(p, out off); }
            Distance = off; for (int i = k + 1; i < pts.Count; i++) Distance += (pts[i] - pts[i - 1]).magnitude; float direct = (pts[pts.Count - 1] - p).magnitude; if (direct < 28) { Distance = direct; Aim = pts[pts.Count - 1]; return; }
            float ahead = 20; while (k < pts.Count - 1 && ahead > 0) { ahead -= (pts[k + 1] - pts[k]).magnitude; k++; } Aim = pts[k];
        }
        int Nearest(Vector2 p, out float d) { int k = 0; d = 1e9f; for (int i = 0; i < pts.Count; i++) { float q = (pts[i] - p).magnitude; if (q < d) { d = q; k = i; } } return k; }
    }
}
