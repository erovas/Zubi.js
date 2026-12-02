using System.Runtime.InteropServices;
using Windows.Win32.Structs;

namespace Windows.Win32
{
    internal static class Gdi32
    {
        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern int GetObject(IntPtr h, int c, out BITMAP pv);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern bool DeleteObject(IntPtr ho);
    }
}