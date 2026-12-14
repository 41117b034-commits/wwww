Shader "Wedding/Rice Wine"
{
    Properties
    {
        _WineColor ("Rice wine", Color) = (0.93, 0.78, 0.52, 1)
        _Courtyard ("Wedding courtyard reflection", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WineColor;
            CBUFFER_END
            TEXTURE2D(_Courtyard);
            SAMPLER(sampler_Courtyard);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 disc : TEXCOORD1;
                half fog : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.disc = input.positionOS.xz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.disc;
                float r = length(p);
                float t = _Time.y;
                // Broad, slow ripples remain readable through both eyes at a distance.
                float2 fromWall = p - float2(-.84, .61);
                float phase = length(fromWall) * 17.0 - t * .86 + 1.4 * sin(3.0 * p.y + 2.0 * p.x);
                float2 wave = float2(cos(dot(p, float2(5.2, 2.4)) - t * .95),
                                     sin(dot(p, float2(-2.8, 6.4)) + t * .70)) * .048;
                wave += fromWall / max(.01, length(fromWall)) * (.036 * sin(phase));
                float meniscus = smoothstep(.84, .97, r);
                float2 slope = wave - p * (.48 * meniscus);
                half3 up = normalize(input.normalWS);
                half3 normal = normalize(up + slope.x * TransformObjectToWorldDir(float3(1,0,0))
                                            + slope.y * TransformObjectToWorldDir(float3(0,0,1)));
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight();
                half3 reflection = reflect(-view, normal);
                float2 skyUV = float2(atan2(reflection.x, reflection.z) * INV_TWO_PI + .5,
                                      asin(clamp(reflection.y, -1.0, 1.0)) * INV_PI + .5);
                half3 sky = SAMPLE_TEXTURE2D_BIAS(_Courtyard, sampler_Courtyard, skyUV, 1.0).rgb;
                half3 light = max(SampleSH(up), half3(.55h,.52h,.44h)) + .48h * sun.color * saturate(dot(normal,sun.direction));
                half fresnel = pow(1.0h - saturate(dot(normal,view)), 4.0h);
                half glint = pow(saturate(dot(normal,normalize(view + sun.direction))), 68.0h);
                // Light entering across the curved lip leaves a broken reflection
                // on the small waves. The clay wall remains visible below it.
                float2 lightSide = p - float2(-.36, .28);
                float openSky = 1.0 - smoothstep(.12, 1.06, length(lightSide * float2(1.08, 1.3)));
                half crest = pow(saturate(.5 + .5 * cos(phase)), 4.0);
                half crossing = .65h + .35h * sin(p.x * 6.0h - p.y * 4.0h + t * .35h);
                half sheen = openSky * (.04h + .15h * crest * crossing) * (.72h + .28h * saturate(reflection.y));
                half edge = smoothstep(.89h,.961h,r) * (.032h + .069h * saturate(.5h - p.x * .5h));
                half3 body = _WineColor.rgb * light * (.81h + .22h * r - .12h * meniscus);
                half3 wine = lerp(body, sky * 1.32h, .27h + .47h * fresnel + .12h * meniscus)
                           + half3(.97h,.89h,.71h) * (sheen + edge) + sun.color * (.44h * glint);
                half opacity = saturate(.77h - .23h * r * r + .18h * fresnel + .45h * sheen);
                return half4(MixFog(wine, input.fog), opacity);
            }
            ENDHLSL
        }
    }
}
