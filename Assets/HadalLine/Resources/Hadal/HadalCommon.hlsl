#ifndef HADAL_COMMON
#define HADAL_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Our own tiny lighting model: a handful of lights pushed from C#. No URP lights involved.
#define HADAL_MAX_LIGHTS 8
float4 _HLightPos[HADAL_MAX_LIGHTS];  // xyz, range
float4 _HLightCol[HADAL_MAX_LIGHTS];  // rgb
float4 _HLightDir[HADAL_MAX_LIGHTS];  // xyz, cos(outer angle); below -1 means a point light
int _HLightCount;
float4 _HAmbient;
float4 _HFogColor;                    // rgb, density
float4 _HRes;                         // internal resolution

float3 HadalLight(float3 wp, float3 n)
{
    float3 c = _HAmbient.rgb;
    for (int i = 0; i < _HLightCount; i++)
    {
        float3 L = _HLightPos[i].xyz - wp; float d = max(length(L), 1e-4); L /= d;
        float att = saturate(1 - d / _HLightPos[i].w); att *= att;
        float spot = 1;
        if (_HLightDir[i].w > -1) spot = lerp(.3, 1, saturate(d / 7)) * smoothstep(_HLightDir[i].w, lerp(_HLightDir[i].w, 1, .55), dot(-L, _HLightDir[i].xyz));
        c += _HLightCol[i].rgb * (att * spot * saturate(dot(n, L) * .75 + .25));
    }
    return c;
}

float HadalFog(float3 wp) { float d = distance(wp, _WorldSpaceCameraPos) * _HFogColor.a; return saturate(1 - exp(-d * d)); }

// The PS1 had no sub-pixel vertex precision: everything lands on a coarse grid and swims.
float4 HadalSnap(float4 clip, float amount)
{
    if (amount <= 0 || clip.w <= 0) return clip;
    float2 grid = _HRes.xy * .5 / amount;
    clip.xy = floor(clip.xy / clip.w * grid + .5) / grid * clip.w;
    return clip;
}
#endif
