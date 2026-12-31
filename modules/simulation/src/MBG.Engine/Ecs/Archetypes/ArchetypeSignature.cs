namespace MBG.Engine.Ecs.Archetypes
{
    public readonly struct ArchetypeSignature
    {
        public int Count => _componentIds?.Length ?? 0;

        private ReadOnlySpan<int> Ids => _componentIds;

        private readonly int[]? _componentIds;
        private readonly ulong _lowMask;

        internal ArchetypeSignature(int[] componentIds)
        {
            _componentIds = componentIds;

            ulong mask = 0;
            foreach (int id in componentIds)
                if (id <= 64) mask |= 1UL << (id - 1);
            _lowMask = mask;
        }

        public bool Contains(int componentTypeId)
        {
            if (componentTypeId <= 0) return false;
            return componentTypeId <= 64 ?
                (_lowMask & (1UL << (componentTypeId - 1))) != 0 :
                Ids.BinarySearch(componentTypeId) >= 0;
        }

        public bool ContainsAll(ArchetypeSignature other)
        {
            if ((_lowMask & other._lowMask) != other._lowMask || Count < other.Count) return false;

            var required = other.Ids;
            if (required.IsEmpty || required[^1] <= 64) return true;

            var ids = Ids;
            int index = 0;
            foreach (int id in required)
            {
                if (id <= 64) continue;
                while (index < ids.Length && ids[index] < id) index++;
                if (index == ids.Length || ids[index] != id) return false;
            }

            return true;
        }

        public bool Intersects(ArchetypeSignature other)
        {
            if ((_lowMask & other._lowMask) != 0) return true;

            var left = Ids;
            var right = other.Ids;
            int i = 0, j = 0;
            while (i < left.Length && j < right.Length)
            {
                if (left[i] == right[j]) return true;
                if (left[i] < right[j]) i++;
                else j++;
            }

            return false;
        }
    }
}
