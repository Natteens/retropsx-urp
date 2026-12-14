using System;
using UnityEngine;
using UnityEngine.Serialization;
using RetroPSX.Rendering;

namespace RetroPSX
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Light))]
    [Icon(RetroPSXIcons.VolumetricLight)]
    public sealed class RetroVolumetricLight : MonoBehaviour, IRetroCullable
    {
        private const float MaximumIntensity = 4f;
        private const float MaximumDensity = 2f;
        private const float MinimumEdgeSoftness = 0.001f;
        private const float MaximumBeamSharpness = 8f;
        private const float MaximumNoiseDistortion = 2f;
        private const float MinimumBlinkRate = 0.01f;
        private const float DefaultRangeFade = 0.15f;
        private const float MinimumSize = 0.01f;
        private const float MaximumConeIntensity = 2f;
        private const int MinimumSides = 3;
        private const int MaximumSides = 32;
        private const float MaximumFalloff = 8f;
        private const float MinimumCorePower = 0.25f;
        private const float MaximumCorePower = 8f;
        private const int CapVertices = 2;
        private const float HalfAngle = 0.5f;
        private const float MinimumCoreWidth = 0.1f;
        private const float DefaultCoreWidth = 0.4f;
        private const float EndOpacity = 0.35f;
        private static readonly Color WarmSource = new(1f, 0.92f, 0.8f);
        private static readonly Color CoolEnd = new(0.75f, 0.85f, 1f);
        private const float MinimumCullWeight = 0.01f;
        private const int SeedMask = 1023;
        private const float SeedScale = 0.137f;
        private const string MeshName = "RetroPSX Volumetric Cone";

        [Header("Mode")]
        [SerializeField, Tooltip("Raymarch: shadowed light scattered in the fog, any light type. Mesh Cone: cheap filled polygon beam for Spot Lights, no shadows. Hybrid: Mesh Cone core inside the shadowed Raymarch haze.")]
        private RetroVolumetricLightMode mode = RetroVolumetricLightMode.Raymarch;
        [Header("Lighting")]
        [SerializeField, Range(0f, MaximumIntensity), Tooltip("Brightness of the beam in every mode, on top of the Unity Light intensity.")]
        private float intensity = 1f;
        [SerializeField, Range(0f, MaximumDensity), Tooltip("How thick the beam looks. Scales the scattered light linearly in every mode.")]
        private float density = 1f;
        [Header("Shape")]
        [SerializeField, Range(MinimumEdgeSoftness, 1f), Tooltip("Width of the edge transition. In Stylized Shaft mode this is a fraction of the cone radius.")]
        private float edgeSoftness = 0.15f;
        [SerializeField, Range(0f, MaximumBeamSharpness), Tooltip("Falloff along the shaft. Zero gives even intensity before the fades.")]
        private float beamSharpness = 1f;
        [SerializeField, Tooltip("For Spot Lights. Gives the cone its own scattering density, independent of the global atmosphere.")]
        private bool stylizedShaft;
        [SerializeField, Range(0f, 1f), Tooltip("How strongly the shaft concentrates light toward its centerline.")]
        private float radialFalloff;
        [SerializeField, Range(0f, 1f), Tooltip("Distance over which the shaft fades in, as a fraction of the light range.")]
        private float sourceFade;
        [SerializeField, Range(0f, 1f), Tooltip("Distance over which the shaft fades out, as a fraction of the light range.")]
        private float rangeFade;
        [SerializeField, Range(0f, 1f), Tooltip("Shapes the cone toward a square cross-section aligned to the light.")]
        private float faceting;
        [Header("Color")]
        [SerializeField, Tooltip("Color and opacity along the beam, from the source (left) to the far end (right). Multiplies the Unity Light color in every mode.")]
        private Gradient colorGradient = CreateDefaultGradient();
        [SerializeField, Tooltip("Uses range-relative density and axial falloff. Disable for the original brightness and falloff.")]
        private bool rangeRelativeDensity;
        [Header("Shadows")]
        [SerializeField, Tooltip("Uses realtime shadows from the Unity Light. Legacy volumes require shadows to be enabled in this mode.")]
        private RetroVolumetricShadowMode volumetricShadows = RetroVolumetricShadowMode.UseLightShadows;
        [Header("Mesh Cone")]
        [SerializeField, Range(0f, MaximumConeIntensity), Tooltip("Extra brightness of the mesh beam, so it can be balanced against the raymarched haze.")]
        private float coneIntensity = 0.35f;
        [SerializeField, Min(0f), Tooltip("Radius of the beam where it leaves the lamp, in meters.")]
        private float coneSourceRadius = 0.08f;
        [SerializeField, Range(MinimumSides, MaximumSides), Tooltip("Facets of the cone. Low counts give the hard-edged polygon beams of PS1 and PS2 games.")]
        private int coneSides = 12;
        [SerializeField, Range(MinimumCoreWidth, 1f), Tooltip("Hybrid only. Width of the bright mesh core inside the shadowed raymarched haze, as a share of the cone.")]
        private float hybridCoreWidth = DefaultCoreWidth;
        [SerializeField, Range(0f, MaximumFalloff), Tooltip("How fast the mesh beam fades toward the end of the light range.")]
        private float coneAxialFalloff = 1.25f;
        [SerializeField, Range(MinimumCorePower, MaximumCorePower), FormerlySerializedAs("fresnelPower"), Tooltip("How strongly the filled beam concentrates toward its axis.")]
        private float corePower = 1.5f;
        [SerializeField, Min(0f), Tooltip("Distance over which the beam fades where it meets geometry.")]
        private float depthFade = 0.6f;
        [SerializeField, Min(0f), Tooltip("Distance over which the beam fades in from the camera, so standing inside it never blows out the view.")]
        private float cameraFadeDistance = 1.5f;
        [SerializeField, Range(0f, 1f), Tooltip("Dims the beam when looking straight along its axis.")]
        private float viewAngleFade = 0.6f;
        [SerializeField, Range(0f, 1f), Tooltip("Floating dust inside the mesh beam. Zero gives a clean, even beam.")]
        private float dustStrength = 0.35f;
        [SerializeField, Min(0f), Tooltip("Size of the dust specks. Higher values give finer dust.")]
        private float dustScale = 1.5f;
        [SerializeField, Tooltip("How fast the dust drifts along the beam, in meters per second.")]
        private float dustSpeed = 0.2f;
        [SerializeField, Range(0f, 1f), Tooltip("Random dimming of the mesh beam, like a failing bulb. Zero keeps it steady.")]
        private float flicker;
        [SerializeField, Min(0f), Tooltip("Flicker changes per second.")]
        private float flickerRate = 8f;
        [Header("Pattern")]
        [SerializeField, Range(0f, MaximumNoiseDistortion)] private float noiseDistortion;
        [SerializeField] private RetroVolumetricPattern pattern;
        [SerializeField, Range(0f, 1f)] private float patternStrength = 1f;
        [SerializeField] private bool blink;
        [SerializeField, Min(MinimumBlinkRate)] private float blinkRate = 4f;
        [SerializeField, Range(0f, 1f)] private float blinkDuty = 0.75f;

        [NonSerialized] private Color[] bakedGradient;
        [NonSerialized] private bool gradientDirty = true;
        private Light cachedLight;
        private Mesh coneMesh;
        private bool meshDirty = true;
        private float builtRange = -1f;
        private float builtAngle = -1f;
        private float seed;

        public Light Light
        {
            get
            {
                if (cachedLight == null)
                    cachedLight = GetComponent<Light>();
                return cachedLight;
            }
        }

        public RetroVolumetricLightMode Mode => mode;
        internal bool UsesRaymarch => mode == RetroVolumetricLightMode.Raymarch || mode == RetroVolumetricLightMode.Hybrid;
        internal bool UsesMeshCone => (mode == RetroVolumetricLightMode.MeshCone || mode == RetroVolumetricLightMode.Hybrid) && Light != null && Light.type == LightType.Spot;
        public float Intensity => intensity;
        public Gradient ColorGradient
        {
            get => colorGradient;
            set
            {
                colorGradient = value ?? new Gradient();
                gradientDirty = true;
            }
        }
        internal int GradientVersion { get; private set; }
        internal Color[] BakedGradient
        {
            get
            {
                if (gradientDirty || bakedGradient == null)
                    BakeGradient();
                return bakedGradient;
            }
        }
        public float Density => density;
        public float EdgeSoftness => edgeSoftness;
        public float BeamSharpness => beamSharpness;
        internal bool IsStylizedShaft => stylizedShaft && Light.type == LightType.Spot;
        internal Vector4 ShaftShape => new(radialFalloff, sourceFade, rangeFade, 0f);
        internal float Faceting => faceting;
        internal bool RangeRelativeDensity => rangeRelativeDensity;
        public RetroVolumetricShadowMode VolumetricShadows => volumetricShadows;
        public bool UsesLightShadows => volumetricShadows == RetroVolumetricShadowMode.UseLightShadows;
        public bool RequiresRealtimeShadows => UsesRaymarch && UsesLightShadows && (Light == null || (!IsStylizedShaft && Light.shadows == LightShadows.None));
        public float NoiseDistortion => noiseDistortion;
        public float PatternStrength => patternStrength;
        public RetroVolumetricPattern Pattern
        {
            get => pattern;
            set => pattern = value;
        }
        public bool Blink => blink;
        public float BlinkRate => blinkRate;
        public float BlinkDuty => blinkDuty;

        internal Mesh ConeMesh
        {
            get
            {
                Light light = Light;
                float range = light != null ? Mathf.Max(MinimumSize, light.range) : 1f;
                float angle = light != null ? light.spotAngle : 30f;
                if (meshDirty || coneMesh == null || !Mathf.Approximately(builtRange, range) || !Mathf.Approximately(builtAngle, angle))
                    BuildConeMesh(range, angle);
                return coneMesh;
            }
        }

        internal void ApplyMeshCone(MaterialPropertyBlock properties, float fogExtinction, float gradientRow)
        {
            Light light = Light;
            Transform cached = light.transform;
            float core = mode == RetroVolumetricLightMode.Hybrid ? hybridCoreWidth : 1f;
            Color linear = light.color.linear * (light.intensity * intensity * coneIntensity);
            Vector3 axis = cached.forward;
            Vector3 right = cached.right;
            Vector3 position = cached.position;
            float tangent = Mathf.Tan(light.spotAngle * Mathf.Deg2Rad * HalfAngle) * core;
            properties.SetColor(RetroPSXShaderIDs.MeshLightColor, new Color(linear.r, linear.g, linear.b, density));
            properties.SetVector(RetroPSXShaderIDs.MeshLightFade, new Vector4(corePower, depthFade, cameraFadeDistance, viewAngleFade));
            properties.SetVector(RetroPSXShaderIDs.MeshLightDust, new Vector4(dustStrength, dustScale, dustSpeed, coneAxialFalloff));
            properties.SetVector(RetroPSXShaderIDs.MeshLightFlicker, new Vector4(flicker, flickerRate, blink ? blinkRate : 0f, blinkDuty));
            properties.SetVector(RetroPSXShaderIDs.MeshLightAxis, new Vector4(axis.x, axis.y, axis.z, seed));
            properties.SetVector(RetroPSXShaderIDs.MeshLightPosition, new Vector4(position.x, position.y, position.z, Mathf.Max(MinimumSize, light.range)));
            properties.SetVector(RetroPSXShaderIDs.MeshLightCone, new Vector4(tangent, coneSourceRadius * core, edgeSoftness, Mathf.Max(0f, fogExtinction)));
            properties.SetVector(RetroPSXShaderIDs.MeshLightStyle, new Vector4(right.x, right.y, right.z, coneSides));
            properties.SetVector(RetroPSXShaderIDs.MeshLightGradient, new Vector4(gradientRow, 0f, 0f, 0f));
        }

        bool IRetroCullable.TryGetCullSphere(out Vector4 sphere, out float weight)
        {
            Light light = Light;
            sphere = default;
            weight = 0f;
            if (light == null || !light.enabled || (light.type != LightType.Point && light.type != LightType.Spot))
                return false;

            Vector3 position = light.transform.position;
            sphere = new Vector4(position.x, position.y, position.z, light.range);
            float rayWeight = UsesRaymarch ? intensity * Mathf.Max(density, MinimumCullWeight) : 0f;
            float coneWeight = UsesMeshCone ? coneIntensity : 0f;
            weight = light.intensity * Mathf.Max(rayWeight, coneWeight);
            return weight > 0f;
        }

        private void Reset()
        {
            stylizedShaft = true;
            rangeRelativeDensity = true;
            rangeFade = DefaultRangeFade;
            colorGradient = CreateDefaultGradient();
            gradientDirty = true;
        }

        private static Gradient CreateDefaultGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(WarmSource, 0f), new GradientColorKey(CoolEnd, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(EndOpacity, 1f) });
            return gradient;
        }

        private void OnEnable()
        {
            seed = (GetEntityId().GetHashCode() & SeedMask) * SeedScale;
            meshDirty = true;
            RetroAtmosphereRegistry<RetroVolumetricLight>.Register(this);
        }

        private void OnDisable()
        {
            RetroAtmosphereRegistry<RetroVolumetricLight>.Unregister(this);
            if (coneMesh != null)
                DestroyImmediate(coneMesh);
            coneMesh = null;
        }

        private void OnValidate()
        {
            intensity = Mathf.Clamp(intensity, 0f, MaximumIntensity);
            density = Mathf.Clamp(density, 0f, MaximumDensity);
            edgeSoftness = Mathf.Clamp(edgeSoftness, MinimumEdgeSoftness, 1f);
            beamSharpness = Mathf.Clamp(beamSharpness, 0f, MaximumBeamSharpness);
            coneIntensity = Mathf.Clamp(coneIntensity, 0f, MaximumConeIntensity);
            coneSourceRadius = Mathf.Max(0f, coneSourceRadius);
            coneSides = Mathf.Clamp(coneSides, MinimumSides, MaximumSides);
            coneAxialFalloff = Mathf.Clamp(coneAxialFalloff, 0f, MaximumFalloff);
            corePower = Mathf.Clamp(corePower, MinimumCorePower, MaximumCorePower);
            depthFade = Mathf.Max(0f, depthFade);
            cameraFadeDistance = Mathf.Max(0f, cameraFadeDistance);
            viewAngleFade = Mathf.Clamp01(viewAngleFade);
            dustStrength = Mathf.Clamp01(dustStrength);
            dustScale = Mathf.Max(0f, dustScale);
            flicker = Mathf.Clamp01(flicker);
            flickerRate = Mathf.Max(0f, flickerRate);
            noiseDistortion = Mathf.Clamp(noiseDistortion, 0f, MaximumNoiseDistortion);
            patternStrength = Mathf.Clamp01(patternStrength);
            blinkRate = Mathf.Max(MinimumBlinkRate, blinkRate);
            blinkDuty = Mathf.Clamp01(blinkDuty);
            hybridCoreWidth = Mathf.Clamp(hybridCoreWidth, MinimumCoreWidth, 1f);
            colorGradient ??= new Gradient();
            meshDirty = true;
            gradientDirty = true;
        }

        private void BakeGradient()
        {
            bakedGradient ??= new Color[RetroBeamGradientAtlas.Samples];
            int last = RetroBeamGradientAtlas.Samples - 1;
            for (int index = 0; index <= last; index++)
            {
                Color sample = colorGradient.Evaluate(index / (float)last);
                Color linear = sample.linear;
                bakedGradient[index] = new Color(linear.r, linear.g, linear.b, sample.a);
            }
            gradientDirty = false;
            GradientVersion++;
        }

        private void BuildConeMesh(float length, float spotAngle)
        {
            if (coneMesh == null)
                coneMesh = new Mesh { name = MeshName, hideFlags = HideFlags.HideAndDontSave };

            float circumscribe = 1f / Mathf.Cos(Mathf.PI / coneSides);
            float sourceRadius = Mathf.Max(coneSourceRadius, MinimumSize) * circumscribe;
            float endRadius = (Mathf.Tan(spotAngle * Mathf.Deg2Rad * HalfAngle) * length + coneSourceRadius) * circumscribe;
            int ring = coneSides + 1;
            int sourceCenter = ring * 2;
            int endCenter = sourceCenter + 1;
            var vertices = new Vector3[ring * 2 + CapVertices];
            var triangles = new int[coneSides * 12];
            for (int index = 0; index < ring; index++)
            {
                float angle = index / (float)coneSides * Mathf.PI * 2f;
                float cosine = Mathf.Cos(angle);
                float sine = Mathf.Sin(angle);
                vertices[index] = new Vector3(cosine * sourceRadius, sine * sourceRadius, 0f);
                vertices[ring + index] = new Vector3(cosine * endRadius, sine * endRadius, length);
            }
            vertices[sourceCenter] = Vector3.zero;
            vertices[endCenter] = new Vector3(0f, 0f, length);

            for (int index = 0; index < coneSides; index++)
            {
                int triangle = index * 12;
                triangles[triangle] = index;
                triangles[triangle + 1] = ring + index;
                triangles[triangle + 2] = index + 1;
                triangles[triangle + 3] = index + 1;
                triangles[triangle + 4] = ring + index;
                triangles[triangle + 5] = ring + index + 1;
                triangles[triangle + 6] = sourceCenter;
                triangles[triangle + 7] = index;
                triangles[triangle + 8] = index + 1;
                triangles[triangle + 9] = endCenter;
                triangles[triangle + 10] = ring + index + 1;
                triangles[triangle + 11] = ring + index;
            }

            coneMesh.Clear();
            coneMesh.vertices = vertices;
            coneMesh.triangles = triangles;
            coneMesh.RecalculateNormals();
            coneMesh.RecalculateBounds();
            builtRange = length;
            builtAngle = spotAngle;
            meshDirty = false;
        }

        private void OnDrawGizmosSelected()
        {
            if (!UsesMeshCone)
                return;
            Light light = Light;
            Gizmos.color = light.color;
            Gizmos.matrix = light.transform.localToWorldMatrix;
            Gizmos.DrawWireMesh(ConeMesh);
        }
    }
}
