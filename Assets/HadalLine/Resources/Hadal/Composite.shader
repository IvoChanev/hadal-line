// Last step: low-res picture + pixel HUD -> 15 bit colour, dithered, blown up with hard pixels.
Shader "Hadal/Composite"
{
    Properties { _MainTex("Scene", 2D) = "black" {} _Hud("Hud", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "HadalCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_Hud); SAMPLER(sampler_Hud);
            float4 _HFx;   // wobble (CO2), damage glitch, fade to black, vignette
            float4 _HFx2;  // flash white, red tint, underwater, grain
            float4 _HFx3;  // heat
            struct A { float4 v : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.v.xyz); o.uv = i.uv; return o; }
            float rnd(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            static const float bayer[16] = { 0,8,2,10, 12,4,14,6, 3,11,1,9, 15,7,13,5 };
            float4 frag(V i) : SV_Target
            {
                float2 px = floor(i.uv * _HRes.xy), uv = (px + .5) / _HRes.xy; float t = _Time.y;
                float2 q = uv - .5;
                float2 s = uv + float2(sin(uv.y * 9 + t * 1.3), cos(uv.x * 8 + t * 1.1)) * (.018 * _HFx.x + .012 * _HFx2.z);
                s.x += (sin(uv.y * 70 - t * 9) + sin(uv.y * 31 - t * 5.3)) * .0016 * _HFx3.x;
                float row = rnd(float2(floor(px.y / 6), floor(t * 18))); s.x += (row > .82 ? (row - .9) * .7 : 0) * _HFx.y;
                float ca = .004 * _HFx.x + .012 * _HFx.y;
                float3 c = float3(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, s + q * ca).r, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, s).g, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, s - q * ca).b);
                c = c * lerp(1, float3(1.22, .97, .80), _HFx3.x);
                c = lerp(c, c * float3(.35, .8, .85) + float3(0, .012, .016), _HFx2.z);
                c = lerp(c, float3(dot(c, .33), 0, 0), _HFx2.y);
                c *= saturate(1 - dot(q, q) * _HFx.w);
                c = LinearToSRGB(saturate(c));
                c += (rnd(px + floor(t * 24)) - .5) * _HFx2.w;
                c = lerp(c, 1, _HFx2.x) * (1 - _HFx.z);
                float d = (bayer[(uint)px.x % 4 + ((uint)px.y % 4) * 4] + .5) / 16 - .5;
                c = floor(saturate(c + d / 31) * 31 + .5) / 31;
                float4 h = SAMPLE_TEXTURE2D(_Hud, sampler_Hud, uv); c = lerp(c, LinearToSRGB(h.rgb), h.a);
                c *= .955 + .045 * step(.5, frac(i.uv.y * _HRes.y));
                return float4(SRGBToLinear(c), 1);
            }
            ENDHLSL
        }
    }
}
