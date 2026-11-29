namespace Windows.DTOs
{
    public sealed class WindowLocationEvent
    {
        public uint Timestamp { get; }

        public int X { get; }
        public int Y { get; }

        public int OldX { get; }
        public int OldY { get; }

        public int XDelta => X - OldX;
        public int YDelta => Y - OldY;


        internal WindowLocationEvent(uint timestamp, int x, int y, int oldX, int oldY)
        {
            Timestamp = timestamp;
            X = x;
            Y = y;
            OldX = oldX; 
            OldY = oldY;
        }

        internal WindowLocationEvent(uint timestamp, WindowLocation current, WindowLocation old)
        {
            Timestamp = timestamp;
            X = current.X;
            Y = current.Y;
            OldX = old.X;
            OldY = old.Y;
        }

        internal WindowLocationEvent(uint timestamp, WindowRect current, WindowRect old)
        {
            Timestamp = timestamp;
            X = current.X;
            Y = current.Y;
            OldX = old.X;
            OldY = old.Y;
        }
    }
}