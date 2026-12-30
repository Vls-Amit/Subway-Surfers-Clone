Shader "Custom/HardSurfaceClearCoat"
{
    Properties
    {
        _Color ("Base Color", Color) = (0.14, 0.17, 0.24, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0.85
        _Smoothness ("Base Smoothness", Range(0, 1)) = 0.65
        _CoatStrength ("Clear Coat Strength", Range(0, 2)) = 1.15
        _CoatPower ("Clear Coat Sharpness", Range(8, 256)) = 128
        _RimColor ("Fresnel Rim Color", Color) = (0.2, 0.9, 1.0, 1)
        _RimPower ("Rim Power", Range(1, 8)) = 3.5
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            fixed4 _Color;
            half _Metallic;
            half _Smoothness;
            half _CoatStrength;
            half _CoatPower;
            fixed4 _RimColor;
            half _RimPower;
            fixed4 _EmissionColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.worldNormal);
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float3 H = normalize(L + V);

                half ndl = saturate(dot(N, L));
                half ndh = saturate(dot(N, H));
                half ndv = saturate(dot(N, V));

                // Diffuse + ambient (reduced on high-metallic armor)
                half3 ambient = ShadeSH9(half4(N, 1.0));
                half3 diffuse = _Color.rgb * (1.0 - _Metallic * 0.7) * (ambient + _LightColor0.rgb * ndl);

                // Base PBR specular lobe
                half basePow = lerp(8.0, 72.0, _Smoothness);
                half3 baseSpec = _LightColor0.rgb * pow(ndh, basePow) * lerp(0.25, 1.0, _Metallic);

                // Sharp glossy Clear Coat lacquer lobe (dual-lobe specular)
                half fresnel = pow(1.0 - ndv, 4.0);
                half coatSpec = pow(ndh, _CoatPower) * _CoatStrength * (0.45 + 0.55 * fresnel);

                // Sleek Fresnel rim reflection tint
                half3 rim = _RimColor.rgb * pow(1.0 - ndv, _RimPower) * 0.55;

                // Subtle sky reflection bounce for clear coat feel
                float3 R = reflect(-V, N);
                half3 skyRefl = lerp(unity_FogColor.rgb * 0.4, half3(0.75, 0.88, 1.0), saturate(R.y * 0.5 + 0.5));
                half3 envCoat = skyRefl * (0.15 + 0.55 * fresnel) * _CoatStrength * 0.5;

                half3 col = diffuse + baseSpec + _LightColor0.rgb * coatSpec + envCoat + rim + _EmissionColor.rgb;
                fixed4 finalCol = fixed4(col, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
    FallBack "Standard"
}
