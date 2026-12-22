using UnityEngine;

namespace RetroPSX.Rendering
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal sealed class RetroPSXShaderResources : ScriptableObject
    {
        internal const string ResourcePath = "RetroPSX/RetroPSXShaderResources";

        [SerializeField] private Shader resolve;
        [SerializeField] private Shader presentation;
        [SerializeField] private Shader volumetric;
        [SerializeField] private Shader volumetricComposite;
        [SerializeField] private Shader crt;
        [SerializeField] private Shader meshLight;
        [SerializeField] private ComputeShader fog3D;
        [SerializeField] private ComputeShader smoke;
        [SerializeField] private Texture2D defaultBlueNoise;

        private static RetroPSXShaderResources instance;

        internal Shader Resolve => resolve;
        internal Shader Presentation => presentation;
        internal Shader Volumetric => volumetric;
        internal Shader VolumetricComposite => volumetricComposite;
        internal Shader CRT => crt;
        internal Shader MeshLight => meshLight;
        internal ComputeShader Fog3D => fog3D;
        internal ComputeShader Smoke => smoke;
        internal Texture2D DefaultBlueNoise => defaultBlueNoise;

        internal static RetroPSXShaderResources Instance => instance != null ? instance : instance = Resources.Load<RetroPSXShaderResources>(ResourcePath);
    }
}
