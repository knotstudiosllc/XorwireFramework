#ifndef GLIM_SH_INCLUDED
#define GLIM_SH_INCLUDED

static float g_GlimSH_SpecularIntensity = 1.0;

void GlimSH_float(float3 BaseColor, float SpecularIntensity, out float3 Out)
{
    g_GlimSH_SpecularIntensity = SpecularIntensity;
    Out = BaseColor;
}

void GlimSH_half(half3 BaseColor, half SpecularIntensity, out half3 Out)
{
    g_GlimSH_SpecularIntensity = SpecularIntensity;
    Out = BaseColor;
}

static float g_GlimSH_SpecularOcclusion = 1.0;

void GlimSH_float(float3 BaseColor, float SpecularIntensity, float SpecularOcclusion, out float3 Out)
{
    g_GlimSH_SpecularIntensity = SpecularIntensity;
    g_GlimSH_SpecularOcclusion = SpecularOcclusion;
    Out = BaseColor;
}

void GlimSH_half(half3 BaseColor, half SpecularIntensity, half SpecularOcclusion, out half3 Out)
{
    g_GlimSH_SpecularIntensity = SpecularIntensity;
    g_GlimSH_SpecularOcclusion = SpecularOcclusion;
    Out = BaseColor;
}

static float g_GlimSH_MonoSH = 0.0;

void GlimSH_SetInputs(float specularIntensity, float specularOcclusion, float monoSH)
{
    g_GlimSH_SpecularIntensity = specularIntensity;
    g_GlimSH_SpecularOcclusion = specularOcclusion;
    g_GlimSH_MonoSH = monoSH;
}

void GlimSH_float(float3 BaseColor, float SpecularIntensity, float SpecularOcclusion, float MonoSH, out float3 Out)
{
    GlimSH_SetInputs(SpecularIntensity, SpecularOcclusion, MonoSH);
    Out = BaseColor;
}

void GlimSH_half(half3 BaseColor, half SpecularIntensity, half SpecularOcclusion, half MonoSH, out half3 Out)
{
    GlimSH_SetInputs(SpecularIntensity, SpecularOcclusion, MonoSH);
    Out = BaseColor;
}

void GlimSH_float(float3 BaseColor, float SpecularIntensity, float SpecularOcclusion, bool MonoSH, out float3 Out)
{
    GlimSH_SetInputs(SpecularIntensity, SpecularOcclusion, MonoSH ? 1.0 : 0.0);
    Out = BaseColor;
}

void GlimSH_half(half3 BaseColor, half SpecularIntensity, half SpecularOcclusion, bool MonoSH, out half3 Out)
{
    GlimSH_SetInputs(SpecularIntensity, SpecularOcclusion, MonoSH ? 1.0 : 0.0);
    Out = BaseColor;
}

#if defined(SHADERPASS) && defined(SHADERPASS_FORWARD) && defined(SHADERPASS_GBUFFER) && \
    (SHADERPASS == SHADERPASS_FORWARD || SHADERPASS == SHADERPASS_GBUFFER) && \
    defined(LIGHTMAP_ON) && defined(DIRLIGHTMAP_COMBINED) && \
    !defined(DYNAMICLIGHTMAP_ON) && !defined(_SCREEN_SPACE_IRRADIANCE)

#define GLIM_SH_ACTIVE 1

static half3 g_GlimSH_L0 = 0;
static half3 g_GlimSH_nL1 = 0;
static half  g_GlimSH_Valid = 0;

float GlimSH_EvaluateL1Geomerics(float L0, float3 L1, float3 n)
{
    float R0 = max(L0, 1e-5);
    float3 R1 = 0.5f * L1;
    float lenR1 = length(R1);
    float q = dot(R1 / max(lenR1, 1e-5), n) * 0.5 + 0.5;
    float p = 1.0f + 2.0f * lenR1 / R0;
    float a = (1.0f - lenR1 / R0) / (1.0f + lenR1 / R0);
    return R0 * (a + (1.0f - a) * (p + 1.0f) * pow(saturate(q), p));
}

half4 GlimSH_SampleDirectional(float2 staticLightmapUV)
{
#if defined(LIGHTMAP_BICUBIC_SAMPLING)
    return SampleLightmapBicubic(TEXTURE2D_LIGHTMAP_ARGS(LIGHTMAP_INDIRECTION_NAME, LIGHTMAP_SAMPLER_NAME), LIGHTMAP_SAMPLE_EXTRA_ARGS);
#else
    return SAMPLE_TEXTURE2D_LIGHTMAP(LIGHTMAP_INDIRECTION_NAME, LIGHTMAP_SAMPLER_NAME, LIGHTMAP_SAMPLE_EXTRA_ARGS);
#endif
}

half3 GlimSH_SampleGI(float2 staticLightmapUV, half3 normalWS)
{
    if (g_GlimSH_MonoSH < 0.5)
    {
        g_GlimSH_Valid = 0;
        return SampleLightmap(staticLightmapUV, float2(0, 0), normalWS);
    }

    half3 L0 = SampleSingleLightmap(TEXTURE2D_LIGHTMAP_ARGS(LIGHTMAP_NAME, LIGHTMAP_SAMPLER_NAME),
        LIGHTMAP_SAMPLE_EXTRA_ARGS, half4(1, 1, 0, 0), true);
    half3 nL1 = GlimSH_SampleDirectional(staticLightmapUV).xyz * 2.0h - 1.0h;

    float3 L1x = nL1.x * L0 * 2.0;
    float3 L1y = nL1.y * L0 * 2.0;
    float3 L1z = nL1.z * L0 * 2.0;

    float lumaL0 = dot(L0, 1.0);
    float3 lumaL1 = float3(dot(L1x, 1.0), dot(L1y, 1.0), dot(L1z, 1.0));
    float lumaSH = GlimSH_EvaluateL1Geomerics(lumaL0, lumaL1, normalWS);

    float3 sh = L0 + normalWS.x * L1x + normalWS.y * L1y + normalWS.z * L1z;
    float regularLumaSH = dot(sh, 1.0);
    sh *= lerp(1.0, lumaSH / max(regularLumaSH, 1e-5), saturate(regularLumaSH * 16.0));

    g_GlimSH_L0 = L0;
    g_GlimSH_nL1 = nL1;
    g_GlimSH_Valid = 1;

#define GLIMSH_DEBUG 0
#if GLIMSH_DEBUG == 1
    return L0;
#elif GLIMSH_DEBUG == 2
    return (nL1 * 0.5 + 0.5) * 5.0;
#elif GLIMSH_DEBUG == 3
    return DecodeDirectionalLightmap(L0, GlimSH_SampleDirectional(staticLightmapUV), normalWS);
#endif
    return max(sh, 0.0);
}

half3 GlimSH_Specular(BRDFData brdfData, half3 normalWS, half3 viewDirWS, half occlusion)
{
    half intensity = (half)g_GlimSH_SpecularIntensity;
    if (g_GlimSH_Valid <= 0 || intensity <= 0)
        return 0;
#if defined(_SPECULARHIGHLIGHTS_OFF)
    return 0;
#endif

    half lenL1 = length(g_GlimSH_nL1);
    half focus = saturate(lenL1);
    if (focus <= 1e-3h)
        return 0;
    half3 dir = g_GlimSH_nL1 / lenL1;
    half3 radiance = max(g_GlimSH_L0 + g_GlimSH_L0 * 2.0h * lenL1, 0.0h);

    BRDFData b = brdfData;
    half pr = lerp(b.perceptualRoughness, 1.0h, (1.0h - focus) * (1.0h - focus));
    b.perceptualRoughness = pr;
    b.roughness = max(PerceptualRoughnessToRoughness(pr), HALF_MIN_SQRT);
    b.roughness2 = max(b.roughness * b.roughness, HALF_MIN);
    b.normalizationTerm = b.roughness * half(4.0) + half(2.0);
    b.roughness2MinusOne = b.roughness2 - half(1.0);

    half NdotL = saturate(dot(normalWS, dir));
    half specTerm = DirectBRDFSpecular(b, normalWS, dir, viewDirWS);
    return b.specular * specTerm * radiance * NdotL * focus * occlusion * intensity;
}

half3 GlimSH_SpecularOcclusionDelta(BRDFData brdfData, float3 positionWS, half3 normalWS, half3 viewDirWS,
                                    half occlusion, float2 screenUV, bool hasScreenUV)
{
    half strength = (half)saturate(g_GlimSH_SpecularOcclusion);
    if (g_GlimSH_Valid <= 0 || strength <= 0)
        return 0;

    half3 R = reflect(-viewDirWS, normalWS);
    half fresnelTerm = Pow4(1.0h - saturate(dot(normalWS, viewDirWS)));

    half3 bakedAlongR = max(g_GlimSH_L0 + g_GlimSH_L0 * 2.0h * dot(g_GlimSH_nL1, R), 0.0h);

    half3 probeBlurred, probeSpec;
    if (hasScreenUV)
    {
        probeBlurred = GlossyEnvironmentReflection(R, positionWS, 1.0h, 1.0h, screenUV);
        probeSpec = GlossyEnvironmentReflection(R, positionWS, brdfData.perceptualRoughness, 1.0h, screenUV);
    }
    else
    {
        probeBlurred = GlossyEnvironmentReflection(R, positionWS, 1.0h, 1.0h);
        probeSpec = GlossyEnvironmentReflection(R, positionWS, brdfData.perceptualRoughness, 1.0h);
    }

    half visibility = saturate(Luminance(bakedAlongR) / max(Luminance(probeBlurred), 1e-4h));
    visibility = lerp(1.0h, visibility, strength);

    return EnvironmentBRDFSpecular(brdfData, fresnelTerm) * probeSpec * occlusion * (1.0h - visibility);
}

half4 GlimSH_UniversalFragmentPBR(InputData inputData, SurfaceData surfaceData)
{
    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    SurfaceData s = surfaceData;
    BRDFData brdfData;
    InitializeBRDFData(s, brdfData);
    color.rgb += GlimSH_Specular(brdfData, inputData.normalWS, inputData.viewDirectionWS, surfaceData.occlusion);
    color.rgb -= GlimSH_SpecularOcclusionDelta(brdfData, inputData.positionWS, inputData.normalWS,
        inputData.viewDirectionWS, surfaceData.occlusion, inputData.normalizedScreenSpaceUV, true);
    color.rgb = max(color.rgb, 0.0h);
    return color;
}

half3 GlimSH_GlobalIllumination(BRDFData brdfData, half3 bakedGI, half occlusion, float3 positionWS, half3 normalWS, half3 viewDirectionWS)
{
    half3 color = GlobalIllumination(brdfData, bakedGI, occlusion, positionWS, normalWS, viewDirectionWS);
    color += GlimSH_Specular(brdfData, normalWS, viewDirectionWS, occlusion);
    color -= GlimSH_SpecularOcclusionDelta(brdfData, positionWS, normalWS, viewDirectionWS, occlusion, float2(0, 0), false);
    return max(color, 0.0h);
}

#undef SAMPLE_GI
#define SAMPLE_GI(staticLmName, shName, normalWSName) GlimSH_SampleGI(staticLmName, normalWSName)

#if SHADERPASS == SHADERPASS_FORWARD
    #define UniversalFragmentPBR GlimSH_UniversalFragmentPBR
#else
    #define GlobalIllumination GlimSH_GlobalIllumination
#endif

#endif

#endif