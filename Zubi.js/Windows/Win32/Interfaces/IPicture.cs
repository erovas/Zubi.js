using System.Runtime.InteropServices;

namespace Windows.Win32.Interfaces
{
    [ComImport]
    [Guid("7BF80980-BF32-101A-8BBB-00AA00300CAB")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPicture
    {
        void get_Handle(out IntPtr phandle);
        void get_hPal(out IntPtr phpal);
        void get_Type(out short ptype);
        void get_Width(out int pwidth);
        void get_Height(out int pheight);
        void Render(IntPtr hdc, int x, int y, int cx, int cy,
            int xSrc, int ySrc, int cxSrc, int cySrc, IntPtr prcWBounds);
        void set_hPal(IntPtr phpal);
        void get_CurDC(out IntPtr phdc);
        void SelectPicture(IntPtr hdcIn, out IntPtr phdcOut, out IntPtr phbm);
        void get_KeepOriginalFormat(out bool pfkeep);
        void put_KeepOriginalFormat(bool fkeep);
        void PictureChanged();
        void SaveAsFile(IntPtr pstm, bool fSaveMemCopy, out int pcbSize);
        void get_Attributes(out uint pdwAttr);
    }
}