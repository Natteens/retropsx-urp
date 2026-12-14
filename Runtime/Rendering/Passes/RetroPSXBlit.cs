using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace RetroPSX.Rendering
{
    internal static class RetroPSXBlit
    {
        private static readonly Vector4 IdentityScaleBias = new(1f, 1f, 0f, 0f);

        internal static void Add(
            RenderGraph graph,
            string name,
            TextureHandle source,
            TextureHandle destination,
            Material material,
            TextureHandle extra0,
            TextureHandle extra1,
            TextureHandle extra2,
            TextureHandle extra3,
            bool useAllGlobalTextures,
            int globalAfterPass = 0)
        {
            using var builder = graph.AddRasterRenderPass<PassData>(name, out PassData data);
            data.Source = source;
            data.Material = material;
            builder.UseTexture(source, AccessFlags.Read);
            Use(builder, extra0, source, TextureHandle.nullHandle, TextureHandle.nullHandle, TextureHandle.nullHandle);
            Use(builder, extra1, source, extra0, TextureHandle.nullHandle, TextureHandle.nullHandle);
            Use(builder, extra2, source, extra0, extra1, TextureHandle.nullHandle);
            Use(builder, extra3, source, extra0, extra1, extra2);
            if (useAllGlobalTextures)
                builder.UseAllGlobalTextures(true);
            builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
            if (globalAfterPass != 0)
                builder.SetGlobalTextureAfterPass(destination, globalAfterPass);
            builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) =>
                Blitter.BlitTexture(context.cmd, pass.Source, IdentityScaleBias, pass.Material, 0));
        }

        private static void Use(IRasterRenderGraphBuilder builder, TextureHandle texture, TextureHandle source, TextureHandle first, TextureHandle second, TextureHandle third)
        {
            if (texture.IsValid() && texture != source && texture != first && texture != second && texture != third)
                builder.UseTexture(texture, AccessFlags.Read);
        }

        private sealed class PassData
        {
            internal TextureHandle Source;
            internal Material Material;
        }
    }
}
