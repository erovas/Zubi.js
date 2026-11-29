namespace Windows.DTOs
{
    public sealed class WindowLocation
    {
        public int X { get; init; }
        public int Y { get; init; }

        public WindowLocation(int x, int y)
        {
            X = x;
            Y = y;
        }
    }
}