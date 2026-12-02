using System.Runtime.InteropServices;

namespace Windows.Win32.Structs
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        // paleta no usada (BI_RGB)
    }
}