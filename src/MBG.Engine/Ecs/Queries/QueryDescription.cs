namespace MBG.Engine.Ecs.Queries
{
    /// <summary>Immutable, world-independent component filter. Equality ignores order and duplicates.</summary>
    public sealed class QueryDescription : IEquatable<QueryDescription>
    {
        internal ReadOnlySpan<Type> All => _all;
        internal ReadOnlySpan<Type> None => _none;

        private readonly Type[] _all;
        private readonly Type[] _none;

        private readonly int _hash;

        private QueryDescription(Type[] all, Type[] none)
        {
            _all = all;
            _none = none;

            int allHash = 0, noneHash = 0;
            foreach (var type in all) allHash ^= type.GetHashCode();
            foreach (var type in none) noneHash ^= type.GetHashCode();
            
            _hash = HashCode.Combine(all.Length, allHash, none.Length, noneHash);
        }

        public static Builder Create() => new();

        public bool Equals(QueryDescription? other)
        {
            if (ReferenceEquals(this, other)) return true;

            if (other is null || _hash != other._hash ||
                _all.Length != other._all.Length || _none.Length != other._none.Length) return false;

            foreach (var type in _all)
                if (Array.IndexOf(other._all, type) < 0) return false;
            
            foreach (var type in _none)
                if (Array.IndexOf(other._none, type) < 0) return false;
            
            return true;
        }

        public override bool Equals(object? obj) => obj is QueryDescription other && Equals(other);
        public override int GetHashCode() => _hash;

        /// <summary>Mutable builder; each Build returns an independent snapshot.</summary>
        public sealed class Builder
        {
            private readonly HashSet<Type> _all = [];
            private readonly HashSet<Type> _none = [];

            public Builder WithAll<T>() where T : unmanaged
            {
                _all.Add(typeof(T));
                return this;
            }

            public Builder Without<T>() where T : unmanaged
            {
                _none.Add(typeof(T));
                return this;
            }

            public QueryDescription Build()
            {
                foreach (var type in _all)
                    if (_none.Contains(type))
                        throw new InvalidOperationException($"Component '{type}' cannot be both required (WithAll) and excluded (Without).");

                return new([.. _all], [.. _none]);
            }
        }
    }

    internal static class RequiredQuery<T> where T : unmanaged
    {
        internal static readonly QueryDescription Description = QueryDescription.Create().WithAll<T>().Build();
    }

    internal static class RequiredQuery<T1, T2> where T1 : unmanaged where T2 : unmanaged
    {
        internal static readonly QueryDescription Description = QueryDescription.Create().WithAll<T1>().WithAll<T2>().Build();
    }

    internal static class RequiredQuery<T1, T2, T3> where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged
    {
        internal static readonly QueryDescription Description = QueryDescription.Create().WithAll<T1>().WithAll<T2>().WithAll<T3>().Build();
    }
}
