Shader "Wushe/Chapter Loading Shade"
{
    Properties { [PerRendererData] _MainTex ("UI texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "WusheViewOverlay"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position : SV_POSITION; fixed4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input input)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // RawImage UVs span the render target, independently for each eye.
                o.position = float4(input.uv * 2 - 1, .5, 1);
                o.color = input.color;
                return o;
            }
            fixed4 frag(Output input) : SV_Target { return input.color; }
            ENDCG
        }
    }
}
