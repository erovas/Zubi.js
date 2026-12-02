using System.Runtime.InteropServices;
using Windows.Win32.Interfaces;

namespace Windows.Win32
{
    internal static class Ole32
    {
        [DllImport("oleaut32.dll", PreserveSig = false, CharSet = CharSet.Unicode)]
        public static extern void OleLoadPicturePath(
            string szURLorPath,
            IntPtr punkCaller,
            uint dwReserved,
            uint clrReserved,
            ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IPicture ppvRet);

        [DllImport("ole32.dll")]
        public static extern int CoInitializeEx(IntPtr pvReserved, uint dwCoInit);

        [DllImport("ole32.dll")]
        public static extern void CoUninitialize();
    }
}