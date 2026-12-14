namespace RetroPSX
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class RetroPSXRevision
    {
        internal static int Value { get; private set; }

        internal static void Bump() => Value++;
    }
}
