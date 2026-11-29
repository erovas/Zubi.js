using Windows.Enums;

namespace Windows.DTOs
{
    public sealed class WindowStateEvent
    {
        public uint Timestamp { get; }
        public WindowState OldState { get; }
        public WindowState State { get; }

        internal WindowStateEvent(uint timestamp, WindowState current, WindowState old)
        {
            Timestamp = timestamp;
            State = current;
            OldState = old;
        }
    }
}