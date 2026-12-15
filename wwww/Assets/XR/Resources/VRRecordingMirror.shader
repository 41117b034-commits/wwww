Shader "Hidden/Wushe/VRRecordingMirror"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertQuad
            #pragma fragment FragBilinear
            #pragma multi_compile_local _ RECORD_TEXTURE_ARRAY
            #if defined(RECORD_TEXTURE_ARRAY)
                #define SRC_TEXTURE2D_X_ARRAY 1
            #else
                #define SRC_TEXTURE2D_X_ARRAY 0
            #endif
            #include "Packages/com.unity.render-pipelines.universal/Shaders/XR/XRMirrorView.hlsl"
            ENDHLSL
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex HiddenArea
            #pragma fragment Black

            float4 HiddenArea(float4 vertex : POSITION) : SV_POSITION
            {
                return float4(vertex.xy * 2 - 1, 0, 1);
            }

            float4 Black() : SV_Target { return float4(0, 0, 0, 1); }
            ENDHLSL
        }
    }
    Fallback Off
}
