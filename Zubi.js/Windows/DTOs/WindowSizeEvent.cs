namespace Windows.DTOs
{
    public sealed class WindowSizeEvent
    {
        public uint Timestamp { get; }

        public int Width { get; }
        public int Height { get; }

        public int OldWidth { get; }
        public int OldHeight { get; }

        public int WidthDelta => Width - OldWidth;
        public int HeightDelta => Height - OldHeight;

        internal WindowSizeEvent(uint timestamp, int width, int height, int oldWidth, int oldHeight)
        {
            Timestamp = timestamp;
            Width = width;
            Height = height;
            OldWidth = oldWidth; 
            OldHeight = oldHeight;
        }

        internal WindowSizeEvent(uint timestamp, WindowSize current, WindowSize old)
        {
            Timestamp = timestamp;
            Width = current.Width;
            Height = current.Height;
            OldWidth = old.Width;
            OldHeight = old.Height;
        }

        internal WindowSizeEvent(uint timestamp, WindowRect current, WindowRect old)
        {
            Timestamp = timestamp;
            Width = current.Width;
            Height = current.Height;
            OldWidth = old.Width; 
            OldHeight = old.Height;
        }
    }
}