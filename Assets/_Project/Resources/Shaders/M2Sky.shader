// v0.26.0 (G1): obloha podle mapy – přechod barev, slunce a pomalu plující mraky (šum v obloze, bez geometrie).
Shader "M2/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.3,0.5,0.85,1)
        _Horizon ("Horizon", Color) = (0.7,0.8,0.9,1)
        _Ground ("Ground", Color) = (0.45,0.45,0.42,1)
        _SunColor ("Sun", Color) = (1,0.95,0.85,1)
        _SunDir ("Sun dir", Vector) = (0,0.6,0.8,0)
        _CloudColor ("Cloud", Color) = (1,1,1,1)
        _CloudShade ("Cloud shade", Color) = (0.6,0.65,0.75,1)
        _Cover ("Cover", Range(0,1)) = 0.45
        _Exposure ("Exposure", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Horizon, _Ground, _SunColor, _CloudColor, _CloudShade;
                float4 _SunDir;
                float _Cover, _Exposure;
            CBUFFER_END

            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            V vert(A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.dir = i.pos.xyz;
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p)
            {
                float v = 0, a = 0.5;
                for (int k = 0; k < 5; k++) { v += a * vnoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                float3 sky = lerp(_Horizon.rgb, _Top.rgb, pow(saturate(h), 0.55));
                sky = lerp(sky, _Ground.rgb, saturate(-h * 5.0));
                float3 sd = normalize(_SunDir.xyz);
                float sdot = saturate(dot(d, sd));
                sky += _SunColor.rgb * (pow(sdot, 900.0) * 6.0 + pow(sdot, 12.0) * 0.35);
                if (h > 0.0 && _Cover > 0.001)
                {
                    float2 uv = d.xz / (h + 0.12) * 1.6;
                    float t = _Time.y * 0.012;
                    float n = fbm(uv + float2(t, t * 0.4));
                    float c = smoothstep(1.0 - _Cover, 1.15 - _Cover * 0.6, n);
                    float shade = fbm(uv * 1.7 + float2(t * 1.3, 3.1));
                    float3 cc = lerp(_CloudShade.rgb, _CloudColor.rgb, saturate(shade * 1.4 - 0.1));
                    cc += _SunColor.rgb * pow(sdot, 6.0) * 0.4;
                    c *= saturate(h * 6.0);
                    sky = lerp(sky, cc, c * 0.92);
                }
                return half4(sky * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
