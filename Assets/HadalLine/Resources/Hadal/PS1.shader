Shader "Hadal/PS1"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Color("Color", Color) = (1,1,1,1)
        _Emission("Emission", Float) = 0
        _PixelLit("Per pixel light", Float) = 0
        _Affine("Affine warp", Range(0,1)) = 0.6
        _Snap("Vertex snap", Float) = 1
        _Scroll("Scroll (xy)", Vector) = (0,0,0,0)
        _FogAmount("Fog amount", Range(0,1)) = 1
        _Cull("Cull", Float) = 0
        _Thin("A sheet, meant to be seen from both sides", Float) = 0
        _Outdoors("Part of the sea: never drawn inside the ball", Float) = 0
        _Src("Src", Float) = 1
        _Dst("Dst", Float) = 0
        _ZWrite("ZWrite", Float) = 1
        _Check("Show back faces (tests)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull] ZWrite [_ZWrite] Blend [_Src] [_Dst]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "HadalCommon.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _Color; float4 _Scroll;
                float _Emission, _PixelLit, _Affine, _Snap, _FogAmount, _Cull, _Src, _Dst, _ZWrite, _Check, _Thin, _Outdoors;
            CBUFFER_END
            float4 _HBall; // where the ball is, and how big: nothing from the sea may poke through its walls
            struct A { float4 v : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 sway : TEXCOORD1; float4 c : COLOR; };
            struct V
            {
                float4 pos : SV_POSITION; float2 uv : TEXCOORD0; noperspective float2 uvA : TEXCOORD1;
                float3 light : TEXCOORD2; float3 back : TEXCOORD5; float3 wp : TEXCOORD3; float3 n : TEXCOORD4; float4 c : COLOR;
            };
            V vert(A i)
            {
                V o; o.wp = TransformObjectToWorld(i.v.xyz);
                o.wp.xz += i.sway.x * float2(sin(_Time.y * .9 + o.wp.x * .31 + o.wp.y * .55), cos(_Time.y * .7 + o.wp.z * .27 + o.wp.y * .45)); // weeds and threads lean with the current
                o.n = TransformObjectToWorldNormal(i.n);
                o.pos = HadalSnap(TransformWorldToHClip(o.wp), _Snap);
                o.uv = i.uv * _MainTex_ST.xy + _MainTex_ST.zw + _Scroll.xy * _Time.y; o.uvA = o.uv;
                o.light = HadalLight(o.wp, o.n); o.back = HadalLight(o.wp, -o.n); o.c = i.c; return o;
            }
            float4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                if (_Outdoors > .5 && distance(i.wp, _HBall.xyz) < _HBall.w) discard;
                if (_Check > .5 && !front) return float4(1, 0, 1, 1);
                // affine mapping: skip the perspective divide, like the hardware did
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, lerp(i.uv, i.uvA, _Affine)) * _Color * i.c;
                float3 l = _PixelLit > .5 ? HadalLight(i.wp, normalize(front ? i.n : -i.n)) : front ? i.light : i.back;
                float3 col = t.rgb * (l + _Emission);
                float f = HadalFog(i.wp) * _FogAmount;
                if (_Dst > .5) return float4(col * (_Src > 1.5 ? 1 : t.a) * (1 - f), t.a); // additive and blended surfaces fade out instead
                return float4(lerp(col, _HFogColor.rgb, f), 1);
            }
            ENDHLSL
        }
    }
}
