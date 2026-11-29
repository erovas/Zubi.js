namespace Windows.DTOs
{
    public sealed class WindowEnabledEvent
    {
        public uint Timestamp { get; }
        public bool Enabled { get; }

        internal WindowEnabledEvent(uint timestamp, bool enabled)
        {
            Timestamp = timestamp;
            Enabled = enabled;
        }
    }
}