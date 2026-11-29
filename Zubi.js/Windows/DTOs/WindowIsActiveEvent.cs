namespace Windows.DTOs
{
    public sealed class WindowIsActiveEvent
    {
        public uint Timestamp { get; }
        public bool IsActive { get; }

        internal WindowIsActiveEvent(uint timestamp, bool isActive)
        {
            Timestamp = timestamp;
            IsActive = isActive;
        }
    }
}