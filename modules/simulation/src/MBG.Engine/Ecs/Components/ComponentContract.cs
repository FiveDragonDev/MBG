using System.Reflection;

namespace MBG.Engine.Ecs.Components
{
    internal static class ComponentContract<T> where T : unmanaged
    {
        internal static readonly bool IsTag = typeof(ITag).IsAssignableFrom(typeof(T));

        internal static void Validate()
        {
            if (IsTag && typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Length != 0)
                throw new ArgumentException($"Tag '{typeof(T)}' must not contain instance fields, including auto-property backing fields.");
        }

        internal static void RequireValue()
        {
            if (IsTag) throw new InvalidOperationException($"Tag '{typeof(T)}' has no value. Use AddTag<T>() to add it and Has<T>() to check presence.");
        }
    }
}
