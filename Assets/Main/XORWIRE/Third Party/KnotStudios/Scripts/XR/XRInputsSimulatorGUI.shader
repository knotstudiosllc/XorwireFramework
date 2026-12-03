Shader "KnotStudios/XR Inputs GUI"
{
    Properties
    {
        _MainTex ("Font", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest Always

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float3 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = float4(v.uv, v.uv1.x);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float d = length(i.uv.xy);
                float aa = max(fwidth(d), 1e-4);
                float circle = saturate((1.0 - d) / aa + 0.5);
                circle *= i.uv.w > 0.0 ? saturate((d - i.uv.w) / aa + 0.5) : 1.0;

                float glyph = tex2D(_MainTex, i.uv.xy).a;
                float a = i.uv.z < 0.5 ? 1.0 : (i.uv.z < 1.5 ? glyph : circle);

                fixed4 c = i.color;
                c.a *= a;
                return c;
            }
            ENDCG
        }
    }
}
