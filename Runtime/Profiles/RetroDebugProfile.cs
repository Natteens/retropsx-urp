using UnityEngine;

namespace RetroPSX
{
    [CreateAssetMenu(menuName = "RetroPSX/Profiles/Debug", fileName = "RetroDebugProfile")]
    [Icon(RetroPSXIcons.Debug)]
    public sealed class RetroDebugProfile : ScriptableObject
    {
        [SerializeField] private RetroDebugMode mode;
        [SerializeField, Range(0, 3), Tooltip("Packed local volumetric-light index for the current camera. Indexing is camera-dependent because lights are frustum-culled.")]
        private int volumetricLightIndex;

        public RetroDebugMode Mode
        {
            get => mode;
            set => mode = value;
        }
        public int VolumetricLightIndex
        {
            get => volumetricLightIndex;
            set => volumetricLightIndex = value;
        }
    }
}
