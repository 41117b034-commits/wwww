Shader "Wushe/Chapter 3 Held Rifle"
{
    Properties
    {
        _Grain ("Wood grain", 2D) = "gray" {}
        _Wood ("Wood surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            float4x4 _PartToRifle;
            float _Wood, _RoundCap;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float3 riflePosition : TEXCOORD4;
                float fog : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes vertex)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(vertex);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionOS = vertex.positionOS.xyz;
                output.normalOS = vertex.normalOS;
                output.riflePosition = mul(_PartToRifle, vertex.positionOS).xyz;
                output.positionWS = TransformObjectToWorld(output.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(vertex.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float GrainHash(float2 cell)
            {
                return frac(sin(dot(cell, float2(91.37, 17.53))) * 3451.7);
            }
            float GrainNoise(float2 uv)
            {
                float2 cell = floor(uv);
                float2 t = frac(uv);
                t = t * t * (3 - 2*t);
                return lerp(lerp(GrainHash(cell), GrainHash(cell + float2(1,0)), t.x),
                            lerp(GrainHash(cell + float2(0,1)), GrainHash(cell + 1), t.x), t.y);
            }

            float3 Walnut(Varyings input, float3 normal, float diffuse, float highlight, float edge)
            {
                float3 p = input.riflePosition;
                float u = lerp(p.x + .32*p.y, p.y + .16*p.x, saturate(abs(normalize(input.normalOS).x)));
                float drift = .46*GrainNoise(float2(p.z*3.6 + 2, u*19)) + .21*sin(p.z*8 + u*14);
                float ring = u*94 + drift + .14*GrainNoise(float2(u*80, p.z*6));
                float fibre = pow(.5 + .5*sin(TWO_PI*ring), 4);
                float patina = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, float2(u*6.2 + drift*.045 + .45, p.z*.72 + .53)).r;
                float pores = GrainNoise(float2(u*920 + 9.4, p.z*78.1)) * GrainNoise(float2(u*270, p.z*16));
                float finePhase = u*365 + drift*1.86 + .6*GrainNoise(float2(u*137, p.z*7));
                float fine = pow(.5 + .5*sin(TWO_PI*finePhase), 5) * (1 - saturate(fwidth(u*365)*.9));
                float tint = saturate(.34 + patina*.72 + .30*GrainNoise(float2(u*46, p.z*1.9)));
                float3 wood = lerp(float3(.060,.021,.009), float3(.226,.097,.034), tint);
                wood *= lerp(1.03,.77,fibre) * lerp(1.03,.78,pores) * lerp(1,.82,fine);
                return wood*(.61 + .73*diffuse + .09*saturate(normal.y))
                    + float3(.105,.067,.034)*highlight + float3(.058,.041,.028)*edge;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 normal = normalize(input.normalWS);
                float3 viewer = normalize(GetWorldSpaceViewDir(input.positionWS));
                float rim = 0, brushing = 0;
                if (_RoundCap > .5 && abs(input.normalOS.y) > .83)
                {
                    float2 disk = input.positionOS.xz;
                    float radius = length(disk)*2;
                    float3 radial = TransformObjectToWorldDir(float3(disk.x + .000001, 0, disk.y));
                    rim = smoothstep(.84, .995, radius);
                    normal = normalize(normal + radial*rim*.95);
                    float phase = radius*97 + .12*sin(disk.y*14);
                    brushing = (.5 + .5*sin(TWO_PI*phase)) * (1 - saturate(fwidth(phase)*1.5)) * .38;
                }
                Light sun = GetMainLight();
                float diffuse = saturate(dot(normal, sun.direction));
                float highlight = pow(saturate(dot(normal, normalize(viewer + sun.direction))), 33);
                float edge = pow(1 - saturate(dot(normal, viewer)), 3);
                float3 color;
                if (_Wood > .5) color = Walnut(input, normal, diffuse, highlight, edge);
                else
                {
                    float3 p = input.riflePosition;
                    float roughness = GrainNoise(float2(p.z*92, p.x*870 + p.y*110));
                    float reflected = reflect(-viewer, normal).y;
                    float sky = smoothstep(-.5, .82, reflected);
                    float band = exp(-7*(reflected-.34)*(reflected-.34));
                    float3 steel = lerp(float3(.016,.021,.025), float3(.080,.102,.116), sky);
                    color = steel*(.76+.35*diffuse) + float3(.064,.071,.073)*band
                        + float3(.28,.25,.19)*highlight + float3(.13,.127,.107)*edge;
                    color *= .90 + .08*roughness + .10*brushing;
                    color += rim*(.028 + .09*diffuse)*float3(.92,.94,.95);
                }
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
