using System;
using System.Collections.Generic;
using System.Text;
using Zubi.js;

namespace Windows
{
    public sealed class TrayIcon : Plugin
    {
        // ── Estado ─────────────────────────────────────────────────────
        private readonly string _iconPath;
        private readonly uint _iconId;
        private string _tooltip;

        private Thread? _thread;
        private uint _threadId;
        private volatile bool _running;
        private IntPtr _hwnd;
        private IntPtr _hIcon;
        //private WndProcDelegate? _wndProcKeepAlive;
        private readonly ManualResetEventSlim _ready = new(false);

        // ── Eventos públicos ───────────────────────────────────────────

        #region Events

        //public event EventHandler<>? MouseDown;
        //public event EventHandler<string, int, int>? MouseUp;
        //public event EventHandler<string, int, int>? Click;
        //public event EventHandler<string, int, int>? DoubleClick;

        public event Action? LeftClick;
        public event Action? LeftDoubleClick;
        public event Action? RightClick;
        //public event Action<TrayMenuItem>? MenuItemClicked;

        #endregion

        public TrayIcon(string icon = "", string tooltip = "") 
        {
            
        }


        protected override void Dispose(bool disposing)
        {
            throw new NotImplementedException();
        }
    }
}