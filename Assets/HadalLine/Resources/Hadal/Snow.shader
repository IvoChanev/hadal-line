// Marine snow. A fixed cloud of motes wrapped around the camera on the GPU, only visible where a light touches it.
Shader "Hadal/Snow"
{
    Properties { _Color("Color", Color) = (1,1,1,1) _Box("Box size", Float) = 26 _Size("Size", Float) = .035 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "HadalCommon.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _Color; float _Box, _Size; CBUFFER_END
            float4 _HSnow; // xyz = accumulated drift, w = brightness
            float4 _HSnowHole; // capsule position, radius with no snow in it
            struct A { float4 v : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 c : COLOR; };
            V vert(A i)
            {
                V o; float3 cam = _WorldSpaceCameraPos;
                float3 p = i.v.xyz * _Box + _HSnow.xyz - cam; p = p - floor(p / _Box) * _Box - _Box * .5 + cam;
                float s = _Size * (.6 + i.v.x) * saturate(distance(p, cam) / 5); if (distance(p, _HSnowHole.xyz) < _HSnowHole.w) s = 0;
                float3 vp = TransformWorldToView(p); vp.xy += i.uv * s; o.pos = TransformWViewToHClip(vp);
                o.c = (HadalLight(p, normalize(cam - p)) + _HFogColor.rgb * .5) * _Color.rgb * _HSnow.w * (1 - HadalFog(p)); return o;
            }
            float4 frag(V i) : SV_Target { return float4(i.c, 1); }
            ENDHLSL
        }
    }
}
