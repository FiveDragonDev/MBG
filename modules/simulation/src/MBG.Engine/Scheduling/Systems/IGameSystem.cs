namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A session-owned instance. Dispose must support partial or absent initialization.</summary>
    public interface IGameSystem : IDisposable
    {
        void Initialize(in SystemInitializationContext context) { }

#pragma warning disable CA1816 // Dispose methods should call SuppressFinalize
        void IDisposable.Dispose() { }
#pragma warning restore CA1816 // Dispose methods should call SuppressFinalize
    }
}
