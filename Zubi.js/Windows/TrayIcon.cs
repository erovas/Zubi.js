using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Windows.DTOs;
using Windows.Enums;
using Windows.Win32;
using Windows.Win32.Enums;
using Windows.Win32.Structs;
using Zubi.js;

namespace Windows
{
    public sealed class TrayIcon : Plugin
    {
        #region Constantes Win32
        private const short PICTYPE_ICON = 3;
        private const uint COINIT_APARTMENTTHREADED = 0x2;
        private const int WM_USER = 0x0400;
        private const int WM_TRAYICON = WM_USER + 1;
        private const int WM_TASKBARCREATED = 0;


        // Menús
        private const uint MF_STRING = 0x00000000;
        private const uint MF_SEPARATOR = 0x00000800;
        private const uint MF_GRAYED = 0x00000001;
        private const uint MF_DEFAULT = 0x00001000;
        private const uint MF_CHECKED = 0x00000008;
        private const uint MF_POPUP = 0x00000010;
        private const uint TPM_LEFTALIGN = 0x0000;
        private const uint TPM_RIGHTBUTTON = 0x0002;
        private const uint TPM_RETURNCMD = 0x0100;
        private const uint TPM_NONOTIFY = 0x0080;

        private const uint IMAGE_ICON = 1;
        private const uint IMAGE_CURSOR = 2;
        private const uint LR_LOADFROMFILE = 0x00000010;
        private const uint LR_DEFAULTSIZE = 0x00000040;

        #endregion





        #region Campos privados

        private readonly Thread _messageThread;
        private IntPtr _hwnd;
        private NOTIFYICONDATA _nid;
        private bool _visible;

        private string _toolTip = string.Empty;
        private string? _iconPath;              // antes: private Icon? _icon;
        private IntPtr _hIcon = IntPtr.Zero;    // nuevo: handle nativo del icono

        private TrayMenu _TrayMenu = new();
        private readonly Dictionary<uint, TrayMenuItem> _menuIdMap = new();
        private uint _nextMenuItemId = 1;

        private static readonly object _lock = new object();
        private static uint _taskbarCreatedMessage;

        // Delegado del WndProc (debe mantenerse vivo para evitar que el GC lo recolecte)
        private readonly User32.WndProcDelegate _wndProcDelegate;

        #endregion

        #region Propiedades públicas

        public string ToolTip
        {
            get => _toolTip;
            set
            {
                _toolTip = value ?? string.Empty;
                
                if (_visible) 
                    UpdateIcon(NotifyIconFlag.NIF_TIP);
            }
        }

        public bool Visible
        {
            get => _visible;
            set
            {
                if (value) 
                    Show();
                else 
                    Hide();
            }
        }

        /// <summary>
        /// Ruta al archivo de imagen (PNG, JPG, BMP, GIF, ICO, TIFF, etc.).
        /// Acepta null o cadena vacía para quitar el icono.
        /// Lanza FileNotFoundException si la ruta no existe y
        /// ArgumentException si el archivo no es una imagen válida.
        /// </summary>
        public string? Icon
        {
            get => _iconPath;
            set
            {
                if (_iconPath == value) return;

                // Liberar icono anterior
                if (_hIcon != IntPtr.Zero)
                {
                    User32.DestroyIcon(_hIcon);
                    _hIcon = IntPtr.Zero;
                }

                _iconPath = value;

                if (!string.IsNullOrEmpty(value))
                {
                    _hIcon = LoadIconFromFile(value);
                }

                if (_visible) 
                    UpdateIcon(NotifyIconFlag.NIF_ICON);
            }
        }

        public TrayMenu Menu
        {
            get
            {
                if (_TrayMenu.Disposed)
                    _TrayMenu = new TrayMenu();

                return _TrayMenu;
            }
        }


        #endregion

        #region Eventos públicos

        public event EventHandler<MouseEvent>? MouseDown;
        public event EventHandler<MouseEvent>? MouseUp;
        public event EventHandler<MouseEvent>? Click;
        public event EventHandler<MouseEvent>? DoubleClick;
        public event EventHandler<MouseEvent>? MouseMove;

        #endregion

        #region Constructor y gestión del hilo de mensajes

        public TrayIcon()
        {
            _wndProcDelegate = WndProc;

            // Registrar el mensaje "TaskbarCreated" (se usa para restaurar el icono
            // si el Explorador de Windows se reinicia).
            if (_taskbarCreatedMessage == 0)
            {
                lock (_lock)
                {
                    if (_taskbarCreatedMessage == 0)
                        _taskbarCreatedMessage = User32.RegisterWindowMessage("TaskbarCreated");
                }
            }

            // Crear y arrancar el hilo que alojará la ventana invisible.
            _messageThread = new Thread(MessageLoopThread);
#pragma warning disable CA1416 // Validar la compatibilidad de la plataforma
            _messageThread.SetApartmentState(ApartmentState.STA);
#pragma warning restore CA1416 // Validar la compatibilidad de la plataforma
            _messageThread.IsBackground = true;
            _messageThread.Start();
        }

        private void MessageLoopThread()
        {
            // 1. Registrar la clase de ventana.
            var wndClass = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
                hInstance = IntPtr.Zero,
                lpszClassName = Guid.NewGuid().ToString(), //"NativeTrayIconWindowClass",
                style = 0
            };

            User32.RegisterClassEx(ref wndClass);

            // 2. Crear una ventana normal pero sin el estilo WS_VISIBLE.
            //    No se usa HWND_MESSAGE porque las ventanas "message-only" no reciben
            //    las notificaciones de Shell_NotifyIcon de forma fiable.
            _hwnd = User32.CreateWindowEx(
                0, // Estilos extendidos de la ventana
                wndClass.lpszClassName, // Nombre de la clase registrada, debe ser unica
                "TrayIconHost", // Título de la ventana, por defecto string vacio
                0, // Estilo de la ventana (WinStyles)
                0, 0,   // Posicion X, Y
                0, 0,   // Ancho y Alto
                IntPtr.Zero,    // Hwnd de la ventana padre (si lo hay)
                IntPtr.Zero,    // Hwnd de un menú asociado (si lo hay)
                IntPtr.Zero, 
                IntPtr.Zero);

            if (_hwnd == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "No se pudo crear la ventana del TrayIcon.");

            // 3. Inicializar NOTIFYICONDATA.
            _nid = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = 1,
                uFlags = NotifyIconFlag.NIF_MESSAGE | NotifyIconFlag.NIF_ICON | NotifyIconFlag.NIF_TIP,
                uCallbackMessage = WM_TRAYICON,
                szTip = _toolTip,
                szInfo = string.Empty,
                szInfoTitle = string.Empty,
                uTimeoutOrVersion = 4 // NOTIFYICON_VERSION_4
            };

            // 4. Bucle de mensajes.
            while (User32.GetMessage(out var msg, IntPtr.Zero, 0, 0))
            {
                User32.TranslateMessage(ref msg);
                User32.DispatchMessage(ref msg);
            }
        }

        #endregion

        #region WndProc (procesamiento de mensajes)

        private static int GetXbutton(IntPtr ptr)
        {
            int val32 = (ptr.ToInt32() >> 16) & 0xffff;
            return val32 == 0x0001 ? 3 /* X1 */ : 4 /* X2 */;   // 0x0002
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            // Restaurar el icono si el Explorador se reinicia.
            if (msg == _taskbarCreatedMessage)
            {
                if (_visible)
                {
                    _nid.uFlags = NotifyIconFlag.NIF_MESSAGE | NotifyIconFlag.NIF_ICON | NotifyIconFlag.NIF_TIP;
                    Shell32.Shell_NotifyIcon(NotifyIconMessage.NIM_ADD, ref _nid);
                }
                return IntPtr.Zero;
            }

            if (msg == WM_TRAYICON)
            {
                // En NOTIFYICON_VERSION_4, el evento de ratón viene en el LOWORD de lParam.
                var mouseMsg = (int)(lParam.ToInt64() & 0xFFFF);

                switch ((WinMsg)mouseMsg)
                {
                    case WinMsg.WM_LBUTTONDOWN:
                        RaiseMouseEvent(MouseEventType.MouseDown, button: 0, clickCount: 1);
                        break;
                    case WinMsg.WM_MBUTTONDOWN:
                        RaiseMouseEvent(MouseEventType.MouseDown, button: 1, clickCount: 1);
                        break;
                    case WinMsg.WM_RBUTTONDOWN:
                        RaiseMouseEvent(MouseEventType.MouseDown, button: 2, clickCount: 1);
                        break;
                    case WinMsg.WM_XBUTTONDOWN:
                        RaiseMouseEvent(MouseEventType.MouseDown, button: GetXbutton(wParam), clickCount: 1);
                        break;

                    //-----------------//

                    case WinMsg.WM_LBUTTONUP:
                        RaiseMouseEvent(MouseEventType.MouseUp, button: 0, clickCount: 1);
                        break;
                    case WinMsg.WM_MBUTTONUP:
                        RaiseMouseEvent(MouseEventType.MouseUp, button: 1, clickCount: 1);
                        break;
                    case WinMsg.WM_RBUTTONUP:
                        RaiseMouseEvent(MouseEventType.MouseUp, button: 2, clickCount: 1);
                        // Mostrar el menú contextual al soltar el botón derecho.
                        ShowContextMenu();
                        break;
                    case WinMsg.WM_XBUTTONUP:
                        RaiseMouseEvent(MouseEventType.MouseUp, button: GetXbutton(wParam), clickCount: 1);
                        break;

                    //-----------------//

                    case WinMsg.WM_LBUTTONDBLCLK:
                        RaiseMouseEvent(MouseEventType.DoubleClick, button: 0, clickCount: 2);
                        break;
                    case WinMsg.WM_MBUTTONDBLCLK:
                        RaiseMouseEvent(MouseEventType.DoubleClick, button: 1, clickCount: 2);
                        break;
                    case WinMsg.WM_RBUTTONDBLCLK:
                        RaiseMouseEvent(MouseEventType.DoubleClick, button: 2, clickCount: 2);
                        break;
                    case WinMsg.WM_XBUTTONDBLCLK:
                        RaiseMouseEvent(MouseEventType.DoubleClick, button: GetXbutton(wParam), clickCount: 2);
                        break;

                    //-----------------//

                    case WinMsg.WM_MOUSEMOVE:
                        RaiseMouseEvent(MouseEventType.MouseMove, button: -1, clickCount: 0);
                        break;
                }

                return IntPtr.Zero;
            }

            return User32.DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private void RaiseMouseEvent(MouseEventType type, int button, int clickCount)
        {
            User32.GetCursorPos(out var pt);
            var timestamp = User32.GetMessageTime();

            var alt = (User32.GetKeyState(0x12 /* VK_MENU */) & 0x8000) != 0;
            var ctrl = (User32.GetKeyState(0x11 /* VK_CONTROL */) & 0x8000) != 0;
            var shift = (User32.GetKeyState(0x10 /* VK_SHIFT */) & 0x8000) != 0;
            var meta = (User32.GetKeyState(0x5B /* VK_LWIN */) & 0x8000) != 0 || (User32.GetKeyState(0x5C /* VK_RWIN */) & 0x8000) != 0;

            var buttons = 0;
            if ((User32.GetKeyState(0x01 /* VK_LBUTTON */) & 0x8000) != 0) 
                buttons |= 1;
            if ((User32.GetKeyState(0x02 /* VK_RBUTTON */) & 0x8000) != 0) 
                buttons |= 2;
            if ((User32.GetKeyState(0x04 /* VK_MBUTTON */) & 0x8000) != 0) 
                buttons |= 4;
            if ((User32.GetKeyState(0x05 /* VK_XBUTTON1 */) & 0x8000) != 0)
                buttons |= 8;
            if ((User32.GetKeyState(0x06 /* VK_XBUTTON2 */) & 0x8000) != 0)
                buttons |= 16;

            var evt = new MouseEvent(
                type, timestamp, 
                pt.X, pt.Y, 
                pt.X, pt.Y, 
                pt.X, pt.Y,
                alt, ctrl, meta, shift, 
                button, buttons, clickCount);

            switch (type)
            {
                case MouseEventType.MouseDown: 
                    MouseDown?.Invoke(this, evt); break;
                case MouseEventType.MouseUp: 
                    MouseUp?.Invoke(this, evt); break;
                case MouseEventType.Click: 
                    Click?.Invoke(this, evt); break;
                case MouseEventType.DoubleClick: 
                    DoubleClick?.Invoke(this, evt); break;
                case MouseEventType.MouseMove: 
                    MouseMove?.Invoke(this, evt); break;
            }

            // Un clic simple se dispara después de un WM_LBUTTONUP o WM_RBUTTONUP
            // si no se produce un doble clic. Para simplificar, lo generamos
            // inmediatamente después del MouseUp del botón correspondiente.
            if (type == MouseEventType.MouseUp && clickCount == 1)
            {
                var clickEvt = new MouseEvent(
                    MouseEventType.Click, timestamp, 
                    pt.X, pt.Y,
                    pt.X, pt.Y,
                    pt.X, pt.Y,
                    alt, ctrl, meta, shift, 
                    button, buttons, 1);

                Click?.Invoke(this, clickEvt);
            }
        }

        #endregion

        #region Métodos públicos: Show / Hide / Update

        public void Show()
        {
            if (_visible) return;

            _nid.uFlags = NotifyIconFlag.NIF_MESSAGE | NotifyIconFlag.NIF_TIP;
            if (_hIcon != IntPtr.Zero)
            {
                _nid.uFlags |= NotifyIconFlag.NIF_ICON;
                _nid.hIcon = _hIcon;
            }
            _nid.szTip = _toolTip;

            if (!Shell32.Shell_NotifyIcon(NotifyIconMessage.NIM_ADD, ref _nid))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "No se pudo agregar el icono a la bandeja.");

            _visible = true;
        }

        public void Hide()
        {
            if (!_visible) 
                return;
            
            Shell32.Shell_NotifyIcon(NotifyIconMessage.NIM_DELETE, ref _nid);
            _visible = false;
        }

        private void UpdateIcon(NotifyIconFlag flags)
        {
            if ((flags & NotifyIconFlag.NIF_ICON) != 0 && _hIcon == IntPtr.Zero)
                flags &= ~NotifyIconFlag.NIF_ICON; // no enviar NIF_ICON sin handle

            _nid.uFlags = flags;
            if ((flags & NotifyIconFlag.NIF_TIP) != 0)
                _nid.szTip = _toolTip;

            if ((flags & NotifyIconFlag.NIF_ICON) != 0)
                _nid.hIcon = _hIcon;

            if (flags != 0)
                Shell32.Shell_NotifyIcon(NotifyIconMessage.NIM_MODIFY, ref _nid);
        }

        #endregion

        #region Notificaciones (globo / toast / tiempo real)

        /// <summary>
        /// Muestra un globo de notificación clásico (en Windows 10/11 se representa como toast).
        /// </summary>
        internal void ShowBalloonTip(string title, string text, uint timeoutMs = 5000, NIIF infoFlags = NIIF.INFO)
        {
            var nid = _nid;
            nid.uFlags = NotifyIconFlag.NIF_INFO;
            nid.szInfoTitle = title;
            nid.szInfo = text;
            nid.dwInfoFlags = infoFlags;
            nid.uTimeoutOrVersion = timeoutMs;

            Shell32.Shell_NotifyIcon(NotifyIconMessage.NIM_MODIFY, ref nid);
        }

        /// <summary>
        /// Muestra una notificación tipo "toast" (usa las mismas banderas que el globo,
        /// pero con un icono de usuario para diferenciarla visualmente).
        /// </summary>
        public void ShowToast(string title, string text)
        {
            ShowBalloonTip(title, text, 5000, NIIF.USER);
        }

        /// <summary>
        /// Muestra una notificación en tiempo real. Si no puede mostrarse de inmediato,
        /// se descarta (útil para eventos como "tu teléfono está sonando").
        /// </summary>
        public void ShowRealtimeNotification(string title, string text)
        {
            var nid = _nid;
            nid.uFlags = NotifyIconFlag.NIF_INFO | NotifyIconFlag.NIF_REALTIME;
            nid.szInfoTitle = title;
            nid.szInfo = text;
            nid.dwInfoFlags = NIIF.WARNING;
            nid.uTimeoutOrVersion = 0;

            Shell32.Shell_NotifyIcon(NotifyIconMessage.NIM_MODIFY, ref nid);
        }

        #endregion

        #region Menú contextual

        public void SetContextMenu(TrayMenu? menu)
        {
            _TrayMenu = menu;
        }

        private void ShowContextMenu()
        {
            if (_TrayMenu == null || _TrayMenu.Items.Count == 0) 
                return;

            _menuIdMap.Clear();
            _nextMenuItemId = 1;

            IntPtr hMenu = BuildMenuHandle(_TrayMenu.Items);
            
            if (hMenu == IntPtr.Zero) 
                return;

            try
            {
                User32.GetCursorPos(out var pt);
                User32.SetForegroundWindow(_hwnd);

                var cmd = User32.TrackPopupMenuEx(
                    hMenu,
                    TPM_LEFTALIGN | TPM_RIGHTBUTTON | TPM_RETURNCMD | TPM_NONOTIFY,
                    pt.X, pt.Y, _hwnd, IntPtr.Zero);

                if (cmd != 0 && _menuIdMap.TryGetValue((uint)cmd, out var clicked))
                    clicked.RaiseClick();
            }
            finally
            {
                // Libera recursivamente el árbol completo de menús.
                User32.DestroyMenu(hMenu);
                _menuIdMap.Clear();
            }
        }

        private IntPtr BuildMenuHandle(IEnumerable<TrayMenuItem> items)
        {
            IntPtr hMenu = User32.CreatePopupMenu();
            if (hMenu == IntPtr.Zero) return IntPtr.Zero;

            foreach (var item in items)
            {
                if (!item.Visible) 
                    continue;

                if (item.IsSeparator)
                {
                    User32.AppendMenu(hMenu, MF_SEPARATOR, 0, string.Empty);
                    continue;
                }

                uint flags = MF_STRING;
                if (!item.Enabled) 
                    flags |= MF_GRAYED;

                if (item.Default) 
                    flags |= MF_DEFAULT;

                if (item.Checked) 
                    flags |= MF_CHECKED;

                if (item.Items.Count > 0)
                {
                    // Submenú: no necesita ID propio, sólo abrir el submenú.
                    IntPtr hSub = BuildMenuHandle(item.Items);
                    User32.AppendMenu(hMenu, flags | MF_POPUP, (uint)hSub.ToInt64(), item.Text);
                }
                else
                {
                    // Ítem hoja: sí necesita ID para que TPM_RETURNCMD nos lo devuelva.
                    item.Id = _nextMenuItemId++;
                    _menuIdMap[item.Id] = item;
                    User32.AppendMenu(hMenu, flags, item.Id, item.Text);
                }
            }

            return hMenu;
        }

        #endregion

        #region Carga de imagen → HICON

        private static IntPtr LoadIconFromFile(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Icon file not found: {path}", path);

            string ext = Path.GetExtension(path).ToLowerInvariant();

            // ─── .ico / .cur: usar LoadImage (soporta ICOs modernos con PNG dentro) ───
            if (ext == ".ico" || ext == ".cur")
            {
                uint type = ext == ".cur" ? IMAGE_CURSOR : IMAGE_ICON;
                IntPtr hIcon = User32.LoadImage(IntPtr.Zero, path, type, 0, 0, LR_LOADFROMFILE | LR_DEFAULTSIZE);
                if (hIcon == IntPtr.Zero)
                    throw new ArgumentException($"Failed to load icon file: {path}", nameof(Icon), new Win32Exception(Marshal.GetLastWin32Error()));
                
                return hIcon;
            }

            // ─── Resto (png, jpg, bmp, gif, tiff, wmf, emf…): OleLoadPicturePath ───
            const int S_OK = 0;
            const int S_FALSE = 1;
            const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);

            // Asegurar COM en el hilo actual. Si ya está inicializado en STA, no hacemos nada.
            int hrInit = Ole32.CoInitializeEx(IntPtr.Zero, COINIT_APARTMENTTHREADED);

            if (hrInit < 0 && hrInit != RPC_E_CHANGED_MODE)
                Marshal.ThrowExceptionForHR(hrInit);

            bool needUninit = hrInit == S_OK || hrInit == S_FALSE;

            //bool needUninit = hrInit == 0; // S_OK

            try
            {
                var iidIPicture = new Guid("7BF80980-BF32-101A-8BBB-00AA00300CAB");
                Ole32.OleLoadPicturePath(path, IntPtr.Zero, 0, 0, ref iidIPicture, out var pic);

                try
                {
                    pic.get_Type(out short type);

                    if (type == PICTYPE_ICON)
                    {
                        // ICO/CUR: el handle ya es un HICON, hacemos una copia
                        pic.get_Handle(out IntPtr hOrig);
                        return User32.CopyIcon(hOrig);
                    }

                    // BITMAP (o metafile ya compuesto por GDI+): HBITMAP → HICON
                    pic.get_Handle(out IntPtr hBmp);
                    return HBitmapToHIcon(hBmp);
                }
                finally
                {
#pragma warning disable CA1416 // Validar la compatibilidad de la plataforma
                    Marshal.ReleaseComObject(pic);
#pragma warning restore CA1416 // Validar la compatibilidad de la plataforma
                }
            }
            catch (FileNotFoundException) { throw; }
            catch (Exception ex)
            {
                throw new ArgumentException($"The file is not a valid image: {path}", nameof(Icon), ex);
            }
            finally
            {
                if (needUninit) 
                    Ole32.CoUninitialize();
            }
        }

        private static IntPtr HBitmapToHIcon(IntPtr hBmp)
        {
            if (Gdi32.GetObject(hBmp, Marshal.SizeOf<BITMAP>(), out var bmp) == 0)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "No se pudo obtener información del bitmap.");

            if (bmp.bmWidth <= 0 || bmp.bmHeight <= 0)
                throw new ArgumentException("Bitmap has invalid dimensions.");

            IntPtr hMask = CreateZeroMask(bmp.bmWidth, bmp.bmHeight);
            try
            {
                var ii = new ICONINFO
                {
                    fIcon = true,
                    xHotspot = 0,
                    yHotspot = 0,
                    hbmMask = hMask,
                    hbmColor = hBmp
                };

                IntPtr hIcon = User32.CreateIconIndirect(ref ii);
                if (hIcon == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "No se pudo crear el HICON a partir del HBITMAP.");

                return hIcon;
            }
            finally
            {
                Gdi32.DeleteObject(hMask);
            }
        }

        private static IntPtr CreateZeroMask(int width, int height)
        {
            // Máscara 1bpp completamente a 0 = "todo opaco vía AND-mask",
            // lo que delega la transparencia al canal alfa del bitmap de color
            // (comportamiento estándar de iconos 32bpp en Vista+).
            var bmi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = height,
                    biPlanes = 1,
                    biBitCount = 1,
                    biCompression = 0 // BI_RGB
                }
            };
            return Gdi32.CreateDIBSection(IntPtr.Zero, ref bmi, 0, out _, IntPtr.Zero, 0);
        }

        #endregion


        protected override void Dispose(bool disposing)
        {
            _TrayMenu?.Dispose();
            Hide();

            if (_hwnd != IntPtr.Zero)
            {
                //User32.PostMessage(_hwnd, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
                User32.DestroyWindow(_hwnd);
                _hwnd = IntPtr.Zero;
            }

            if (_hIcon != IntPtr.Zero)
            {
                User32.DestroyIcon(_hIcon);
                _hIcon = IntPtr.Zero;
            }
        }

    }
}