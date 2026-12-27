using UnityEngine;

namespace HadalLine
{
    /// <summary>A small software framebuffer with a 5x7 font. Every monitor, gauge, label and menu is drawn with it.</summary>
    public sealed class PixelScreen
    {
        public readonly int W, H; public readonly Color32[] Buf; Texture2D tex; readonly bool crisp;
        public Texture2D Tex { get { if (tex == null) tex = new Texture2D(W, H, TextureFormat.RGBA32, !crisp) { filterMode = crisp ? FilterMode.Point : FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; return tex; } }
        public static readonly Color32 Clear0 = new Color32(0, 0, 0, 0);

        /// <param name="crisp">True for the HUD, which maps 1:1. Screens seen in 3D need mipmaps to stay readable.</param>
        public PixelScreen(int w, int h, bool crisp = false) { this.crisp = crisp; W = w; H = h; Buf = new Color32[w * h]; }
        public void Clear(Color32 c) { for (int i = 0; i < Buf.Length; i++) Buf[i] = c; }
        public void Apply() { Tex.SetPixels32(Buf); Tex.Apply(!crisp); }
        public void Dispose() { if (tex != null) Object.Destroy(tex); tex = null; }

        // y runs downwards, like a screen
        public void Px(int x, int y, Color32 c) { if ((uint)x < (uint)W && (uint)y < (uint)H) Buf[(H - 1 - y) * W + x] = c; }
        public void Blend(int x, int y, Color32 c, float a)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return; int i = (H - 1 - y) * W + x; var o = Buf[i];
            Buf[i] = new Color32((byte)(o.r + (c.r - o.r) * a), (byte)(o.g + (c.g - o.g) * a), (byte)(o.b + (c.b - o.b) * a), (byte)Mathf.Max(o.a, c.a * a));
        }
        public void Fill(int x, int y, int w, int h, Color32 c) { for (int j = Mathf.Max(0, y); j < Mathf.Min(H, y + h); j++) for (int i = Mathf.Max(0, x); i < Mathf.Min(W, x + w); i++) Buf[(H - 1 - j) * W + i] = c; }
        public void Shade(int x, int y, int w, int h, Color32 c, float a) { for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Blend(i, j, c, a); }
        public void Box(int x, int y, int w, int h, Color32 c) { Fill(x, y, w, 1, c); Fill(x, y + h - 1, w, 1, c); Fill(x, y, 1, h, c); Fill(x + w - 1, y, 1, h, c); }
        public void Line(float x0, float y0, float x1, float y1, Color32 c, int dash = 0)
        {
            int n = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))); n = Mathf.Clamp(n, 1, 2000);
            for (int i = 0; i <= n; i++) { if (dash > 0 && (i / dash & 1) == 1) continue; float t = i / (float)n; Px(Mathf.RoundToInt(x0 + (x1 - x0) * t), Mathf.RoundToInt(y0 + (y1 - y0) * t), c); }
        }
        public void Circle(float cx, float cy, float r, Color32 c, int dash = 0)
        {
            int n = Mathf.Clamp((int)(r * 7), 8, 900); for (int i = 0; i < n; i++) { if (dash > 0 && (i / dash & 1) == 1) continue; float a = i * 6.2832f / n; Px(Mathf.RoundToInt(cx + Mathf.Cos(a) * r), Mathf.RoundToInt(cy + Mathf.Sin(a) * r), c); }
        }
        public void Disc(float cx, float cy, float r, Color32 c)
        {
            for (int y = Mathf.FloorToInt(cy - r); y <= cy + r; y++) for (int x = Mathf.FloorToInt(cx - r); x <= cx + r; x++) if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Px(x, y, c);
        }
        public void Blit(PixelScreen s, int dx, int dy)
        {
            for (int y = 0; y < s.H; y++) { int ty = dy + y; if (ty < 0 || ty >= H) continue; for (int x = 0; x < s.W; x++) { int tx = dx + x; if (tx < 0 || tx >= W) continue; Buf[(H - 1 - ty) * W + tx] = s.Buf[(s.H - 1 - y) * s.W + x]; } }
        }

        public static int Width(string s, int scale = 1) => string.IsNullOrEmpty(s) ? 0 : s.Length * 6 * scale - scale;
        public void TextC(int cx, int y, string s, Color32 c, int scale = 1) => Text(cx - Width(s, scale) / 2, y, s, c, scale);
        public void TextR(int rx, int y, string s, Color32 c, int scale = 1) => Text(rx - Width(s, scale), y, s, c, scale);
        public void Text(int x, int y, string s, Color32 c, int scale = 1)
        {
            if (s == null) return; int ox = x;
            foreach (char raw in s)
            {
                if (raw == '\n') { x = ox; y += 9 * scale; continue; }
                char ch = char.ToUpperInvariant(raw); int g = ch - 32; if (g < 0 || g > 63) g = '?' - 32;
                for (int i = 0; i < 5; i++) { byte col = Font[g * 5 + i]; for (int j = 0; j < 8; j++) if ((col >> j & 1) != 0) { if (scale == 1) Px(x + i, y + j, c); else Fill(x + i * scale, y + j * scale, scale, scale, c); } }
                x += 6 * scale;
            }
        }
        /// <summary>Word-wraps to a character width. Returns the y below the last line.</summary>
        public int Wrap(int x, int y, int chars, string s, Color32 c, int lead = 9)
        {
            foreach (var para in s.Split('\n'))
            {
                string line = ""; foreach (var word in para.Split(' '))
                { if (line.Length + word.Length + 1 > chars && line.Length > 0) { Text(x, y, line, c); y += lead; line = word; } else line = line.Length == 0 ? word : line + " " + word; }
                Text(x, y, line, c); y += lead;
            }
            return y;
        }
        public void Glyph(int x, int y, int id, Color32 c, int scale = 1)
        {
            for (int j = 0; j < 9; j++) for (int i = 0; i < 9; i++) if (Glyphs[id][j * 9 + i] == '#') Fill(x + i * scale, y + j * scale, scale, scale, c);
        }

        // Relay glyphs. Several are near-twins on purpose: describing them out loud is the puzzle.
        static readonly string[] Glyphs =
        {
            "....#.......###.....#.#.#...#..#..#.....#........#........#........#........#....",
            "....#.......###.....#.#.#...#..#..#.....#........#.....#######.....#........#....",
            "..#####...#.....#.#...#...##...#...##.#####.##...#...##...#...#.#.....#...#####..",
            "..#####...#.....#.#.......##.#...#.##.......##.#...#.##.......#.#.....#...#####..",
            "#.......#.#.....#...#...#.....#.#.......#.......#.#.....#...#...#.....#.#.......#",
            "#...#...#.#..#..#...#.#.#.....###...#########...###.....#.#.#...#..#..#.#...#...#",
            "#...#...##...#...##...#...##...#...#.#..#..#...#####......#........#........#....",
            "#...#...##...#...##...#...##...#...#.#..#..#...#####......#........#.....#######.",
            "....#.......#.#.....#...#...#.....#.#.......#.#.....#...#...#.....#.#.......#....",
            "....#.......#.#.....#.#.#...#.###.#.#.#####.#.#.###.#...#.#.#.....#.#.......#...."
        };

        static readonly byte[] Font =
        {
            0,0,0,0,0, 0,0,0x5F,0,0, 0,7,0,7,0, 0x14,0x7F,0x14,0x7F,0x14, 0x24,0x2A,0x7F,0x2A,0x12, 0x23,0x13,8,0x64,0x62, 0x36,0x49,0x56,0x20,0x50, 0,8,7,3,0,
            0,0x1C,0x22,0x41,0, 0,0x41,0x22,0x1C,0, 0x2A,0x1C,0x7F,0x1C,0x2A, 8,8,0x3E,8,8, 0,0x80,0x70,0x30,0, 8,8,8,8,8, 0,0,0x60,0x60,0, 0x20,0x10,8,4,2,
            0x3E,0x51,0x49,0x45,0x3E, 0,0x42,0x7F,0x40,0, 0x72,0x49,0x49,0x49,0x46, 0x21,0x41,0x49,0x4D,0x33, 0x18,0x14,0x12,0x7F,0x10, 0x27,0x45,0x45,0x45,0x39, 0x3C,0x4A,0x49,0x49,0x31, 0x41,0x21,0x11,9,7,
            0x36,0x49,0x49,0x49,0x36, 0x46,0x49,0x49,0x29,0x1E, 0,0,0x14,0,0, 0,0x40,0x34,0,0, 0,8,0x14,0x22,0x41, 0x14,0x14,0x14,0x14,0x14, 0,0x41,0x22,0x14,8, 2,1,0x59,9,6,
            0x3E,0x41,0x5D,0x59,0x4E, 0x7C,0x12,0x11,0x12,0x7C, 0x7F,0x49,0x49,0x49,0x36, 0x3E,0x41,0x41,0x41,0x22, 0x7F,0x41,0x41,0x41,0x3E, 0x7F,0x49,0x49,0x49,0x41, 0x7F,9,9,9,1, 0x3E,0x41,0x41,0x51,0x73,
            0x7F,8,8,8,0x7F, 0,0x41,0x7F,0x41,0, 0x20,0x40,0x41,0x3F,1, 0x7F,8,0x14,0x22,0x41, 0x7F,0x40,0x40,0x40,0x40, 0x7F,2,0x1C,2,0x7F, 0x7F,4,8,0x10,0x7F, 0x3E,0x41,0x41,0x41,0x3E,
            0x7F,9,9,9,6, 0x3E,0x41,0x51,0x21,0x5E, 0x7F,9,0x19,0x29,0x46, 0x26,0x49,0x49,0x49,0x32, 3,1,0x7F,1,3, 0x3F,0x40,0x40,0x40,0x3F, 0x1F,0x20,0x40,0x20,0x1F, 0x3F,0x40,0x38,0x40,0x3F,
            0x63,0x14,8,0x14,0x63, 3,4,0x78,4,3, 0x61,0x59,0x49,0x4D,0x43, 0,0x7F,0x41,0x41,0x41, 2,4,8,0x10,0x20, 0,0x41,0x41,0x41,0x7F, 4,2,1,2,4, 0x40,0x40,0x40,0x40,0x40
        };
    }
}
