Shader "Wushe/Full Frame Film"
{
    Properties
    {
        [PerRendererData] _MainTex ("Movie", 2D) = "white" {}
        _PictureBounds ("Source picture bounds", Vector) = (0,0,1,1)
        _SurroundTex ("Soft peripheral colour", 2D) = "black" {}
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
            sampler2D _MainTex, _SurroundTex;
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
                float2 edge = clamp(i.uv, lo, hi);
                float2 outside = abs(i.uv - edge);
                fixed4 color = tex2D(_MainTex, edge);
                if (any(outside > halfPixel))
                {
                    float2 size = _PictureBounds.zw - _PictureBounds.xy;
                    float distance = length(outside / size);
                    float softness = smoothstep(0, .55, distance);
                    float2 at = saturate((edge - _PictureBounds.xy) / size);
                    at = lerp(at, float2(.5, .5), .05 + .20 * softness);
                    fixed3 surround = tex2Dlod(_SurroundTex, float4(at, 0, lerp(2.2, 4.2, softness))).rgb;
                    color.rgb = lerp(color.rgb, surround * (1 - .32 * softness), smoothstep(0, .045, distance));
                }
                return color * i.color;
            }
            ENDCG
        }
    }
}
