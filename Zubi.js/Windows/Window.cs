using Windows.DTOs;
using Windows.Enums;
using Windows.Win32;
using Zubi.js;

namespace Windows
{
    public sealed class Window : Plugin
    {
        private static bool Initialized;
        private readonly IntPtr Handle;
        private static WindowEventHook? hook;
        private static WindowSizingController? dragResize;

        #region Events

        public event EventHandler<WindowSizeEvent>? SizeChanged;
        public event EventHandler<WindowLocationEvent>? LocationChanged;
        public event EventHandler<WindowRectEvent>? RectChanged;
        public event EventHandler<WindowStateEvent>? StateChanged;
        public event EventHandler<WindowIsActiveEvent>? IsActiveChanged;
        public event EventHandler<WindowEnabledEvent>? EnabledChanged;
        public event EventHandler<WindowVisibleEvent>? VisibleChanged;

        #endregion

        public Window()
        {
            // Comprobar que es la plataforma correcta
            if (App.Platform != Platform.Windows)
                throw new InvalidOperationException("Unsupported platform.");

            if (Initialized)
                throw new InvalidOperationException("An instance of Window already exists.");

            Handle = Utils32.GetHandle(App.Process, App.Browser);
            Utils32.CheckWindowHandle(Handle);
            hook = new(Handle)
            {
                SizeChanged = e =>
                {
                    SizeChanged?.Invoke(this, e.Size);
                    RectChanged?.Invoke(this, e);
                },
                Moved = e =>
                {
                    LocationChanged?.Invoke(this, e.Location);
                    RectChanged?.Invoke(this, e);
                },
                StateChanged = e => StateChanged?.Invoke(this, e),
                ActiveChanged = e => IsActiveChanged?.Invoke(this, e),
                VisibilityChanged = e => VisibleChanged?.Invoke(this, e),
            };

            dragResize = new WindowSizingController(Handle);
            Initialized = true;
            hook.Start();
        }

        #region Properties

        public WindowState State
        {
            get => Utils32.GetWindowState(Handle);
            set => Utils32.SetWindowState(Handle, value);
        }

        public WindowRect Rect
        {
            get => Utils32.GetWindowRect(Handle);
            set => Utils32.SetWindowRect(Handle, value);
        }

        public WindowSize Size
        {
            get => Rect.Size;
            set => SetSize(value.Width, value.Height);
        }

        public WindowLocation Location
        {
            get => Rect.Location;
            set => SetLocation(value.X, value.Y);
        }

        public int Width
        {
            get => Rect.Width;
            set => SetSize(value, Height);
        }

        public int Height
        {
            get => Rect.Height;
            set => SetSize(Width, value);
        }

        public int X
        {
            get => Rect.X;
            set => SetLocation(value, Y);
        }

        public int Y
        {
            get => Rect.Y;
            set => SetLocation(X, value);
        }

        public bool TopMost
        {
            get => Utils32.GetWindowTopMost(Handle);
            set => Utils32.SetWindowTopMost(Handle, value);
        }

        public bool Enabled
        {
            get => Utils32.GetWindowEnabled(Handle);
            set => Utils32.SetWindowEnabled(Handle, value);
        }

        public bool Visible
        {
            get => Utils32.GetWindowVisible(Handle);
            set => Utils32.SetWindowVisible(Handle, value);
        }

        public bool IsActive => Utils32.WindowIsActive(Handle);

        #endregion

        #region Methods

        public bool ToCenter()
        {
            return Utils32.WindowToCenter(Handle);
        }

        public bool Activate()
        {
            return Utils32.WindowActivate(Handle);
        }

        public void Drag()
        {
            dragResize?.Drag();
        }

        public void ResizeTopLeft()
        {
            dragResize?.ResizeTopLeft();
        }

        public void ResizeTopRight()
        {
            dragResize?.ResizeTopRight();
        }

        public void ResizeBottomLeft()
        {
            dragResize?.ResizeBottomLeft();
        }

        public void ResizeBottomRight()
        {
            dragResize?.ResizeBottomRight();
        }

        public void ResizeLeft()
        {
            dragResize?.ResizeLeft();
        }

        public void ResizeRight()
        {
            dragResize?.ResizeRight();
        }

        public void ResizeTop()
        {
            dragResize?.ResizeTop();
        }

        public void ResizeBottom()
        {
            dragResize?.ResizeBottom();
        }

        public bool Minimize()
        {
            return Utils32.SetWindowState(Handle, WindowState.Minimized);
        }

        public void Restore()
        {
            Utils32.WindowRestore(Handle);
        }

        public bool Maximize()
        {
            return Utils32.SetWindowState(Handle, WindowState.Maximized);
        }

        public bool Normalize()
        {
            return Utils32.SetWindowState(Handle, WindowState.Normalized);
        }

        public bool Fullscreen()
        {
            return Utils32.SetWindowState(Handle, WindowState.Fullscreen);
        }

        public void SetRect(int x, int y, int width, int height)
        {
            Utils32.SetWindowRect(Handle, x, y, width, height);
        }

        public void SetSize(int width, int height)
        {
            Utils32.SetWindowSize(Handle, width, height);
        }

        public void SetLocation(int x, int y)
        {
            Utils32.SetWindowLocation(Handle, x, y);
        }

        #endregion

        protected override void Dispose(bool disposing)
        {
            dragResize?.Dispose();
            dragResize = null;
            Initialized = false;
            hook?.Dispose();
            hook = null;
        }

    }
}