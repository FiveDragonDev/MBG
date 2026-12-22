namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A session-owned instance. Dispose must support partial or absent initialization.</summary>
    public interface IGameSystem : IDisposable
    {
        void Initialize(in SystemInitializationContext context) { }
    }
}
