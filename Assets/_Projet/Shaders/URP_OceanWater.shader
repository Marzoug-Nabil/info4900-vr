Shader "Custom/URP_OceanWater"
{
    Properties
    {
        [Header(Water Colors and Depth)]
        _ShallowColor ("Shallow Water Color (Eau peu profonde)", Color) = (0.12, 0.62, 0.72, 0.45)
        _DeepColor ("Deep Ocean Color (Eau profonde)", Color) = (0.01, 0.11, 0.28, 0.95)
        _DepthDistance ("Depth Fade Distance (Profondeur dégradé)", Range(0.1, 30.0)) = 3.5
        _EclairageEau ("Éclairage de l'eau (soleil + ciel)", Range(0.0, 1.0)) = 1.0
        _ContrasteClapotis ("Contraste des clapotis", Range(1.0, 8.0)) = 3.0
        _WaterSmoothness ("Smoothness (Lissage / Brillance)", Range(0.0, 1.0)) = 0.92
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.02

        [Header(Surface Waves and Normals)]
        [NoScaleOffset] _BumpMap ("Normal Map (Clapotis)", 2D) = "bump" {}
        _BumpScale ("Normal Strength (Intensité normales)", Range(0.0, 2.0)) = 0.85
        _WaveTilingA ("Wave Tiling Layer 1", Vector) = (0.2, 0.2, 0, 0)
        _WaveSpeedA ("Wave Speed Layer 1", Vector) = (0.04, 0.02, 0, 0)
        _WaveTilingB ("Wave Tiling Layer 2", Vector) = (0.35, 0.35, 0, 0)
        _WaveSpeedB ("Wave Speed Layer 2", Vector) = (-0.025, -0.035, 0, 0)
        _NormalFadeStart ("Clapotis : début de l'atténuation (m)", Float) = 25
        _NormalFadeEnd ("Clapotis : fin de l'atténuation (m)", Float) = 150
        _SpecularAA ("Anti-scintillement des reflets", Range(0.0, 2.0)) = 1.0

        [Header(Foam Effects)]
        _FoamColor ("Foam Color (Couleur écume)", Color) = (0.95, 0.98, 1.0, 1.0)
        _FoamDistance ("Contact Foam Distance (Écume contact rivage)", Range(0.01, 2.0)) = 0.4
        _FoamNoiseScale ("Foam Noise Scale", Float) = 4.0
        _FoamSpeed ("Foam Speed", Float) = 0.5
        _FoamCrestCutoff ("Wave Crest Foam Cutoff (Écume crêtes)", Range(0.0, 1.0)) = 0.85

        [Header(Remous des mains et des objets)]
        _RemousForce ("Remous : relief des vaguelettes", Range(0.0, 3.0)) = 1.0
        _RemousEcume ("Remous : quantité d'écume", Range(0.0, 2.0)) = 1.0
        _RemousSeuilEcume ("Remous : hauteur où l'écume apparaît (m)", Range(0.0, 0.1)) = 0.015

        [Header(Fresnel and Environment Reflection)]
        _FresnelPower ("Fresnel Exponent (Effet Fresnel)", Range(1.0, 10.0)) = 4.0
        _FresnelColor ("Fresnel Horizon Tint", Color) = (0.75, 0.88, 1.0, 1.0)

        [Header(Underwater Refraction)]
        _RefractionStrength ("Underwater Refraction (Distorsion)", Range(0.0, 0.1)) = 0.025

        [Header(Gerstner Ocean Waves (GPU))]
        [Toggle(_ENABLE_GERSTNER_WAVES)] _EnableGerstnerWaves ("Enable Gerstner Waves (GPU)", Float) = 1
        _WaveHeightMultiplier ("Wave Height Multiplier", Range(0.0, 3.0)) = 1.0
        _WaveSpeedMultiplier ("Wave Speed Multiplier", Range(0.0, 3.0)) = 1.0
        _WaveFadeStart ("Vagues : début de l'atténuation (m)", Float) = 80
        _WaveFadeEnd ("Vagues : fin de l'atténuation (m)", Float) = 200
        _GerstnerWaveA ("Wave A (dirX, dirZ, steepness, wavelength)", Vector) = (1.0, 0.2, 0.20, 40.0)
        _GerstnerWaveB ("Wave B (dirX, dirZ, steepness, wavelength)", Vector) = (0.7, 0.7, 0.15, 22.0)
        _GerstnerWaveC ("Wave C (dirX, dirZ, steepness, wavelength)", Vector) = (-0.3, 0.9, 0.15, 12.0)
        _GerstnerWaveD ("Wave D (dirX, dirZ, steepness, wavelength)", Vector) = (-0.6, -0.6, 0.10, 6.0)
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent" 
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0

            #pragma vertex vert
            #pragma fragment frag

            // URP Keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ENVIRONMENTREFLECTIONS_OFF
            #pragma multi_compile_fog

            // Shader features
            #pragma shader_feature_local _ENABLE_GERSTNER_WAVES

            // VR / Stereo Instancing
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float4 screenPos    : TEXCOORD2;
                float2 uv           : TEXCOORD3;
                float fogFactor     : TEXCOORD4;
                float waveCrest     : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float _DepthDistance;
                float _EclairageEau;
                float _ContrasteClapotis;
                float _WaterSmoothness;
                float _Metallic;

                float _BumpScale;
                float4 _WaveTilingA;
                float4 _WaveSpeedA;
                float4 _WaveTilingB;
                float4 _WaveSpeedB;
                float _NormalFadeStart;
                float _NormalFadeEnd;
                float _SpecularAA;

                float4 _FoamColor;
                float _FoamDistance;
                float _FoamNoiseScale;
                float _FoamSpeed;
                float _FoamCrestCutoff;

                float _RemousForce;
                float _RemousEcume;
                float _RemousSeuilEcume;

                float _FresnelPower;
                float4 _FresnelColor;
                float _RefractionStrength;

                float _EnableGerstnerWaves;
                float _WaveHeightMultiplier;
                float _WaveSpeedMultiplier;
                float _WaveFadeStart;
                float _WaveFadeEnd;
                float4 _GerstnerWaveA;
                float4 _GerstnerWaveB;
                float4 _GerstnerWaveC;
                float4 _GerstnerWaveD;
            CBUFFER_END

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            // Vaguelettes simulées par RemousEau.cs (variables globales) : hauteur de l'eau autour du joueur.
            TEXTURE2D(_RemousTex);
            SAMPLER(sampler_RemousTex);
            float4 _RemousZone; // centre x, centre z, taille (m), 1 / taille ; taille 0 = pas de simulation
            float _RemousPas;   // 1 / résolution de la simulation

            // La pente des vaguelettes incline l'éclairage ; là où l'eau est bien soulevée ou creusée, de l'écume.
            void AppliquerRemous(float3 positionWS, inout float3 normalWS, inout float ecume)
            {
                if (_RemousZone.z <= 0.0)
                    return;
                float2 uv = (positionWS.xz - _RemousZone.xy) * _RemousZone.w + 0.5;
                if (any(uv < 0.0) || any(uv > 1.0))
                    return;

                float h = SAMPLE_TEXTURE2D_LOD(_RemousTex, sampler_RemousTex, uv, 0).r;
                float hx = SAMPLE_TEXTURE2D_LOD(_RemousTex, sampler_RemousTex, uv + float2(_RemousPas, 0), 0).r
                         - SAMPLE_TEXTURE2D_LOD(_RemousTex, sampler_RemousTex, uv - float2(_RemousPas, 0), 0).r;
                float hz = SAMPLE_TEXTURE2D_LOD(_RemousTex, sampler_RemousTex, uv + float2(0, _RemousPas), 0).r
                         - SAMPLE_TEXTURE2D_LOD(_RemousTex, sampler_RemousTex, uv - float2(0, _RemousPas), 0).r;
                float2 pente = float2(hx, hz) / (2.0 * _RemousZone.z * _RemousPas);

                float2 bord = min(uv, 1.0 - uv);
                float fondu = saturate(min(bord.x, bord.y) * 10.0); // pas de coupure nette au bord de la zone
                normalWS = normalize(normalWS - float3(pente.x, 0.0, pente.y) * (_RemousForce * fondu));
                ecume += saturate((abs(h) - _RemousSeuilEcume) * 40.0) * fondu;
            }

            void EvaluateGerstnerWave(float4 wave, float3 worldPos, float time, float heightMult, inout float3 disp, inout float3 normal)
            {
                float dirLen = max(0.0001, length(wave.xy));
                float2 dir = wave.xy / dirLen;
                float steepness = wave.z;
                float wavelength = max(0.1, wave.w);

                float k = 2.0 * PI / wavelength;
                float c = sqrt(9.81 / k);
                float w = c * k;
                float a = (steepness / k) * heightMult;

                float dotVal = dot(dir, worldPos.xz);
                float theta = k * dotVal - w * time;

                float cosTheta = cos(theta);
                float sinTheta = sin(theta);

                disp.x += dir.x * (a * cosTheta);
                disp.y += a * sinTheta;
                disp.z += dir.y * (a * cosTheta);

                // La pente suit la hauteur : vagues à 0 = surface plate (sinon fausses pentes par sommet).
                float pente = steepness * heightMult;
                normal.x -= dir.x * (pente * cosTheta);
                normal.z -= dir.y * (pente * cosTheta);
                normal.y -= pente * sinTheta;
            }

            // Anti-aliasing spéculaire (Kaplanyan 2016) : là où la normale varie trop vite entre
            // deux pixels, on rend la surface moins brillante pour éviter les reflets qui scintillent.
            float SmoothnessAA(float3 normalWS, float smoothness)
            {
                float3 du = ddx(normalWS);
                float3 dv = ddy(normalWS);
                float variance = _SpecularAA * 0.25 * (dot(du, du) + dot(dv, dv));
                float roughness = 1.0 - smoothness;
                float a2 = saturate(roughness * roughness * roughness * roughness + min(2.0 * variance, 0.18));
                return 1.0 - sqrt(sqrt(a2));
            }

            // Reflet du soleil ; l'intensité baisse quand le reflet s'élargit (énergie conservée).
            float SunSpecular(float NdotH, float smoothness)
            {
                float exponent = exp2(10.0 * smoothness + 1.0);
                float exponentRef = exp2(10.0 * _WaterSmoothness + 1.0);
                return pow(NdotH, exponent) * _WaterSmoothness * (exponent + 8.0) / (exponentRef + 8.0);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float crest = 0.0;

                #if defined(_ENABLE_GERSTNER_WAVES)
                float waveTime = _Time.y * _WaveSpeedMultiplier;
                float3 disp = float3(0, 0, 0);
                float3 waveNormal = float3(0, 1, 0);

                // Au loin, les cases du maillage sont trop grandes pour les vagues : on les aplatit
                // (même calcul sur EauJour et l'horizon, donc pas de jonction visible).
                float distanceVagues = distance(posWS.xz, GetCameraPositionWS().xz);
                float hauteur = _WaveHeightMultiplier * (1.0 - saturate((distanceVagues - _WaveFadeStart) / max(_WaveFadeEnd - _WaveFadeStart, 0.01)));

                EvaluateGerstnerWave(_GerstnerWaveA, posWS, waveTime, hauteur, disp, waveNormal);
                EvaluateGerstnerWave(_GerstnerWaveB, posWS, waveTime, hauteur, disp, waveNormal);
                EvaluateGerstnerWave(_GerstnerWaveC, posWS, waveTime, hauteur, disp, waveNormal);
                EvaluateGerstnerWave(_GerstnerWaveD, posWS, waveTime, hauteur, disp, waveNormal);

                posWS += disp;
                normalWS = normalize(waveNormal);

                float maxExpectedHeight = max(0.01, (_GerstnerWaveA.z / (2.0 * PI / max(0.1, _GerstnerWaveA.w)) +
                                                     _GerstnerWaveB.z / (2.0 * PI / max(0.1, _GerstnerWaveB.w)) +
                                                     _GerstnerWaveC.z / (2.0 * PI / max(0.1, _GerstnerWaveC.w))) * _WaveHeightMultiplier);
                crest = saturate((disp.y / maxExpectedHeight) * 1.3 - 0.2);
                #else
                crest = saturate(input.positionOS.y * 2.0 + 0.5);
                #endif

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = normalWS;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.waveCrest = crest;

                return output;
            }

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDirWS = normalize(GetCameraPositionWS() - input.positionWS);
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.00001);

                // Procedural Tangent/Bitangent calculation (robust for any mesh geometry)
                float3 baseNormalWS = normalize(input.normalWS);
                if (!isFrontFace)
                {
                    baseNormalWS = -baseNormalWS;
                }

                float3 tangentWS = normalize(cross(baseNormalWS, float3(0, 0, 1)));
                if (abs(baseNormalWS.z) > 0.9)
                {
                    tangentWS = normalize(cross(baseNormalWS, float3(0, 1, 0)));
                }
                float3 bitangentWS = cross(baseNormalWS, tangentWS);
                float3x3 tbn = float3x3(tangentWS, bitangentWS, baseNormalWS);

                // Sample dual scrolling normal maps for complex, non-repetitive ripple waves
                float2 uv1 = input.positionWS.xz * _WaveTilingA.xy + _Time.y * _WaveSpeedA.xy;
                float2 uv2 = input.positionWS.xz * _WaveTilingB.xy + _Time.y * _WaveSpeedB.xy;

                half3 normalMap1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv1), _BumpScale);
                half3 normalMap2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv2), _BumpScale * 0.75);
                half3 blendedNormalTS = normalize(normalMap1 + normalMap2);

                // Au loin, les clapotis deviennent plus petits qu'un pixel : on les aplatit progressivement.
                float distanceCam = distance(GetCameraPositionWS(), input.positionWS);
                float fadeNormales = 1.0 - saturate((distanceCam - _NormalFadeStart) / max(_NormalFadeEnd - _NormalFadeStart, 0.01));
                blendedNormalTS = normalize(lerp(half3(0, 0, 1), blendedNormalTS, fadeNormales));

                float3 finalNormalWS = normalize(mul(blendedNormalTS, tbn));
                float ecumeRemous = 0.0;
                AppliquerRemous(input.positionWS, finalNormalWS, ecumeRemous);
                // Calculé hors des branches : ddx/ddy doivent être évalués par tous les pixels.
                float smoothness = SmoothnessAA(finalNormalWS, _WaterSmoothness);

                // If viewed from underwater looking up at the water surface:
                if (!isFrontFace)
                {
                    float2 refractOffset = finalNormalWS.xz * (_RefractionStrength * 0.7);
                    float2 refractedUV = screenUV + refractOffset;
                    float3 aboveWaterColor = SampleSceneColor(refractedUV);

                    // Total Internal Reflection (Fresnel effect from below)
                    float fresnelUnder = pow(1.0 - saturate(dot(finalNormalWS, viewDirWS)), 3.0);

                    // Sun specular glint passing through water ceiling
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    Light mainLight = GetMainLight(shadowCoord);
                    float3 sunDir = -mainLight.direction;
                    float3 halfDir = normalize(sunDir + viewDirWS);
                    float NdotH = saturate(dot(finalNormalWS, halfDir));
                    float3 sunSpecular = mainLight.color * SunSpecular(NdotH, smoothness);

                    float3 ceilingColor = lerp(aboveWaterColor, _DeepColor.rgb, fresnelUnder * 0.85);
                    ceilingColor += sunSpecular * 1.5;
                    ceilingColor = MixFog(ceilingColor, input.fogFactor);

                    return half4(ceilingColor, 0.88);
                }

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                // -------------------------------------------------------------
                // 1. Water Depth & Underwater Refraction
                // -------------------------------------------------------------
                float surfaceEyeDepth = input.screenPos.w;
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                // Objet devant l'eau (ex. mains transparentes) : ce n'est pas un contact, pas d'écume.
                float depthDiff = sceneEyeDepth < surfaceEyeDepth ? _DepthDistance * 10.0 : sceneEyeDepth - surfaceEyeDepth;

                float depthFactor = saturate(depthDiff / max(_DepthDistance, 0.01));

                // Refraction distortion
                float2 refractOffset = finalNormalWS.xz * _RefractionStrength;
                float2 refractedUV = screenUV + refractOffset;
                float refractedSceneDepth = LinearEyeDepth(SampleSceneDepth(refractedUV), _ZBufferParams);
                if (refractedSceneDepth < surfaceEyeDepth)
                {
                    refractedUV = screenUV; // Avoid refracting foreground elements
                }
                float3 underwaterColor = SampleSceneColor(refractedUV);

                // Blend underwater color with depth color gradient
                float3 waterBaseColor = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthFactor);

                // Corps de l'eau éclairé par le soleil et le ciel selon la pente des clapotis :
                // sans ça l'eau est un aplat de couleur dès qu'on ne regarde pas vers le soleil.
                float diffus = saturate(dot(finalNormalWS, mainLight.direction) * 0.5 + 0.5);
                diffus = pow(diffus, _ContrasteClapotis);
                float3 eclairage = SampleSH(finalNormalWS) + mainLight.color * diffus * mainLight.shadowAttenuation;
                waterBaseColor *= lerp(1.0, eclairage, _EclairageEau);

                float waterAlpha = lerp(_ShallowColor.a, _DeepColor.a, depthFactor);
                float3 blendedWater = lerp(underwaterColor, waterBaseColor, waterAlpha);

                // -------------------------------------------------------------
                // 2. Contact Foam (Écume de rivage & obstacles) & Crest Foam
                // -------------------------------------------------------------
                float foamEdge = saturate(depthDiff / max(_FoamDistance, 0.001));
                
                // Procedural animated organic foam noise
                float2 foamNoiseUV = input.positionWS.xz * _FoamNoiseScale + _Time.y * _FoamSpeed * float2(0.25, 0.18);
                float foamNoise = sin(foamNoiseUV.x * 3.5 + foamNoiseUV.y * 2.2) * cos(foamNoiseUV.y * 3.2 - foamNoiseUV.x * 1.8);
                foamNoise = (foamNoise + 1.0) * 0.5;

                float contactFoam = saturate((1.0 - foamEdge) * 1.7 + (foamNoise * 0.4 - 0.2));
                contactFoam = smoothstep(0.35, 0.65, contactFoam);

                // Wave crest foam
                float crestFoam = smoothstep(_FoamCrestCutoff, 1.0, input.waveCrest) * foamNoise;
                float totalFoam = saturate(contactFoam + crestFoam + ecumeRemous * _RemousEcume * (0.4 + 0.6 * foamNoise));

                float3 withFoamColor = lerp(blendedWater, _FoamColor.rgb, totalFoam * _FoamColor.a);

                // -------------------------------------------------------------
                // 3. Directional Lighting & Sun Specular Glint
                // -------------------------------------------------------------
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                float NdotH = saturate(dot(finalNormalWS, halfDir));
                float3 sunSpecular = mainLight.color * SunSpecular(NdotH, smoothness) * mainLight.shadowAttenuation;

                // -------------------------------------------------------------
                // 4. Fresnel & Environmental Reflection (Sky / Reflection Probes)
                // -------------------------------------------------------------
                float fresnelTerm = pow(1.0 - saturate(dot(finalNormalWS, viewDirWS)), _FresnelPower);
                float3 reflectDirWS = reflect(-viewDirWS, finalNormalWS);
                float3 envReflection = GlossyEnvironmentReflection(reflectDirWS, input.positionWS, 1.0 - smoothness, 1.0);

                float3 finalColor = withFoamColor;
                finalColor += envReflection * fresnelTerm * _FresnelColor.rgb;
                finalColor += sunSpecular;

                // Fog
                finalColor = MixFog(finalColor, input.fogFactor);

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
