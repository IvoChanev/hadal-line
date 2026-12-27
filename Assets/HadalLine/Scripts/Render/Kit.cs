using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>Flat-shaded mesh builder. Everything you see in the game is assembled from these few shapes.</summary>
    public sealed class MeshKit
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> c = new List<Color>(); readonly List<int> t = new List<int>();
        public Matrix4x4 M = Matrix4x4.identity; public Color Tint = Color.white; public float UvScale = 1f;
        /// <summary>How far a corner leans in the current: grows with its distance from the root height. Zero for anything stiff.</summary>
        public float Sway, Root; readonly List<Vector2> sway = new List<Vector2>();

        public bool Empty => v.Count == 0;
        public MeshKit At(Vector3 p, Vector3 euler = default, float s = 1f) { M = Matrix4x4.TRS(p, Quaternion.Euler(euler), Vector3.one * s); return this; }
        public MeshKit Col(Color k) { Tint = k; return this; }
        public MeshKit Col(float r, float g, float b) { Tint = new Color(r, g, b); return this; }

        /// <summary>Quad that is guaranteed to face the given direction, whatever order the corners come in.</summary>
        public MeshKit Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 face, Rect r)
        {
            a = M.MultiplyPoint3x4(a); b = M.MultiplyPoint3x4(b); d = M.MultiplyPoint3x4(d); e = M.MultiplyPoint3x4(e); face = M.MultiplyVector(face);
            var nn = Vector3.Cross(b - a, d - a) + Vector3.Cross(d - a, e - a); int s = v.Count;
            Vector2 ua = new Vector2(r.xMin, r.yMin), ub = new Vector2(r.xMin, r.yMax), ud = new Vector2(r.xMax, r.yMax), ue = new Vector2(r.xMax, r.yMin);
            bool flip = Vector3.Dot(nn, face) < 0; nn = (flip ? -nn : nn).normalized;
            v.Add(a); v.Add(b); v.Add(d); v.Add(e); uv.Add(ua * UvScale); uv.Add(ub * UvScale); uv.Add(ud * UvScale); uv.Add(ue * UvScale);
            for (int i = 0; i < 4; i++) { n.Add(nn); c.Add(Tint); sway.Add(Sway > 0 ? new Vector2(Mathf.Abs(v[s + i].y - Root) * Sway, 0) : Vector2.zero); }
            if (flip) { t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2); }
            else { t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3); }
            return this;
        }
        static readonly Rect One = new Rect(0, 0, 1, 1);

        /// <summary>Subdivided wall. Affine texturing tears big quads apart, so real PS1 games split them too.</summary>
        public MeshKit Wall(Vector3 o, Vector3 x, Vector3 y, Vector3 face, int nx, int ny, float tile = 1f)
        {
            float lx = x.magnitude * tile, ly = y.magnitude * tile;
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                Vector3 a = o + x * (i / (float)nx) + y * (j / (float)ny), dx = x / nx, dy = y / ny;
                Quad(a, a + dy, a + dx + dy, a + dx, face, new Rect(lx * i / nx, ly * j / ny, lx / nx, ly / ny));
            }
            return this;
        }
        public MeshKit Box(Vector3 p, Vector3 size)
        {
            var h = size * .5f;
            foreach (var f in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 up = Mathf.Abs(f.y) > .5f ? Vector3.forward : Vector3.up, r = Vector3.Cross(f, up);
                Vector3 cc = p + Vector3.Scale(f, h), U = Vector3.Scale(up, h), Rr = Vector3.Scale(r, h); Quad(cc - Rr - U, cc - Rr + U, cc + Rr + U, cc + Rr - U, f, One);
            }
            return this;
        }
        public MeshKit Tube(Vector3 a, Vector3 b, float ra, float rb, int sides, bool caps = true, bool inward = false, int rings = 1, float vTile = 1f)
        {
            var ax = (b - a).normalized; var x = Vector3.Cross(ax, Mathf.Abs(ax.y) > .9f ? Vector3.right : Vector3.up).normalized; var y = Vector3.Cross(ax, x);
            for (int k = 0; k < rings; k++)
            {
                float t0 = k / (float)rings, t1 = (k + 1f) / rings; Vector3 p0 = Vector3.Lerp(a, b, t0), p1 = Vector3.Lerp(a, b, t1); float r0 = Mathf.Lerp(ra, rb, t0), r1 = Mathf.Lerp(ra, rb, t1);
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * 6.28319f / sides, a1 = (i + 1) * 6.28319f / sides; Vector3 d0 = x * Mathf.Cos(a0) + y * Mathf.Sin(a0), d1 = x * Mathf.Cos(a1) + y * Mathf.Sin(a1);
                    Quad(p0 + d0 * r0, p1 + d0 * r1, p1 + d1 * r1, p0 + d1 * r0, (d0 + d1) * (inward ? -1 : 1), new Rect(i / (float)sides * 2, t0 * vTile, 2f / sides, vTile / rings));
                }
            }
            if (caps) { Fan(a, x, y, ra, sides, -ax); Fan(b, x, y, rb, sides, ax); }
            return this;
        }
        public MeshKit Fan(Vector3 o, Vector3 x, Vector3 y, float r, int sides, Vector3 face)
        {
            if (r < 1e-4f) return this;
            for (int i = 0; i < sides; i += 2)
            {
                Vector3 P(int k) { float a = k * 6.28319f / sides; return o + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r; }
                Quad(o, P(i), P(i + 1), P(Mathf.Min(i + 2, sides)), face, One);
            }
            return this;
        }
        /// <summary>Ball around local +Z, optionally with a hole at the front (theta0) and seen from inside.</summary>
        public MeshKit Ball(Vector3 o, Vector3 r, int seg, int rings, float theta0 = 0, float theta1 = 180, bool inward = false, float tile = 1f)
        {
            Vector3 P(float th, float ph) { th *= Mathf.Deg2Rad; return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th)); }
            for (int j = 0; j < rings; j++) for (int i = 0; i < seg; i++)
            {
                float t0 = Mathf.Lerp(theta0, theta1, j / (float)rings), t1 = Mathf.Lerp(theta0, theta1, (j + 1f) / rings), p0 = i * 6.28319f / seg, p1 = (i + 1) * 6.28319f / seg;
                Vector3 a = P(t0, p0), b = P(t1, p0), d = P(t1, p1), e = P(t0, p1);
                Quad(o + Vector3.Scale(a, r), o + Vector3.Scale(b, r), o + Vector3.Scale(d, r), o + Vector3.Scale(e, r), (a + b + d + e) * (inward ? -1 : 1), new Rect(i / (float)seg * 4 * tile, j / (float)rings * 2 * tile, 4f / seg * tile, 2f / rings * tile));
            }
            return this;
        }
        public Mesh Build(string name = "kit")
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, sway); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
    }

    public static class Kit
    {
        static readonly Dictionary<string, Texture2D> texs = new Dictionary<string, Texture2D>(); static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>(); static Shader ps1;
        public static Shader Load(string n) { var s = Resources.Load<Shader>("Hadal/" + n); if (s == null) Debug.LogError("Missing shader Hadal/" + n); return s; }

        /// <summary>On while the sea is being built: whatever is made then stays outside the ball, even when the two overlap.</summary>
        public static bool Outdoors;
        /// <param name="twoSided">Only a note that this is a thin sheet. Every surface is drawn from both sides anyway.</param>
        public static Material Mat(string tex, float emission = 0, bool pixelLit = false, bool twoSided = false, float affine = .6f, float snap = 1f)
        {
            string key = $"{Outdoors}|{tex}|{emission}|{pixelLit}|{twoSided}|{affine}|{snap}"; if (mats.TryGetValue(key, out var m) && m != null) return m;
            m = Mat(Tex(tex), emission); m.SetFloat("_PixelLit", pixelLit ? 1 : 0); m.SetFloat("_Thin", twoSided ? 1 : 0); m.SetFloat("_Affine", affine); m.SetFloat("_Snap", snap); mats[key] = m; return m;
        }
        public static Material Mat(Texture t, float emission = 0)
        {
            if (ps1 == null) ps1 = Load("PS1"); var m = new Material(ps1); m.SetTexture("_MainTex", t); m.SetFloat("_Emission", emission); m.SetFloat("_Outdoors", Outdoors ? 1 : 0); return m;
        }
        public static Material Blend(Texture t, Color col, float emission, bool additive)
        {
            var m = Mat(t, emission); m.SetColor("_Color", col); m.SetFloat("_Thin", 1); m.SetFloat("_ZWrite", 0); m.SetFloat("_Src", additive ? 1 : 5); m.SetFloat("_Dst", additive ? 1 : 10); m.renderQueue = 3000; return m;
        }
        /// <summary>A mesh without a second set of coordinates would borrow the first one, and wave like seaweed.</summary>
        static void Stiff(Mesh m) { if (!m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)) m.uv2 = new Vector2[m.vertexCount]; }
        public static GameObject Go(string name, Transform parent, Mesh mesh = null, Material mat = null, Vector3 pos = default, Quaternion? rot = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = rot ?? Quaternion.identity;
            if (mesh != null) { Stiff(mesh); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; }
            return g;
        }
        /// <summary>Flat screen or label: a unit quad facing local -Z, scaled to size.</summary>
        public static GameObject Panel(string name, Transform parent, Texture tex, Vector3 pos, Quaternion rot, float w, float h, float emission = 1f)
        {
            if (quad == null) quad = new MeshKit().Wall(new Vector3(-.5f, -.5f, 0), Vector3.right, Vector3.up, Vector3.back, 4, 3).Build("panel");
            var m = Mat(tex, emission); m.SetFloat("_Affine", 0); m.SetFloat("_Snap", .5f); m.SetFloat("_FogAmount", 0); var g = Go(name, parent, quad, m, pos, rot); g.transform.localScale = new Vector3(w, h, 1); return g;
        }
        static Mesh quad;
        public static GameObject Label(string text, Transform parent, Vector3 pos, Quaternion rot, float height, Color32 ink, Color32 back)
        {
            var s = new PixelScreen(PixelScreen.Width(text) + 6, 11); s.Clear(back); s.Text(3, 2, text, ink); s.Apply(); return Panel("label " + text, parent, s.Tex, pos, rot, height * s.W / s.H, height, .12f);
        }

        // ------------------------------------------------------------------ textures, 64x64 and mostly dirt

        static float Fbm(float x, float y, int s) => WorldGen.Fbm(new Vector2(x, y), s);
        /// <summary>Noise that repeats at the edges, so tiled walls show no seams.</summary>
        static float Tile(float u, float v, float f, int s)
        {
            float a = Fbm(u * f, v * f, s), b = Fbm((u - 1) * f, v * f, s), c = Fbm(u * f, (v - 1) * f, s), d = Fbm((u - 1) * f, (v - 1) * f, s); return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
        public static Texture2D Tex(string n)
        {
            if (texs.TryGetValue(n, out var t) && t != null) return t;
            const int S = 64; t = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = n }; var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S, a = Tile(u, v, 5, 11), b = Tile(u, v, 14, 23), g = Tile(u, v, 3, 57); Color c = Color.white;
                switch (n)
                {
                    case "hull":
                    {
                        float k = .30f + b * .16f; c = new Color(k * .95f, k * 1.02f, k * .9f); bool seam = x % 32 < 2 || y % 32 < 2; if (seam) c *= .5f;
                        int rx = x % 32 - 4, ry = y % 8 - 4; if (x % 32 > 1 && rx * rx + ry * ry < 3) c = c * (ry > 0 ? 1.7f : 1.1f);
                        c = Color.Lerp(c, new Color(.27f, .12f, .05f), Mathf.Clamp01((g - .5f) * 5)); if (y % 32 < 10 && a > .55f) c = Color.Lerp(c, new Color(.17f, .08f, .04f), .6f); break;
                    }
                    case "metal": { float k = .24f + b * .14f; c = new Color(k, k * 1.03f, k * 1.05f); if (Tile(u * 1, v, 30, 5) > .62f) c *= 1.35f; c = Color.Lerp(c, new Color(.23f, .11f, .05f), Mathf.Clamp01((g - .58f) * 5)); break; }
                    case "panel": { float k = .20f + b * .06f; c = new Color(k * .9f, k * 1.08f, k); if (x < 1 || y < 1) c *= .5f; if (a > .62f) c *= 1.25f; break; }
                    case "rock": { float k = .16f + a * .30f + (b - .5f) * .28f; c = new Color(k * .92f, k * .96f, k * 1.02f); if (Mathf.Abs(g - .5f) < .025f) c *= .45f; break; }
                    case "rust": { float k = .22f + a * .3f; c = Color.Lerp(new Color(k * 1.25f, k * .62f, k * .32f), new Color(k * .7f, k * .75f, k * .8f), Mathf.Clamp01((b - .5f) * 5)); if (y % 32 < 2) c *= .4f; break; }
                    case "flesh": { float k = .20f + a * .36f + (b - .5f) * .2f; c = new Color(k, k * .93f, k * .84f); float vein = Mathf.Abs(Tile(u, v, 6, 91) - .5f); if (vein < .03f) c = Color.Lerp(c, new Color(.32f, .16f, .22f), .8f); if (b > .66f) c *= .7f; break; }
                    case "skin": { float k = .52f + b * .22f; c = new Color(k * .88f, k * .98f, k * .95f); if (a > .58f) c *= .72f; break; }
                    case "suit": { float k = .13f + b * .14f; c = new Color(k * 1.25f, k * 1.1f, k * .75f); if (x % 16 < 1) c *= .6f; break; }
                    case "bone": { float k = .55f + b * .26f; c = new Color(k, k * .96f, k * .82f); if (a > .6f) c *= .62f; break; }
                    case "shark": { float k = .30f + a * .22f + (b - .5f) * .12f; c = new Color(k * .92f, k, k * 1.06f); float scar = Mathf.Abs(Tile(u, v, 4, 67) - .5f); if (scar < .012f) c *= 1.7f; if (b > .68f) c *= .75f; break; }
                    case "squid": { float k = .20f + a * .30f; c = new Color(k * 1.5f, k * .55f, k * .62f); if (Tile(u, v, 26, 71) > .60f) c = new Color(.42f, .10f, .12f); if (g < .42f) c = Color.Lerp(c, new Color(.62f, .50f, .48f), .5f); break; }
                    case "brass": { float k = .30f + b * .22f; c = new Color(k * 1.25f, k * .95f, k * .48f); c = Color.Lerp(c, new Color(.12f, .30f, .24f), Mathf.Clamp01((g - .47f) * 6)); if (a > .62f) c *= .6f; break; }
                    case "canvas": { float k = .30f + b * .16f; c = new Color(k * 1.05f, k * .98f, k * .8f); if (x % 4 == 0 || y % 4 == 0) c *= .85f; if (y % 32 < 2) c *= .5f; c = Color.Lerp(c, new Color(.10f, .13f, .09f), Mathf.Clamp01((g - .52f) * 5)); break; }
                    case "water": { float k = Mathf.Abs(Tile(u, v, 7, 31) - .5f); c = new Color(.20f, .34f, .33f) * (k < .03f ? 1.25f : .62f + a * .5f + b * .15f); c.a = .72f; break; }
                    case "jet": { float k = .35f + Tile(u, v * .25f, 22, 3) * .9f; c = new Color(k, k, k, Mathf.Clamp01(k * 1.1f - .25f)); break; }
                    case "spark": { float d = Mathf.Clamp01(1 - 2 * new Vector2(u - .5f, v - .5f).magnitude); c = Color.white * (d * d); c.a = d; break; }
                    case "coral": { float k = .34f + b * .30f; float pore = Tile(u, v, 24, 41); c = new Color(k, k, k); if (pore > .60f) c *= .45f; if (a > .6f) c *= 1.3f; break; }
                    case "stone": { float k = .30f + b * .18f; c = new Color(k, k * .98f, k * 1.03f); if (Mathf.Abs(g - .5f) < .012f) c *= .5f; if (y % 32 < 2 || (x + y / 32 * 16) % 32 < 2) c *= .62f; if (a > .62f) c *= .75f; break; }
                    case "wood": { float k = .20f + Tile(u, v * .3f, 18, 9) * .22f; c = new Color(k * 1.2f, k * .85f, k * .55f); if (x % 16 < 1) c *= .45f; break; }
                    case "glass": { float k = .4f + b * .3f; c = new Color(k, k, k, .55f + a * .35f); break; }
                    case "warn": { bool s = (x + y) / 8 % 2 == 0; c = s ? new Color(.5f, .38f, .05f) : new Color(.06f, .06f, .05f); c *= .6f + b * .6f; c.a = 1; break; }
                    case "white": break;
                    default: Debug.LogError("No texture " + n); break;
                }
                if (n != "water" && n != "spark" && n != "jet" && n != "glass") c.a = 1; px[y * S + x] = c;
            }
            t.SetPixels(px); t.Apply(false); texs[n] = t; return t;
        }
    }
}
