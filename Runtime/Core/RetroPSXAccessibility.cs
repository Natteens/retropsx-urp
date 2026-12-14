namespace RetroPSX
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public static class RetroPSXAccessibility
    {
        public static bool CRT { get; set; } = true;
        public static bool Scanlines { get; set; } = true;
        public static bool PhosphorMask { get; set; } = true;
        public static bool Curvature { get; set; } = true;
        public static bool Vignette { get; set; } = true;
        public static bool Dither { get; set; } = true;
        public static bool Quantize { get; set; } = true;

        public static void Reset()
        {
            CRT = true;
            Scanlines = true;
            PhosphorMask = true;
            Curvature = true;
            Vignette = true;
            Dither = true;
            Quantize = true;
        }
    }
}
