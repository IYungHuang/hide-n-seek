namespace HideNSeek.Core
{
    /// <summary>
    /// Parameters governing procedural generation of a honeycomb maze.
    /// </summary>
    public struct MazeGenParams
    {
        public int Width;
        public int Height;
        public ulong Seed;
        public float CarveRatio;
        public float LoopRatio;

        public int GridWidth { get => Width; set => Width = value; }
        public int GridHeight { get => Height; set => Height = value; }

        public static MazeGenParams Default(int width, int height, ulong seed)
        {
            return new MazeGenParams
            {
                Width = width,
                Height = height,
                Seed = seed,
                CarveRatio = 0.12f,
                LoopRatio = 0.35f
            };
        }
    }

    /// <summary>
    /// Pure Core interface for procedural maze generation.
    /// </summary>
    public interface IMazeGenerator
    {
        MazeTopology Generate(MazeGenParams parameters);
    }
}
