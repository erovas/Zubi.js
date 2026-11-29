namespace Windows.DTOs
{
    public sealed class WindowSize
    {
        public int Width { get; init; }
        public int Height { get; init; }

        public WindowSize(int width, int height)
        {
            Width = width;
            Height = height;
        }
    }
}