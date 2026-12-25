// Vidrio del espejo: muestra lo que dibuja EspejoPlano (la sala vista desde el otro lado del vidrio).
Shader "RoyalGames/Espejo"
{
    Properties
    {
        _Color ("Tinte", Color) = (0.86, 0.88, 0.92, 1)
        [NoScaleOffset] _Reflejo ("Reflejo (lo pone EspejoPlano)", 2D) = "black" {}
        _Intensidad ("Intensidad del reflejo", Range(0, 4)) = 1.7
        _Borde ("Oscurecer el borde", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Espejo"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Reflejo); SAMPLER(sampler_Reflejo);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensidad;
                half _Borde;
            CBUFFER_END

            struct Entrada { float4 posicion : POSITION; float3 normal : NORMAL; };
            struct Salida { float4 posicionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 vistaWS : TEXCOORD1; };

            Salida Vert(Entrada e)
            {
                Salida s;
                VertexPositionInputs p = GetVertexPositionInputs(e.posicion.xyz);
                s.posicionCS = p.positionCS;
                s.normalWS = TransformObjectToWorldNormal(e.normal);
                s.vistaWS = GetWorldSpaceViewDir(p.positionWS);
                return s;
            }

            half4 Frag(Salida s) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(s.posicionCS);
                half3 reflejo = SAMPLE_TEXTURE2D(_Reflejo, sampler_Reflejo, uv).rgb;
                // De costado se oscurece un poco, como el vidrio de verdad.
                half frente = saturate(dot(normalize(s.normalWS), normalize(s.vistaWS)));
                half3 color = reflejo * _Color.rgb * _Intensidad * lerp(1 - _Borde, 1, frente);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
