Shader "Custom/GodRay"
{
    Properties
    {
        _Color ("Ray Color", Color) = (1.0, 0.90, 0.70, 0.14)
        _Speed ("Shimmer Speed", Range(0, 4)) = 0.7
    }
    SubShader
    {
        Tags { "Queue"="Transparent+50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            half _Speed;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Soft beam falloff horizontally and vertically (brightest near sky source)
                half horiz = sin(i.uv.x * 3.14159265);
                horiz = horiz * horiz;
                half vert = smoothstep(0.0, 0.25, i.uv.y) * smoothstep(1.0, 0.15, i.uv.y);
                half shimmer = 0.78 + 0.22 * sin(_Time.y * _Speed + i.uv.x * 4.5);

                half alpha = _Color.a * horiz * vert * shimmer;
                return fixed4(_Color.rgb, alpha);
            }
            ENDCG
        }
    }
}
