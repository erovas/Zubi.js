namespace Windows.DTOs
{
    public sealed class WindowRectEvent
    {
        public uint Timestamp { get; }

        public int X { get; }
        public int Y { get; }

        public int OldX { get; }
        public int OldY { get; }

        public int XDelta => X - OldX;
        public int YDelta => Y - OldY;

        public int Width { get; }
        public int Height { get; }

        public int OldWidth { get; }
        public int OldHeight { get; }

        public int WidthDelta => Width - OldWidth;
        public int HeightDelta => Height - OldHeight;

        internal WindowSizeEvent Size => new WindowSizeEvent(Timestamp, Width, Height, OldWidth, OldHeight);
        internal WindowLocationEvent Location => new WindowLocationEvent(Timestamp, X, Y, OldX, OldY);

        internal WindowRectEvent(uint timestamp, int x, int y, int oldX, int oldY, int width, int height, int oldWidth, int oldHeight)
        {
            Timestamp = timestamp;
            X = x;
            Y = y;
            OldX = oldX;
            OldY = oldY;
            Width = width;
            Height = height;
            OldWidth = oldWidth;
            OldHeight = oldHeight;
        }

        internal WindowRectEvent(uint timestamp, WindowRect current, WindowRect old)
        {
            Timestamp = timestamp;
            X = current.X;
            Y = current.Y;
            OldX = old.X;
            OldY = old.Y;
            Width = current.Width;
            Height = current.Height;
            OldWidth = old.Width;
            OldHeight = old.Height;
        }
    }
}