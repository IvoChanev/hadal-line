using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HadalLine
{
    public struct HLight { public Vector3 Pos, Dir; public float Range, CosOuter; public Color Col; public static HLight Point(Vector3 p, float range, Color c) => new HLight { Pos = p, Range = range, Col = c, CosOuter = -2 }; public static HLight Spot(Vector3 p, Vector3 d, float range, float angle, Color c) => new HLight { Pos = p, Dir = d.normalized, Range = range, Col = c, CosOuter = Mathf.Cos(angle * Mathf.Deg2Rad) }; }

    /// <summary>Owns the low-res picture: scene camera -> small target -> composite quad -> screen.</summary>
    public sealed class Ps1Rig
    {
        public const int H = 270; public int W { get; private set; } = 480;
        public readonly Camera Cam; readonly Camera outCam; RenderTexture rt; public PixelScreen Hud { get; private set; }
        readonly Material mat; readonly Transform quad; readonly Transform root;
        public Color Fog = Color.black; public float FogDensity = .03f; public Color Ambient = Color.black; public readonly List<HLight> Lights = new List<HLight>();
        public float Wobble, Glitch, Fade, White, Red, Under, Heat, Vignette = 1.4f, Grain = .035f;
        static readonly Vector4[] lp = new Vector4[8], lc = new Vector4[8], ld = new Vector4[8];
        public const int OutLayer = 31;

        public Ps1Rig(Transform parent)
        {
            root = new GameObject("PS1 rig").transform; root.SetParent(parent, false);
            Cam = MakeCam("Scene camera", ~(1 << OutLayer), 0); Cam.nearClipPlane = .03f; Cam.farClipPlane = 220; Cam.gameObject.AddComponent<AudioListener>();
            outCam = MakeCam("Screen camera", 1 << OutLayer, 10); outCam.orthographic = true; outCam.orthographicSize = .5f; outCam.nearClipPlane = 0; outCam.farClipPlane = 2;
            mat = new Material(Kit.Load("Composite"));
            quad = Kit.Go("Screen", outCam.transform, new MeshKit().Wall(new Vector3(-.5f, -.5f, 0), Vector3.right, Vector3.up, Vector3.back, 1, 1).Build("screen"), mat, new Vector3(0, 0, 1)).transform; quad.gameObject.layer = OutLayer;
            Resize();
        }
        Camera MakeCam(string n, int mask, int depth)
        {
            var g = new GameObject(n); g.transform.SetParent(root, false); var c = g.AddComponent<Camera>(); c.cullingMask = mask; c.depth = depth; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black; c.allowHDR = false; c.allowMSAA = false;
            var d = c.GetUniversalAdditionalCameraData(); d.renderPostProcessing = false; d.renderShadows = false; d.antialiasing = AntialiasingMode.None; d.requiresColorOption = CameraOverrideOption.Off; d.requiresDepthOption = CameraOverrideOption.Off; return c;
        }
        public RenderTexture OutputOverride { set { outCam.targetTexture = value; aspectOverride = value != null ? value.width / (float)value.height : 0; } }
        float aspectOverride, spanX = 1, spanY = 1;

        public void Resize()
        {
            float asp = aspectOverride > 0 ? aspectOverride : Screen.width / (float)Mathf.Max(1, Screen.height); int w = Mathf.Clamp(Mathf.RoundToInt(H * asp / 2) * 2, 340, 960); float pic = w / (float)H, fit = Mathf.Max(1, pic / asp); quad.localScale = new Vector3(pic, 1, 1); outCam.orthographicSize = .5f * fit; spanX = asp * fit / pic; spanY = fit; // odd window shapes get black bars, never a cropped picture
            if (rt != null && w == W) return; W = w; if (rt != null) { Cam.targetTexture = null; rt.Release(); Object.Destroy(rt); }
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { filterMode = FilterMode.Point }; Cam.targetTexture = rt; Hud?.Dispose(); Hud = new PixelScreen(W, H, true); mat.SetTexture("_MainTex", rt); mat.SetTexture("_Hud", Hud.Tex);
        }

        public static void PushLights(IList<HLight> l, Color ambient, Color fog, float density)
        {
            int n = Mathf.Min(8, l.Count); for (int i = 0; i < n; i++) { lp[i] = new Vector4(l[i].Pos.x, l[i].Pos.y, l[i].Pos.z, l[i].Range); lc[i] = l[i].Col; ld[i] = new Vector4(l[i].Dir.x, l[i].Dir.y, l[i].Dir.z, l[i].CosOuter); }
            Shader.SetGlobalVectorArray("_HLightPos", lp); Shader.SetGlobalVectorArray("_HLightCol", lc); Shader.SetGlobalVectorArray("_HLightDir", ld); Shader.SetGlobalInt("_HLightCount", n);
            Shader.SetGlobalVector("_HAmbient", ambient); Shader.SetGlobalVector("_HFogColor", new Vector4(fog.r, fog.g, fog.b, density));
        }
        public void Present()
        {
            Hud.Apply(); Cam.backgroundColor = Fog.gamma; PushLights(Lights, Ambient, Fog, FogDensity); Shader.SetGlobalVector("_HRes", new Vector4(W, H, 0, 0));
            Shader.SetGlobalVector("_HFx", new Vector4(Wobble, Glitch, Fade, Vignette)); Shader.SetGlobalVector("_HFx2", new Vector4(White, Red, Under, Grain)); Shader.SetGlobalVector("_HFx3", new Vector4(Heat, 0, 0, 0));
        }
        /// <summary>Batch mode has no window and skips the normal camera pass, so tests ask for it.</summary>
        public void RenderNow() { Cam.Render(); outCam.Render(); }
        /// <summary>Mouse position in HUD pixels, y down.</summary>
        public Vector2Int Mouse(Vector2 m) => new Vector2Int(Mathf.FloorToInt(((m.x / Mathf.Max(1, Screen.width) - .5f) * spanX + .5f) * W), H - 1 - Mathf.FloorToInt(((m.y / Mathf.Max(1, Screen.height) - .5f) * spanY + .5f) * H));

        // ------------------------------------------------------------------ photographs

        Camera photoCam; RenderTexture photoRt; Texture2D photoTex;
        /// <summary>Renders the survey camera's view on this machine. No image is sent: both worlds are the same.</summary>
        public void Photograph(PixelScreen into, Vector3 pos, float yaw, float pitch)
        {
            if (photoCam == null)
            {
                photoCam = MakeCam("Survey camera", ~(1 << OutLayer), -10); photoCam.enabled = false; photoCam.fieldOfView = 58; photoCam.farClipPlane = 80; photoCam.nearClipPlane = .1f;
                photoRt = new RenderTexture(into.W, into.H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); photoTex = new Texture2D(into.W, into.H, TextureFormat.RGBA32, false); photoCam.targetTexture = photoRt;
            }
            var rot = Quaternion.Euler(pitch * .3f, yaw, 0); photoCam.transform.SetPositionAndRotation(pos + rot * Vector3.forward * 1.9f, rot); photoCam.backgroundColor = Color.black;
            var flash = new List<HLight> { HLight.Point(pos + rot * new Vector3(0, 1.5f, 2.2f), 46, new Color(2.6f, 2.7f, 2.6f)) };
            PushLights(flash, new Color(.02f, .02f, .02f), Color.black, .022f); Shader.SetGlobalVector("_HRes", new Vector4(into.W * 2, into.H * 2, 0, 0)); photoCam.Render();
            var prev = RenderTexture.active; RenderTexture.active = photoRt; photoTex.ReadPixels(new Rect(0, 0, into.W, into.H), 0, 0); RenderTexture.active = prev; var px = photoTex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                int x = i % into.W, y = i / into.W; float k = (px[i].r + px[i].g + px[i].b) / 765f; k = Mathf.Pow(k, .8f) * 1.15f + ((x * 7 + y * 13) % 5 - 2) * .012f; if (y % 2 == 0) k *= .9f; k = Mathf.Floor(Mathf.Clamp01(k) * 9) / 9;
                into.Buf[i] = new Color32((byte)(20 + k * 190), (byte)(24 + k * 225), (byte)(20 + k * 175), 255);
            }
        }
    }
}
