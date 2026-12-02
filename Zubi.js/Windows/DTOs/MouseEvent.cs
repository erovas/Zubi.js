using Windows.Enums;

namespace Windows.DTOs
{
    public sealed class MouseEvent
    {
        public MouseEventType Type { get; }
        public uint Timestamp { get; }

        #region Position & Coordinates

        // Coordenadas X e Y relativas al monitor (pantalla física).
        public int X { get; }
        public int Y { get; }
        public int ScreenX => X;
        public int ScreenY => Y;

        // Coordenadas relativas al documento completo (incluye el área oculta por el scroll).
        public int PageX { get; }
        public int PageY { get; }

        // Coordenadas X e Y relativas al viewport (área visible del documento). No cambian al hacer scroll.
        public int ClientX { get; }
        public int ClientY { get; }

        #endregion

        #region Modifier key state

        // true si la tecla Alt/Option estaba pulsada.
        public bool AltKey { get; }

        // true si la tecla Ctrl estaba pulsada.
        public bool CtrlKey { get; }

        // true si la tecla Meta (Cmd en Mac, Win en Windows) estaba pulsada.
        public bool MetaKey { get; }

        // true si la tecla Shift estaba pulsada.
        public bool ShiftKey { get; }

        #endregion

        #region Buttons & clicks

        // El botón principal pulsado (0: izquierdo, 1: central/rueda, 2: derecho, 3: Atrás (X1), 4: Adelante (X2)).
        public int Button { get; }

        // Bitmask de todos los botones pulsados en el momento del evento (útil para mousemove o mousedown/mouseup continuos).
        public int Buttons { get; }

        // Número de clics consecutivos en el mismo elemento (1 para clic simple, 2 para doble, etc.).
        public int ClickCount { get; }

        #endregion

        internal MouseEvent(
            MouseEventType type, uint timestamp, 
            int x, int y, 
            int pageX, int pageY,
            int clientX, int clientY,
            bool alt, bool ctrl, bool meta, bool shift, 
            int button, int buttons, int clickCount)
        {
            Type = type;
            Timestamp = timestamp;
            X = x;
            Y = y;
            PageX = pageX;
            PageY = pageY;
            ClientX = clientX;
            ClientY = clientY;
            AltKey = alt;
            CtrlKey = ctrl;
            MetaKey = meta;
            ShiftKey = shift;
            Button = button;
            Buttons = buttons;
            ClickCount = clickCount;
        }
    }
}