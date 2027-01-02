namespace MBG.Graphics.Resources.Buffers
{
    public enum BufferUpdateHint : byte
    {
        Static,
        Dynamic,
        Streaming
    }

    public enum BufferUsage : byte
    {
        Vertex,
        Index,
        Uniform,
        // Storage, // not done yet
    }
}
