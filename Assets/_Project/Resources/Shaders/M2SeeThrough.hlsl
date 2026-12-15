#ifndef M2_SEETHROUGH_INCLUDED
#define M2_SEETHROUGH_INCLUDED
// v0.18.0 (U2): prostředí mezi kamerou a postavou se rozplyne (rozptýlené vyřezávání pixelů), aby postava nezmizela za domem nebo stromem.
// _M2See: xyz = bod na postavě (hrudník), w = poloměr válce v metrech (0 = vypnuto).
float4 _M2See;

void M2SeeThrough(float4 positionCS)
{
    if (_M2See.w <= 0.0) return;
    float2 uv = GetNormalizedScreenSpaceUV(positionCS);
    #if UNITY_REVERSED_Z
        float dev = positionCS.z;
    #else
        float dev = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, positionCS.z);
    #endif
    float3 X = ComputeWorldSpacePosition(uv, dev, UNITY_MATRIX_I_VP);
    float3 C = _WorldSpaceCameraPos;
    float3 v = _M2See.xyz - C;
    float vv = max(dot(v, v), 1e-4);
    float t = dot(X - C, v) / vv;
    if (t > 0.94 || t < 0.0) return;                          // za postavou nebo za kamerou nic neřezat
    float dist = length(X - (C + v * t));
    float R = _M2See.w * lerp(0.75, 1.0, t);
    if (dist >= R) return;
    float fade = saturate((1.0 - dist / R) * 2.0) * saturate((0.94 - t) * 8.0) * 0.88;
    float2 p = floor(positionCS.xy);
    float dith = frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715))));
    clip(dith - fade);
}
#endif
