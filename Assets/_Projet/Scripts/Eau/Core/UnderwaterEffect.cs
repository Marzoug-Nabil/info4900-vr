using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NaughtyWaterBuoyancy
{
    [DisallowMultipleComponent]
    [AddComponentMenu("NaughtyWaterBuoyancy/Underwater Effect")]
    public class UnderwaterEffect : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The water volume providing water surface level and wave height. If empty, will auto-find.")]
        [SerializeField] private WaterVolume waterVolume;

        [Tooltip("Target camera (e.g. Main Camera or VR Headset Camera). If empty, Camera.main is used.")]
        [SerializeField] private Camera targetCamera;

        [Tooltip("Directional sun light to dim with depth. If empty, will auto-find.")]
        [SerializeField] private Light sunLight;

        [Header("Depth Darkening Settings (Assombrissement en profondeur)")]
        [Tooltip("Depth (in meters) where maximum darkness/abyss is reached.")]
        [SerializeField] [Range(5f, 100f)] private float maxDepth = 25f;

        [Tooltip("Non-linear exponent for light absorption with depth (1 = linear, 0.7 = faster initial darkening).")]
        [SerializeField] [Range(0.3f, 2f)] private float depthCurve = 0.8f;

        [Header("Fog Settings (Brouillard sous-marin)")]
        [Tooltip("Fog color near the surface (shallow turquoise/cyan).")]
        [SerializeField] private Color shallowFogColor = new Color(0.08f, 0.48f, 0.58f, 1f);

        [Tooltip("Fog color in deep water / abyss (dark deep ocean navy/black).")]
        [SerializeField] private Color deepFogColor = new Color(0.008f, 0.035f, 0.08f, 1f);

        [Tooltip("Fog density near the surface (higher = less visibility).")]
        [SerializeField] [Range(0.005f, 0.2f)] private float shallowFogDensity = 0.035f;

        [Tooltip("Fog density at maximum depth (obscures vision in deep waters).")]
        [SerializeField] [Range(0.02f, 0.5f)] private float deepFogDensity = 0.22f;

        [Header("Lighting Dimming (Absorption solaire)")]
        [Tooltip("Percentage of sunlight remaining at maximum depth (0.0 = total darkness).")]
        [SerializeField] [Range(0f, 0.2f)] private float minSunLightIntensity = 0.02f;

        [Tooltip("Ambient light color at maximum depth.")]
        [SerializeField] private Color deepAmbientColor = new Color(0.005f, 0.015f, 0.03f, 1f);

        [Header("Post-Processing & Vignette (Vision aquatique)")]
        [Tooltip("Enable dynamic URP post-processing (Vignette & Exposure darkening).")]
        [SerializeField] private bool enablePostProcessing = true;

        [Tooltip("Vignette intensity near surface.")]
        [SerializeField] [Range(0f, 1f)] private float shallowVignetteIntensity = 0.25f;

        [Tooltip("Vignette intensity in deep water (darkens edges of vision).")]
        [SerializeField] [Range(0f, 1f)] private float deepVignetteIntensity = 0.65f;

        [Tooltip("Maximum exposure darkening in EV (e.g. -2.5 makes deep water very dark).")]
        [SerializeField] [Range(-5f, 0f)] private float maxExposureDarkening = -2.5f;

        [Header("Transitions")]
        [Tooltip("Speed of transition when crossing the water surface.")]
        [SerializeField] [Range(1f, 15f)] private float transitionSpeed = 5f;

        // Runtime states
        private bool isUnderwater = false;
        private float currentUnderwaterWeight = 0f; // 0 = air, 1 = underwater
        private float currentDepth = 0f;
        private float currentDepthFactor = 0f;

        // Cached original environment settings
        private bool originalFogEnabled;
        private FogMode originalFogMode;
        private Color originalFogColor;
        private float originalFogDensity;
        private CameraClearFlags originalClearFlags = CameraClearFlags.Skybox;
        private Color originalCameraBgColor;
        private float originalSunIntensity = 1f;
        private Color originalAmbientColor;
        private AmbientMode originalAmbientMode;

        // Internal Post-Processing Volume
        private Volume postProcessVolume;
        private VolumeProfile volumeProfile;
        private Vignette vignetteComponent;
        private ColorAdjustments colorAdjustmentsComponent;

        public bool IsUnderwater => isUnderwater;
        public float CurrentDepth => currentDepth;
        public float CurrentDepthFactor => currentDepthFactor;

        private void OnEnable()
        {
            if (!Application.isPlaying) return;

            FindReferences();
            CacheOriginalSettings();
            SetupPostProcessing();
        }

        private void OnDisable()
        {
            if (!Application.isPlaying) return;

            RestoreOriginalSettings();
            CleanupPostProcessing();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;

            FindReferences();
            CacheOriginalSettings();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null)
                {
                    targetCamera = FindFirstObjectByType<Camera>();
                }
                if (targetCamera == null) return;
                CacheOriginalSettings();
            }

            Vector3 camPos = targetCamera.transform.position;
            float waterLevel = transform.position.y;

            if (waterVolume != null)
            {
                try
                {
                    waterLevel = waterVolume.GetWaterLevel(camPos);
                }
                catch
                {
                    waterLevel = waterVolume.transform.position.y;
                }
            }

            currentDepth = Mathf.Max(0f, waterLevel - camPos.y);
            isUnderwater = currentDepth > 0f;

            // Smooth transition in/out of water
            float targetWeight = isUnderwater ? 1f : 0f;
            currentUnderwaterWeight = Mathf.MoveTowards(
                currentUnderwaterWeight,
                targetWeight,
                Time.deltaTime * transitionSpeed
            );

            // Calculate non-linear depth factor (0 near surface, 1 at max depth)
            float rawDepthFactor = Mathf.Clamp01(currentDepth / Mathf.Max(0.1f, maxDepth));
            currentDepthFactor = Mathf.Pow(rawDepthFactor, depthCurve);

            if (currentUnderwaterWeight > 0.001f)
            {
                ApplyUnderwaterAtmosphere(currentUnderwaterWeight, currentDepthFactor);
            }
            else
            {
                RestoreOriginalSettings();
            }
        }

        private void ApplyUnderwaterAtmosphere(float weight, float depthFactor)
        {
            // 1. Fog color & density based on depth
            Color currentFogColor = Color.Lerp(shallowFogColor, deepFogColor, depthFactor);
            float currentFogDensity = Mathf.Lerp(shallowFogDensity, deepFogDensity, depthFactor);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(originalFogColor, currentFogColor, weight);
            RenderSettings.fogDensity = Mathf.Lerp(originalFogDensity, currentFogDensity, weight);

            // 2. Camera background (prevents seeing bright skybox on underwater horizon)
            // Changé dès que la caméra passe sous la surface, sans attendre la transition :
            // sinon on voit le sol gris-marron du ciel sous l'eau pendant les premières images de la plongée.
            if (targetCamera != null)
            {
                if (isUnderwater)
                {
                    targetCamera.clearFlags = CameraClearFlags.SolidColor;
                    targetCamera.backgroundColor = currentFogColor;
                }
                else
                {
                    targetCamera.clearFlags = originalClearFlags;
                    targetCamera.backgroundColor = originalCameraBgColor;
                }
            }

            // 3. Sunlight dimming with depth
            if (sunLight != null)
            {
                float targetSunIntensity = Mathf.Lerp(originalSunIntensity, originalSunIntensity * minSunLightIntensity, depthFactor);
                sunLight.intensity = Mathf.Lerp(originalSunIntensity, targetSunIntensity, weight);
            }

            // 4. Ambient light dimming
            Color targetAmbient = Color.Lerp(originalAmbientColor, deepAmbientColor, depthFactor);
            RenderSettings.ambientLight = Color.Lerp(originalAmbientColor, targetAmbient, weight);

            // 5. URP Post-Processing adjustments
            if (enablePostProcessing && postProcessVolume != null)
            {
                postProcessVolume.weight = weight;

                if (vignetteComponent != null)
                {
                    vignetteComponent.active = true;
                    float targetVignette = Mathf.Lerp(shallowVignetteIntensity, deepVignetteIntensity, depthFactor);
                    vignetteComponent.intensity.overrideState = true;
                    vignetteComponent.intensity.value = targetVignette;
                    vignetteComponent.color.overrideState = true;
                    vignetteComponent.color.value = currentFogColor * 0.4f;
                }

                if (colorAdjustmentsComponent != null)
                {
                    colorAdjustmentsComponent.active = true;
                    float targetExposure = Mathf.Lerp(0f, maxExposureDarkening, depthFactor);
                    colorAdjustmentsComponent.postExposure.overrideState = true;
                    colorAdjustmentsComponent.postExposure.value = targetExposure;
                    colorAdjustmentsComponent.colorFilter.overrideState = true;
                    colorAdjustmentsComponent.colorFilter.value = Color.Lerp(shallowFogColor * 1.4f, deepFogColor * 1.8f, depthFactor);
                }
            }
        }

        private void FindReferences()
        {
            if (waterVolume == null)
            {
                waterVolume = FindFirstObjectByType<WaterVolume>();
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null)
                {
                    targetCamera = FindFirstObjectByType<Camera>();
                }
            }

            if (sunLight == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                foreach (Light l in lights)
                {
                    if (l.type == LightType.Directional)
                    {
                        sunLight = l;
                        break;
                    }
                }
            }
        }

        private void CacheOriginalSettings()
        {
            originalFogEnabled = RenderSettings.fog;
            originalFogMode = RenderSettings.fogMode;
            originalFogColor = RenderSettings.fogColor;
            originalFogDensity = RenderSettings.fogDensity;
            originalAmbientColor = RenderSettings.ambientLight;
            originalAmbientMode = RenderSettings.ambientMode;

            if (targetCamera != null)
            {
                originalClearFlags = targetCamera.clearFlags;
                originalCameraBgColor = targetCamera.backgroundColor;
            }

            if (sunLight != null)
            {
                originalSunIntensity = sunLight.intensity;
            }
        }

        private void RestoreOriginalSettings()
        {
            RenderSettings.fog = originalFogEnabled;
            RenderSettings.fogMode = originalFogMode;
            RenderSettings.fogColor = originalFogColor;
            RenderSettings.fogDensity = originalFogDensity;
            RenderSettings.ambientLight = originalAmbientColor;

            if (targetCamera != null)
            {
                targetCamera.clearFlags = originalClearFlags;
                targetCamera.backgroundColor = originalCameraBgColor;
            }

            if (sunLight != null)
            {
                sunLight.intensity = originalSunIntensity;
            }

            if (postProcessVolume != null)
            {
                postProcessVolume.weight = 0f;
            }
        }

        private void SetupPostProcessing()
        {
            if (!enablePostProcessing) return;

            if (postProcessVolume == null)
            {
                GameObject volGo = new GameObject("Underwater_PostProcessVolume");
                volGo.hideFlags = HideFlags.DontSave;
                volGo.layer = 0;
                volGo.transform.SetParent(this.transform);

                postProcessVolume = volGo.AddComponent<Volume>();
                postProcessVolume.isGlobal = true;
                postProcessVolume.priority = 100f;
                postProcessVolume.weight = 0f;

                volumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                volumeProfile.name = "UnderwaterProfile_Runtime";
                postProcessVolume.profile = volumeProfile;

                vignetteComponent = volumeProfile.Add<Vignette>(true);
                vignetteComponent.active = true;
                vignetteComponent.smoothness.overrideState = true;
                vignetteComponent.smoothness.value = 0.5f;

                colorAdjustmentsComponent = volumeProfile.Add<ColorAdjustments>(true);
                colorAdjustmentsComponent.active = true;
            }
        }

        private void CleanupPostProcessing()
        {
            if (postProcessVolume != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(postProcessVolume.gameObject);
                }
                else
                {
                    DestroyImmediate(postProcessVolume.gameObject);
                }
                postProcessVolume = null;
            }

            if (volumeProfile != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(volumeProfile);
                }
                else
                {
                    DestroyImmediate(volumeProfile);
                }
                volumeProfile = null;
            }
        }
    }
}
