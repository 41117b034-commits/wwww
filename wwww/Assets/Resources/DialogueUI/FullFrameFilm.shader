Shader "Wushe/Full Frame Film"
{
    Properties
    {
        [PerRendererData] _MainTex ("Movie", 2D) = "white" {}
        _PictureBounds ("Source picture bounds", Vector) = (0,0,1,1)
    }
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
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct Input { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex;
            float4 _PictureBounds, _MainTex_TexelSize;

            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(Output i) : SV_Target
            {
                float2 halfPixel = abs(_MainTex_TexelSize.xy) * .5;
                float2 lo = _PictureBounds.xy + halfPixel, hi = _PictureBounds.zw - halfPixel;
                if (any(i.uv < _PictureBounds.xy) || any(i.uv > _PictureBounds.zw))
                    return fixed4(0, 0, 0, i.color.a);
                return tex2D(_MainTex, clamp(i.uv, lo, hi)) * i.color;
            }
            ENDCG
        }
    }
}
