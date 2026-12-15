// v0.16.0: efekty dovedností – neosvětlený průhledný shader (sčítání světla nebo běžná průhlednost).
// _Reveal ≥ 0: postupné odhalení podél U (hlava stopy jasná, za ní slábnoucí ocas) – oblouky seků.
// _Fresnel > 0: průhledný střed, zářící okraj (bubliny štítů).
Shader "M2/FX"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        _SrcBlend ("Src", Float) = 1
        _DstBlend ("Dst", Float) = 1
        _Reveal ("Reveal", Float) = -1
        _Tail ("Tail", Float) = 0.6
        _Fresnel ("Fresnel", Float) = 0
        _Scroll ("Scroll", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+50" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off
        Pass
        {
            Name "FX"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _Reveal, _Tail, _Fresnel, _DstBlend;
                float4 _Scroll;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float3 nWS : TEXCOORD1; float3 posWS : TEXCOORD2; float fog : TEXCOORD3; };

            V vert(A i)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.posWS = p.positionWS;
                o.nWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _MainTex) + _Scroll.xy * _Time.y;
                o.color = i.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half4 c = t * _Color * i.color;
                if (_Reveal >= 0)
                {
                    float u = i.uv.x - _Scroll.x * _Time.y;
                    float behind = _Reveal - u;                       // > 0 = už odhaleno
                    float a = saturate(behind * 30.0) * saturate(1.0 - behind / max(0.01, _Tail));
                    c.a *= a;
                }
                if (_Fresnel > 0)
                {
                    float3 v = normalize(GetWorldSpaceViewDir(i.posWS));
                    float f = pow(1.0 - saturate(abs(dot(normalize(i.nWS), v))), _Fresnel);
                    c.a *= f;
                }
                c.rgb = _DstBlend < 1.5 ? MixFogColor(c.rgb, half3(0, 0, 0), i.fog) : MixFog(c.rgb, i.fog);   // sčítané světlo v mlze slábne do černa
                // při sčítání světla rozhoduje jas, alfa jen tlumí barvu
                c.rgb *= c.a;
                return c;
            }
            ENDHLSL
        }
    }
}
