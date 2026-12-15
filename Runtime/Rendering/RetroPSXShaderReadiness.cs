using UnityEngine;

namespace RetroPSX.Rendering
{
    internal static class RetroPSXShaderReadiness
    {
        internal static bool Ready(Material material)
        {
            if (material == null)
                return false;
#if UNITY_EDITOR
            bool ready = true;
            for (int pass = 0; pass < material.passCount; pass++)
            {
                if (UnityEditor.ShaderUtil.IsPassCompiled(material, pass))
                    continue;
                UnityEditor.ShaderUtil.CompilePass(material, pass);
                ready = false;
            }
            return ready;
#else
            return true;
#endif
        }
    }
}
