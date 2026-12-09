Shader "Chapter3/Mountain Trail"
{
    Properties
    {
        [MainTexture] _BaseMap("Rocky trail", 2D) = "white" {}
        [NoScaleOffset] _GravelSurface("Gravel normals XY, occlusion, roughness", 2D) = "gray" {}
        [NoScaleOffset] _LitterMap("Moss and leaves", 2D) = "white" {}
        [NoScaleOffset] _LitterSurface("Forest normals XY, occlusion, roughness", 2D) = "gray" {}
        [NoScaleOffset] _MudMap("Damp soil", 2D) = "white" {}
        [NoScaleOffset] _MudSurface("Mud normals XY, occlusion, roughness", 2D) = "gray" {}
        [NoScaleOffset] _ForestEdge("Existing forest floor at the outer verge", 2D) = "white" {}
        [NoScaleOffset] _Layout("Trail plan (shoulder, mud, gravel variation, forest edge)", 2D) = "black" {}
        _LayoutTransform("Plan scale XY and offset ZW", Vector) = (1,1,0,0)
        _LayoutShift("Authored region offset in metres (XZ)", Vector) = (0,0,0,0)
        _GravelMetres("Gravel width in metres", Float) = 2
        _LitterMetres("Forest width in metres", Float) = 3
        _MudMetres("Mud width in metres", Float) = 2.3
        _NormalStrength("Surface relief", Range(0,1.5)) = 0.85
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _LayoutTransform, _LayoutShift;
            float _GravelMetres, _LitterMetres, _MudMetres, _NormalStrength;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half fog : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings Vert(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
            o.positionCS = p.positionCS;
            o.positionWS = p.positionWS;
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.fog = ComputeFogFactor(p.positionCS.z);
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "TrailForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_GravelSurface);
            TEXTURE2D(_LitterMap); TEXTURE2D(_LitterSurface);
            TEXTURE2D(_MudMap); TEXTURE2D(_MudSurface); TEXTURE2D(_ForestEdge);
            TEXTURE2D(_Layout); SAMPLER(sampler_Layout);

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.positionWS.xz;
                float2 layoutPoint = p + _LayoutShift.xy;
                float2 layoutUV = layoutPoint * _LayoutTransform.xy + _LayoutTransform.zw;
                half4 plan = SAMPLE_TEXTURE2D(_Layout, sampler_Layout, layoutUV);
                half litter = plan.r, mud = plan.g, gravel = saturate(1 - litter - mud);
                float2 uv = p / _GravelMetres;
                float2 wornUV = float2(uv.y, -uv.x) * 1.5 + float2(.31, .67);
                float2 leafUV = p / _LitterMetres + float2(.17, .43);
                float2 mudUV = p / _MudMetres;

                half3 stone = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb,
                                  SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, wornUV).rgb, plan.b);
                stone = lerp(Luminance(stone).xxx, stone, .45h) * half3(.98, 1, 1.02);
                half3 leaves = SAMPLE_TEXTURE2D(_LitterMap, sampler_BaseMap, leafUV).rgb * half3(.85, 1.03, .90);
                // Match the nearby terrain's photographic leaf litter across the last few decimetres.
                float2 forestUV = layoutPoint / 3;
                if (layoutPoint.y < -47) forestUV = (layoutPoint + float2(0,75)) / 4;
                if (layoutPoint.y < -91) forestUV = (layoutPoint + float2(22,101)) / 5;
                if (layoutPoint.x > 45) forestUV = p / 5;
                half3 forestFloor = SAMPLE_TEXTURE2D(_ForestEdge, sampler_BaseMap, forestUV).rgb;
                leaves = lerp(leaves, forestFloor * half3(.42,.43,.31), plan.a);
                half3 soil = SAMPLE_TEXTURE2D(_MudMap, sampler_BaseMap, mudUV).rgb * 1.95h + .026h;
                half4 stoneDetail = SAMPLE_TEXTURE2D(_GravelSurface, sampler_BaseMap, uv);
                half4 wornDetail = SAMPLE_TEXTURE2D(_GravelSurface, sampler_BaseMap, wornUV);
                // The second gravel projection has its tangent along +Z and its bitangent along -X.
                wornDetail.xy = half2(1 - wornDetail.y, wornDetail.x);
                stoneDetail = lerp(stoneDetail, wornDetail, plan.b);
                half4 forestDetail = SAMPLE_TEXTURE2D(_LitterSurface, sampler_BaseMap, leafUV);
                half4 mudDetail = SAMPLE_TEXTURE2D(_MudSurface, sampler_BaseMap, mudUV);
                half4 relief = stoneDetail * gravel + forestDetail * litter + mudDetail * mud;
                half2 slope = (relief.rg * 2 - 1) * _NormalStrength;
                half3 normal = normalize(i.normalWS + half3(slope.x, 0, slope.y));

                SurfaceData s = (SurfaceData)0;
                s.albedo = (stone * gravel + leaves * litter + soil * mud) * lerp(.89h, 1.075h, plan.b);
                s.smoothness = (1 - relief.a) * lerp(.32h, .5h, mud) + .19h * mud;
                s.occlusion = lerp(.45h, 1.h, relief.b);
                s.normalTS = half3(0,0,1); s.alpha = 1;
                InputData d = (InputData)0;
                d.positionWS = i.positionWS; d.normalWS = normal;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.bakedGI = SampleSH(normal); d.vertexLighting = VertexLighting(i.positionWS, normal);
                d.shadowMask = half4(1,1,1,1);
                half4 color = UniversalFragmentPBR(d, s);
                color.rgb = MixFog(color.rgb, i.fog);
                return color;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            half4 DepthFrag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 NormalsFrag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * .5 + .5)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
