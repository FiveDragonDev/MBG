using System.Reflection;

namespace MBG.Engine.Resources
{
    public static class ResourceLoader
    {
        public static Stream Open(Assembly assembly, string fileName)
        {
            var names = assembly.GetManifestResourceNames();
            var suffix = "." + fileName;
            var hits = names.Where(n => n.EndsWith(suffix, StringComparison.Ordinal)).ToArray();

            return hits.Length switch
            {
                1 => assembly.GetManifestResourceStream(hits[0])!,

                0 => throw new InvalidOperationException($"Resource '{fileName}' not found in {assembly.GetName().Name}."),
                _ => throw new InvalidOperationException($"Resource '{fileName}' is ambiguous: {string.Join(", ", hits)}")
            };
        }
    }
}
