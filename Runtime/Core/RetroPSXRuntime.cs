namespace RetroPSX
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public static partial class RetroPSXRuntime
    {
        private static RetroPSXPipelineProfile source;
        private static RetroPSXPipelineProfile copy;

        public static bool CRT { get; set; } = true;
        public static bool Scanlines { get; set; } = true;
        public static bool PhosphorMask { get; set; } = true;
        public static bool Curvature { get; set; } = true;
        public static bool Vignette { get; set; } = true;
        public static bool Dither { get; set; } = true;
        public static bool Quantize { get; set; } = true;

        public static RetroPSXPipelineProfile Source => source;
        public static bool IsOverriding => copy != null;

        public static RetroPSXPipelineProfile Profile
        {
            get
            {
                if (copy == null && source != null)
                {
                    copy = source.CreateRuntimeCopy();
                    RetroPSXRevision.Bump();
                }
                return copy;
            }
        }

        public static void Use(RetroPSXPipelineProfile profile)
        {
            if (profile == source)
                return;
            RestoreProfile();
            source = profile;
        }

        public static RetroPSXPipelineProfile Resolve(RetroPSXPipelineProfile profile)
        {
            if (source == null)
                source = profile;
            return copy != null && profile == source ? copy : profile;
        }

        public static void RestoreProfile()
        {
            if (copy == null)
                return;
            copy.DestroyRuntimeCopy();
            copy = null;
            RetroPSXRevision.Bump();
        }

        public static void Reset()
        {
            CRT = true;
            Scanlines = true;
            PhosphorMask = true;
            Curvature = true;
            Vignette = true;
            Dither = true;
            Quantize = true;
            RestoreProfile();
        }
    }
}
