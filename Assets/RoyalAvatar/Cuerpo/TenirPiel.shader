// Tiñe solo la piel de la textura del avatar: lleva la piel al color elegido donde la máscara es blanca.
// Al aclarar baja el contraste, porque multiplicar solo dejaba las zonas claras quemadas en blanco.
// Lo usa CuerpoAvatar con Graphics.Blit; el resultado va al material URP Lit de siempre.
Shader "Hidden/RoyalGames/TenirPiel"
{
    Properties
    {
        _MainTex ("Textura", 2D) = "white" {}
        _Mascara ("Mascara de piel", 2D) = "black" {}
        _Elegido ("Color elegido", Vector) = (1, 1, 1, 1)
        _Original ("Color original", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _Mascara;
            float4 _Elegido;
            float4 _Original;

            float4 frag (v2f_img i) : SV_Target
            {
                float4 color = tex2D(_MainTex, i.uv);
                float piel = tex2D(_Mascara, i.uv).r;
                const float3 peso = float3(0.2126, 0.7152, 0.0722);
                float claridadOriginal = dot(_Original.rgb, peso);

                // Cuánto más claro que la piel media es este punto, y cuánto se aparta de su tono.
                float claridad = max(dot(color.rgb, peso) / claridadOriginal, 0.0001);
                float3 matiz = color.rgb / _Original.rgb / claridad;

                float aclarar = saturate((dot(_Elegido.rgb, peso) / claridadOriginal - 1.0) / 0.8);
                float contraste = claridad > 1.0 ? 1.0 - 0.65 * aclarar : 1.0 - 0.2 * aclarar;
                float3 tenida = _Elegido.rgb * pow(claridad, contraste) * lerp(float3(1, 1, 1), matiz, 1.0 - 0.6 * aclarar);
                color.rgb = lerp(color.rgb, saturate(tenida), piel);
                return color;
            }
            ENDCG
        }
    }
}
