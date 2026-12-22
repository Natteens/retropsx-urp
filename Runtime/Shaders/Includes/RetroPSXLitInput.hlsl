#ifndef RETROPSX_LIT_INPUT_INCLUDED
#define RETROPSX_LIT_INPUT_INCLUDED

// Uses the installed URP's own LitInput.hlsl, so it always matches that version's Lit passes, and only
// adds the RetroPSX properties to UnityPerMaterial. Core.hlsl comes first because it declares cbuffers too.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#define RETROPSX_CBUFFER_UnityPerMaterial cbuffer UnityPerMaterial { \
    half4 _PSXTint; \
    float _PSXResolution; \
    half _PSXJitter; \
    half _PSXExposure; \
    half _PSXSaturation; \
    half _PSXColorSteps;

#undef CBUFFER_START
#define CBUFFER_START(name) RETROPSX_CBUFFER_##name
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
#undef CBUFFER_START
#define CBUFFER_START(name) cbuffer name {

#endif
