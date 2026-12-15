// v0.16.0 (G1): vodní hladina – animované vlnky (procedurální normály), odraz oblohy (Fresnel + odrazová sonda),
// v0.17.0 (G2): na vysoké kvalitě skutečný odraz okolí (WaterReflection).
// odlesk slunce, barva podle hloubky (mělčina světlejší, průhledná), pěna u břehu. Bez textur, běží i na slabších GPU.
Shader "M2/Water"
{
    Properties
    {
        _ShallowColor ("Mělčina", Color) = (0.32, 0.55, 0.55, 0.35)
        _DeepColor ("Hloubka", Color) = (0.08, 0.22, 0.30, 0.88)
        _SkyColor ("Obloha (záloha odrazu)", Color) = (0.62, 0.76, 0.9, 1)
        _FoamColor ("Pěna", Color) = (0.9, 0.95, 0.95, 1)
        _DepthRange ("Hloubka do plné barvy (m)", Float) = 2.2
        _WaveScale ("Měřítko vln", Float) = 0.45
        _WaveSpeed ("Rychlost vln", Float) = 0.6
        _WaveStrength ("Síla vln", Float) = 0.35
        _Reflect ("Síla odrazu", Range(0, 1)) = 0.75
        _Flow ("Směr proudu (xz)", Vector) = (0.15, 0.05, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _SkyColor, _FoamColor;
                float _DepthRange, _WaveScale, _WaveSpeed, _WaveStrength, _Reflect;
                float4 _Flow;
            CBUFFER_END
            // v0.17.0 (G2): skutečný odraz (WaterReflection) – jen na vysoké kvalitě, jinak _M2ReflOn = 0
            TEXTURE2D(_M2ReflTex); SAMPLER(sampler_M2ReflTex);
            float _M2ReflOn;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // hladký šum (hodnota) – podklad pro drobné čeřeření
            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            // výška vln: 4 směrové sinusovky (delší vlny) + 2 posouvané vrstvy šumu (čeřeření)
            float waveH(float2 p, float t)
            {
                float h = 0;
                h += sin(dot(p, float2(0.82, 0.57)) * 1.1 + t * 1.3) * 0.35;
                h += sin(dot(p, float2(-0.45, 0.89)) * 1.7 + t * 1.7) * 0.22;
                h += sin(dot(p, float2(0.97, -0.24)) * 2.6 + t * 2.3) * 0.12;
                h += sin(dot(p, float2(-0.7, -0.71)) * 3.9 + t * 2.9) * 0.07;
                float2 fl = _Flow.xy * t * 4.0;
                h += vnoise(p * 2.3 + fl + t * 0.35) * 0.35;
                h += vnoise(p * 5.1 - fl * 1.3 - t * 0.5) * 0.18;
                return h;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 p = i.positionWS.xz * _WaveScale;
                const float e = 0.06;
                float h0 = waveH(p, t);
                float hx = waveH(p + float2(e, 0), t), hz = waveH(p + float2(0, e), t);
                float3 n = normalize(float3(-(hx - h0) / e * _WaveStrength, 1.0, -(hz - h0) / e * _WaveStrength));

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(dot(n, viewDir));
                float fresnel = 0.04 + 0.96 * pow(1.0 - ndv, 5.0);

                // hloubka vody pod hladinou z hloubkové textury kamery
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float sceneZ = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float waterZ = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float depth = max(0.0, sceneZ - waterZ);
                float d01 = saturate(depth / _DepthRange);

                half4 body = lerp(_ShallowColor, _DeepColor, d01);

                // odraz oblohy: odrazová sonda prostředí, s náhradní barvou oblohy (když sonda chybí)
                float3 r = reflect(-viewDir, n);
                half3 env = GlossyEnvironmentReflection(r, 0.06h, 1.0h);
                half3 sky = lerp(env, _SkyColor.rgb * lerp(0.75, 1.1, saturate(r.y)), 0.35);
                if (_M2ReflOn > 0.5)
                {
                    // odrazová kamera je fyzicky otočená → obraz zrcadlený vodorovně; vlnky obraz rozvlní
                    float2 ruv = float2(1.0 - suv.x, suv.y) + n.xz * float2(-0.035, 0.035);
                    half3 rc = SAMPLE_TEXTURE2D(_M2ReflTex, sampler_M2ReflTex, saturate(ruv)).rgb;
                    sky = lerp(sky, rc, 0.9);
                }

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 hv = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(n, hv)), 900.0) * 1.6 * mainLight.shadowAttenuation;   // drobné jiskry, ne bílé skvrny
                half3 lit = body.rgb * (mainLight.color * (0.35 + 0.65 * saturate(mainLight.direction.y)) + SampleSH(float3(0, 1, 0)) * 0.6);

                half3 col = lerp(lit, sky, fresnel * _Reflect);
                col += mainLight.color * spec;

                // pěna u břehu: tenký pruh, který se rozpadá podle šumu a pomalu pulzuje
                float foamBand = 1.0 - saturate(depth / 0.35);
                float foamN = vnoise(i.positionWS.xz * 3.0 + t * 0.8);
                float foam = saturate(foamBand * 1.6 - foamN * 0.9) * (0.75 + 0.25 * sin(t * 2.0 + foamN * 6.0));
                col = lerp(col, _FoamColor.rgb, foam * 0.8);

                float alpha = saturate(lerp(body.a, 1.0, fresnel * 0.6) + foam * 0.5);
                alpha *= saturate(depth / 0.06);   // úplně mělký okraj splyne s břehem (žádná ostrá hrana)
                col = MixFog(col, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
