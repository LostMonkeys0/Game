// Filtro de cinta VHS para toda la pantalla: líneas, ruido, colores corridos, imagen que tiembla,
// banda de "tracking" que baja, colores lavados y bordes oscuros. Funciona en VR (por ojo).
Shader "Gorila/VHS"
{
    Properties
    {
        _Intensidad ("Intensidad", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "VHS"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Intensidad;

            float Azar(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            half3 Leer(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb; }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                float t = _Time.y;
                float k = _Intensidad;

                // cada línea tiembla un poco hacia los lados
                float linea = floor(uv.y * 240.0);
                float temblor = (Azar(float2(linea, floor(t * 30.0))) - 0.5) * 0.0022;
                // banda de tracking que baja despacio por la pantalla
                float banda = 1.0 - frac(t * 0.06);
                float enBanda = smoothstep(0.02, 0.0, abs(uv.y - banda)) * step(0.6, frac(t * 0.03));   // la banda solo pasa a ratos
                temblor += enBanda * (Azar(float2(linea, t)) - 0.5) * 0.035;
                // de vez en cuando un tirón de toda la imagen
                float tiron = step(0.985, Azar(float2(floor(t * 8.0), 3.0))) * 0.006;
                float2 uvw = uv + float2((temblor + tiron) * k, 0.0);

                // colores corridos (rojo a un lado, azul al otro) y poca nitidez horizontal
                float corr = 0.0035 * k;
                half3 c;
                c.r = Leer(uvw + float2(corr, 0.0)).r;
                c.g = Leer(uvw).g;
                c.b = Leer(uvw - float2(corr, 0.0)).b;
                half3 borroso = (Leer(uvw + float2(0.002, 0.0)) + Leer(uvw - float2(0.002, 0.0))) * 0.5;
                c = lerp(c, (c + borroso) * 0.5, 0.6 * k);

                // colores lavados y cálidos, negros que no son negros del todo
                float luz = dot(c, half3(0.299, 0.587, 0.114));
                c = lerp(c, luz.xxx, 0.28 * k) * half3(1.05, 1.0, 0.92);
                c = lerp(c, c * 0.95 + 0.012, k);

                // líneas de barrido
                c *= lerp(1.0, 0.86 + 0.14 * sin(uv.y * 900.0), k);
                // ruido (nieve) y la banda de tracking más blanca
                c += (Azar(uv * 640.0 + frac(t) * 17.0) - 0.5) * 0.06 * k * (0.3 + luz);
                c += enBanda * Azar(float2(uv.x * 300.0, t)) * 0.3 * k;
                // bordes oscuros
                float2 d = uv - 0.5;
                c *= 1.0 - dot(d, d) * 1.1 * k;

                return half4(saturate(c), 1.0);
            }
            ENDHLSL
        }
    }
}
