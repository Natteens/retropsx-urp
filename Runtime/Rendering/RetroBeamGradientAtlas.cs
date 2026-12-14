using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace RetroPSX.Rendering
{
    internal sealed class RetroBeamGradientAtlas : IDisposable
    {
        internal const int Samples = 32;
        internal const int Rows = RetroVolumetricProfile.LocalLightCapacity;
        private const string TextureName = "RetroPSX.BeamGradients";

        private readonly RetroVolumetricLight[] owners = new RetroVolumetricLight[Rows];
        private readonly int[] versions = new int[Rows];
        private Texture2D texture;
        private bool dirty;

        internal RetroBeamGradientAtlas()
        {
            texture = new Texture2D(Samples, Rows, GraphicsFormat.R16G16B16A16_SFloat, TextureCreationFlags.None)
            {
                name = TextureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        internal Texture Texture => texture;

        internal static float RowCoordinate(int row) => (row + 0.5f) / Rows;

        internal float Assign(int row, RetroVolumetricLight light)
        {
            Color[] colors = light.BakedGradient;
            if (!ReferenceEquals(owners[row], light) || versions[row] != light.GradientVersion)
            {
                texture.SetPixels(0, row, Samples, 1, colors);
                owners[row] = light;
                versions[row] = light.GradientVersion;
                dirty = true;
            }
            return RowCoordinate(row);
        }

        internal void Upload()
        {
            if (!dirty)
                return;
            texture.Apply(false, false);
            dirty = false;
        }

        public void Dispose()
        {
            CoreUtils.Destroy(texture);
            texture = null;
            Array.Clear(owners, 0, owners.Length);
        }
    }
}
