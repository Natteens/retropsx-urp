using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RetroPSX.Rendering
{
    public sealed class RetroPSXRendererFeature : ScriptableRendererFeature
    {
        internal const RenderPassEvent SetupEvent = RenderPassEvent.BeforeRenderingPrePasses;
        internal const RenderPassEvent AtmosphereEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        internal const RenderPassEvent PostEvent = RenderPassEvent.AfterRenderingPostProcessing;

        [SerializeField] private RetroPSXPipelineProfile profile;
        [SerializeField] private bool renderGameCameras = true;

        private Material resolveMaterial;
        private Material presentationMaterial;
        private Material volumetricMaterial;
        private Material volumetricCompositeMaterial;
        private Material crtMaterial;
        private Material meshLightMaterial;
        private RetroPSXGlobalSetupPass setupPass;
        private RetroPSXGlobalSetupPass resetPass;
        private RetroPSXAtmospherePass atmospherePass;
        private RetroSmokeSimulationPass smokePass;
        private RetroPSXPostPass postPass;
        private RetroPSXNativeUIPass nativeUIPass;

        public RetroPSXPipelineProfile Profile => profile;

        public override void Create()
        {
            ReleaseResources();
            RetroPSXShaderResources shaders = RetroPSXShaderResources.Instance;
            resolveMaterial = CreateMaterial(shaders != null ? shaders.Resolve : null);
            presentationMaterial = CreateMaterial(shaders != null ? shaders.Presentation : null);
            volumetricMaterial = CreateMaterial(shaders != null ? shaders.Volumetric : null);
            volumetricCompositeMaterial = CreateMaterial(shaders != null ? shaders.VolumetricComposite : null);
            crtMaterial = CreateMaterial(shaders != null ? shaders.CRT : null);
            meshLightMaterial = CreateMaterial(shaders != null ? shaders.MeshLight : null);

            setupPass = new RetroPSXGlobalSetupPass("RetroPSX / Material Globals")
            {
                renderPassEvent = SetupEvent
            };
            resetPass = new RetroPSXGlobalSetupPass("RetroPSX / Reset Material Globals")
            {
                renderPassEvent = RenderPassEvent.AfterRendering
            };
            atmospherePass = new RetroPSXAtmospherePass(volumetricMaterial, volumetricCompositeMaterial, meshLightMaterial, shaders != null ? shaders.Fog3D : null)
            {
                renderPassEvent = AtmosphereEvent
            };
            smokePass = new RetroSmokeSimulationPass(shaders != null ? shaders.Smoke : null);
            atmospherePass.SetSmoke(smokePass);
            postPass = new RetroPSXPostPass(resolveMaterial, presentationMaterial, crtMaterial)
            {
                renderPassEvent = PostEvent
            };
            nativeUIPass = new RetroPSXNativeUIPass
            {
                renderPassEvent = (RenderPassEvent)((int)PostEvent + 1)
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (setupPass == null || resetPass == null)
                return;

            RetroPSXPipelineProfile profile = RetroPSXRuntime.Resolve(this.profile);
            bool overlay = renderingData.cameraData.renderType == CameraRenderType.Overlay;
            bool profileReady = profile != null && profile.Enabled && profile.IsComplete;
            RetroCameraPolicy policy = profileReady
                ? RetroCameraUtility.ResolvePolicy(
                    renderingData.cameraData.cameraType,
                    renderGameCameras,
                    profile.SceneViewPreview,
                    overlay,
                    renderingData.cameraData.targetTexture != null,
                    renderingData.cameraData.isAlphaOutputEnabled,
                    renderingData.cameraData.resolveFinalTarget)
                : default;
            setupPass.SetProfile(policy.WorldEffects ? profile : null, policy.FullPipeline, policy.InternalGrid);
            renderer.EnqueuePass(setupPass);

            if (policy.WorldEffects && !overlay && atmospherePass != null && atmospherePass.HasRequiredMaterials(profile))
            {
                if (smokePass != null)
                {
                    smokePass.SetProfile(profile);
                    renderer.EnqueuePass(smokePass);
                }
                atmospherePass.SetProfile(profile, policy.FullPipeline, policy.PreserveAlpha);
                atmospherePass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(atmospherePass);
            }

            if (policy.FullPipeline && postPass != null && postPass.HasRequiredMaterials(profile))
            {
                postPass.SetProfile(profile, policy.PreserveAlpha);
                postPass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(postPass);
            }

            bool supportsNativeUI = profile != null
                && profile.IsComplete
                && profile.UI != null
                && RetroCameraUtility.SupportsNativeWorldSpaceUI(renderingData.cameraData.cameraType, overlay);
            if (supportsNativeUI && nativeUIPass != null)
            {
                nativeUIPass.SetProfile(profile);
                nativeUIPass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(nativeUIPass);
            }

            resetPass.SetProfile(null, false, false);
            renderer.EnqueuePass(resetPass);
        }

        protected override void Dispose(bool disposing)
        {
            ReleaseResources();
            base.Dispose(disposing);
        }

        private static Material CreateMaterial(Shader shader)
        {
            return shader != null ? CoreUtils.CreateEngineMaterial(shader) : null;
        }

        private void ReleaseResources()
        {
            atmospherePass?.Dispose();
            atmospherePass = null;
            smokePass?.Dispose();
            smokePass = null;
            CoreUtils.Destroy(resolveMaterial);
            CoreUtils.Destroy(presentationMaterial);
            CoreUtils.Destroy(volumetricMaterial);
            CoreUtils.Destroy(volumetricCompositeMaterial);
            CoreUtils.Destroy(crtMaterial);
            CoreUtils.Destroy(meshLightMaterial);
            resolveMaterial = null;
            presentationMaterial = null;
            volumetricMaterial = null;
            volumetricCompositeMaterial = null;
            crtMaterial = null;
            meshLightMaterial = null;
        }
    }
}
