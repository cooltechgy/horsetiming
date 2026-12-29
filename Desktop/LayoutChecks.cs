using System;
using System.Runtime.InteropServices;

static class LayoutChecks
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Verify()
    {
        if (IntPtr.Size != 8 || Marshal.SizeOf<Ndi.Frame>() != 72 ||
            Marshal.OffsetOf<Ndi.Frame>(nameof(Ndi.Frame.Data)).ToInt32() != 40 ||
            Marshal.SizeOf<Ndi.Options>() != 40 || Marshal.SizeOf<Ndi.Output>() != 24)
            throw new PlatformNotSupportedException("Use the Windows x64 build for NDI.");
    }
}
