Shader "XORWIRE/Mirror"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.92, 0.95, 1, 1)
        _FallbackColor ("Fallback Color (mirror off / far)", Color) = (0, 0, 0, 1)
        [Toggle] _FlipY ("Flip Y (if reflection is upside down on a graphics API)", Float) = 0
        [HideInInspector] _MirrorTex0 ("Left", 2D) = "black" {}
        [HideInInspector] _MirrorTex1 ("Right", 2D) = "black" {}
        [HideInInspector] _MirrorActive ("Active", Float) = 0
        [HideInInspector] _SkyMode ("Sky Mode", Float) = 0
        [HideInInspector][NoScaleOffset] _SkyCube ("Sky", Cube) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Mirror"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _FallbackColor;
                float _FlipY;
                float _MirrorActive;
                float _SkyMode;
                float4 _SkyParams;
                float4 _SkyTint;
                float4 _MirrorNormal;
                float4x4 _MirrorVP0;
                float4x4 _MirrorVP1;
            CBUFFER_END

            TEXTURE2D(_MirrorTex0);
            TEXTURE2D(_MirrorTex1);
            SAMPLER(sampler_linear_clamp);
            TEXTURECUBE(_SkyCube);
            SAMPLER(sampler_SkyCube);
            float4 _SkyCube_HDR;

            half3 SampleSky(float3 dir)
            {
                [branch] if (_SkyMode < 1.5)
                {
                    float s, c;
                    sincos(_SkyParams.x, s, c);
                    float3 d = float3(c * dir.x - s * dir.z, dir.y, s * dir.x + c * dir.z);
                    half4 enc = SAMPLE_TEXTURECUBE_LOD(_SkyCube, sampler_SkyCube, d, 0);
                    half3 col = _SkyCube_HDR.x > 0 ? DecodeHDREnvironment(enc, _SkyCube_HDR) : enc.rgb;
                    return col * _SkyTint.rgb * _SkyParams.y;
                }
                half4 env = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, dir, 0);
                return DecodeHDREnvironment(env, unity_SpecCube0_HDR);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 mirrorCS   : TEXCOORD0;
                nointerpolation float eye : TEXCOORD1;
                float fogFactor   : TEXCOORD2;
                float3 viewDirWS  : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);

                #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                    float eye = (float)unity_StereoEyeIndex;
                #else
                    float eye = 0;
                #endif
                o.eye = eye;
                float4x4 vp = eye > 0.5 ? _MirrorVP1 : _MirrorVP0;
                o.mirrorCS = mul(vp, float4(posWS, 1.0));
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.viewDirWS = posWS - GetCameraPositionWS();
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                [branch] if (_MirrorActive <= 0.0)
                    return half4(MixFog(_FallbackColor.rgb, i.fogFactor), 1);

                float2 uv = i.mirrorCS.xy / i.mirrorCS.w * 0.5 + 0.5;
                uv.y = _FlipY > 0.5 ? 1.0 - uv.y : uv.y;

                half4 refl;
                [branch] if (i.eye > 0.5)
                    refl = SAMPLE_TEXTURE2D(_MirrorTex1, sampler_linear_clamp, uv);
                else
                    refl = SAMPLE_TEXTURE2D(_MirrorTex0, sampler_linear_clamp, uv);

                [branch] if (_SkyMode > 0.5 && refl.a < 0.999)
                {
                    float3 r = reflect(normalize(i.viewDirWS), normalize(_MirrorNormal.xyz));
                    refl.rgb = lerp(SampleSky(r), refl.rgb, refl.a);
                }

                half3 col = lerp(_FallbackColor.rgb, refl.rgb * _Tint.rgb, saturate(_MirrorActive));
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
