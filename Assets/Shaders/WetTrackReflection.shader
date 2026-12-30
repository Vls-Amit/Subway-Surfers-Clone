Shader "Custom/WetTrackReflection"
{
    Properties
    {
        _ReflectionTex ("Planar Reflection", 2D) = "black" {}
        _Tint ("Track Sheen Tint", Color) = (0.06, 0.09, 0.14, 1)
        _ReflectStrength ("Reflection Strength", Range(0, 1)) = 0.42
        _Alpha ("Opacity", Range(0, 1)) = 0.34
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _ReflectionTex;
            fixed4 _Tint;
            half _ReflectStrength;
            half _Alpha;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screenPos = ComputeScreenPos(o.pos);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.screenPos.xy / max(0.0001, i.screenPos.w);
                // Flip vertically for mirrored planar reflection camera
                uv.y = 1.0 - uv.y;

                // Subtle wet-asphalt micro-ripple distortion along the rails
                half ripple = sin(i.worldPos.z * 2.4 + _Time.y * 0.5) * 0.0025 +
                              cos(i.worldPos.x * 5.0 - i.worldPos.z * 1.1) * 0.0018;
                uv.x = clamp(uv.x + ripple, 0.001, 0.999);
                uv.y = clamp(uv.y + ripple * 0.6, 0.001, 0.999);

                fixed3 refl = tex2D(_ReflectionTex, uv).rgb;
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                half fresnel = pow(1.0 - saturate(V.y), 2.5);

                // Fade reflection smoothly across track edges so it blends seamlessly
                half edgeFade = saturate(1.0 - abs(i.worldPos.x) / 4.2);

                fixed3 col = lerp(_Tint.rgb, refl, saturate(_ReflectStrength + fresnel * 0.45));
                half alpha = _Alpha * edgeFade * (0.65 + 0.55 * fresnel);

                fixed4 finalCol = fixed4(col, saturate(alpha));
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
