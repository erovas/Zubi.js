namespace Windows.DTOs
{
    public sealed class WindowVisibleEvent
    {
        public uint Timestamp { get; }
        public bool Visible { get; }

        internal WindowVisibleEvent(uint timestamp, bool visible)
        {
            Timestamp = timestamp;
            Visible = visible;
        }
    }
}