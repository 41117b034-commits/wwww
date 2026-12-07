Shader "Wushe/Full Frame Film"
{
    Properties
    {
        [PerRendererData] _MainTex ("Movie", 2D) = "white" {}
        _PictureBounds ("Source picture bounds", Vector) = (0,0,1,1)
        _BackdropSampling ("Backdrop scale, offset and visibility", Vector) = (1,0,0,0)
        _BackdropTex ("Full-resolution surround", 2D) = "black" {}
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
            sampler2D _MainTex, _BackdropTex;
            float4 _PictureBounds, _MainTex_TexelSize, _BackdropSampling;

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
                float2 edge = clamp(i.uv, lo, hi);
                float2 outside = abs(i.uv - edge);
                fixed4 color = tex2D(_MainTex, edge);
                if (any(outside > halfPixel))
                {
                    float2 backdropUV = saturate(i.uv * _BackdropSampling.x + _BackdropSampling.yz);
                    color.rgb = tex2D(_BackdropTex, backdropUV).rgb * (.43 * _BackdropSampling.w);
                }
                return color * i.color;
            }
            ENDCG
        }
    }
}
