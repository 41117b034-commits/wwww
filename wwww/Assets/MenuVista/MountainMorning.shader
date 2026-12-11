Shader "MenuVista/Mountain Morning"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Surrounding ridges", 2D) = "grey" {}
        [NoScaleOffset] _Valley ("Forward valley", 2D) = "grey" {}
        _SurroundRotation ("Surround rotation", Range(-180,180)) = 70
        _ValleyHalfWidth ("Front horizontal half-angle tangent", Float) = 1.50
        _ValleyHalfHeight ("Front vertical half-angle tangent", Float) = 0.86
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _MainTex, _Valley;
            float _SurroundRotation, _ValleyHalfWidth, _ValleyHalfHeight;

            Varyings vert(Vertex input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.position);
                output.direction = input.position.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.direction);
                float u = frac(0.5 - atan2(direction.z, direction.x) / (2 * UNITY_PI) + _SurroundRotation / 360.0);
                float v = 0.5 + asin(clamp(direction.y, -1, 1)) / UNITY_PI;
                // Across the longitude wrap adjacent rays are still one pixel apart.
                // Implicit mip selection treats that jump as the width of the whole sky.
                float2 uv = float2(u, v);
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                half3 surround = tex2Dgrad(_MainTex, uv, dx, dy).rgb;
                // Join the opposite edges of the panorama around the back of the viewing terrace.
                float seam = 0.5 * (1.0 - smoothstep(0.0, 0.022, min(u, 1.0-u)));
                half3 opposite = tex2Dgrad(_MainTex, float2(1.0-u, v), float2(-dx.x, dx.y), float2(-dy.x, dy.y)).rgb;
                surround = lerp(surround, opposite, seam);

                // The sunlit side of the ridge keeps a warmer hue than the shaded valley.
                half luminance = dot(surround, half3(0.2126, 0.7152, 0.0722));
                half warmth = smoothstep(0.08, 0.75, (surround.r - surround.b) / max(0.05, luminance));
                surround = lerp(surround, luminance * half3(0.88, 0.99, 1.12), 0.60 * warmth);

                float2 front = 0.5 + 0.5 * direction.xy / (max(direction.z, 0.001) * float2(_ValleyHalfWidth, _ValleyHalfHeight));
                float2 edge = min(front, 1.0-front);
                float coverage = smoothstep(0.015, 0.18, min(edge.x, edge.y)) * step(0.001, direction.z);
                half3 valley = tex2D(_Valley, saturate(front)).rgb;
                return half4(lerp(surround, valley, coverage), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
