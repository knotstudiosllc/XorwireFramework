Shader "XORWIRE/TMP Lite"
{
    Properties
    {
        _FaceColor          ("Face Color", Color) = (1,1,1,1)
        _FaceDilate         ("Face Dilate", Range(-1,1)) = 0

        _OutlineColor       ("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth       ("Outline Thickness", Range(0,1)) = 0
        _OutlineSoftness    ("Outline Softness", Range(0,1)) = 0

        _WeightNormal       ("Weight Normal", float) = 0
        _WeightBold         ("Weight Bold", float) = .5

        _ShaderFlags        ("Flags", float) = 0
        _ScaleRatioA        ("Scale RatioA", float) = 1
        _ScaleRatioB        ("Scale RatioB", float) = 1
        _ScaleRatioC        ("Scale RatioC", float) = 1

        _MainTex            ("Font Atlas", 2D) = "white" {}
        _TextureWidth       ("Texture Width", float) = 512
        _TextureHeight      ("Texture Height", float) = 512
        _GradientScale      ("Gradient Scale", float) = 5
        _ScaleX             ("Scale X", float) = 1
        _ScaleY             ("Scale Y", float) = 1
        _PerspectiveFilter  ("Perspective Correction", Range(0, 1)) = 0.875
        _Sharpness          ("Sharpness", Range(-1,1)) = 0

        _VertexOffsetX      ("Vertex OffsetX", float) = 0
        _VertexOffsetY      ("Vertex OffsetY", float) = 0

        _CullMode           ("Cull Mode", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }

        Cull [_CullMode]
        ZWrite Off
        ZTest LEqual
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "TMPLite"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ OUTLINE_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FaceColor;
                float _FaceDilate;
                half4 _OutlineColor;
                float _OutlineWidth;
                float _OutlineSoftness;
                float _WeightNormal;
                float _WeightBold;
                float _ScaleRatioA;
                float _GradientScale;
                float _ScaleX;
                float _ScaleY;
                float _PerspectiveFilter;
                float _Sharpness;
                float _VertexOffsetX;
                float _VertexOffsetY;
            CBUFFER_END

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                float4 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                half4  faceColor    : COLOR;
                half4  outlineColor : COLOR1;
                float2 uv           : TEXCOORD0;
                half4  param        : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 posOS = v.positionOS.xyz;
                posOS.xy += float2(_VertexOffsetX, _VertexOffsetY);
                float3 posWS = TransformObjectToWorld(posOS);
                o.positionCS = TransformWorldToHClip(posWS);

                float2 pixelSize = o.positionCS.w;
                pixelSize /= float2(_ScaleX, _ScaleY) * abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float scale = rsqrt(dot(pixelSize, pixelSize)) * abs(v.uv.w) * _GradientScale * (_Sharpness + 1);
                if (UNITY_MATRIX_P[3][3] == 0)
                {
                    float facing = abs(dot(TransformObjectToWorldNormal(v.normalOS), normalize(GetCameraPositionWS() - posWS)));
                    scale = lerp(abs(scale) * (1 - _PerspectiveFilter), scale, facing);
                }

                float bold = step(v.uv.w, 0);
                float weight = (lerp(_WeightNormal, _WeightBold, bold) / 4.0 + _FaceDilate) * _ScaleRatioA * 0.5;

                scale /= 1 + _OutlineSoftness * _ScaleRatioA * scale;
                float bias = (0.5 - weight) * scale - 0.5;
                float outline = _OutlineWidth * _ScaleRatioA * 0.5 * scale;

                half4 faceColor = v.color * _FaceColor;
                faceColor.rgb *= faceColor.a;
                half4 outlineColor = _OutlineColor;
                outlineColor.a *= v.color.a;
                outlineColor.rgb *= outlineColor.a;

                o.faceColor = faceColor;
                o.outlineColor = lerp(faceColor, outlineColor, sqrt(min(1.0, outline * 2)));
                o.uv = v.uv.xy;
                o.param = half4(scale, bias - outline, bias + outline, bias);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half d = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.param.x;
                #ifdef OUTLINE_ON
                    half4 c = lerp(i.outlineColor, i.faceColor, saturate(d - i.param.z));
                    return c * saturate(d - i.param.y);
                #else
                    return i.faceColor * saturate(d - i.param.w);
                #endif
            }
            ENDHLSL
        }
    }

    CustomEditor "TMPro.EditorUtilities.TMP_SDFShaderGUI"
}
