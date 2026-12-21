using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Storage;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Entities;

namespace MBG.Engine.Ecs
{
    /// <summary>Owns entity lifetimes and storage. Single-threaded; handles are world-local.</summary>
    public sealed class World
    {
        public int EntityCount => _entities.Count;
        public Archetype EmptyArchetype => _archetypes.Empty;
        public ReadOnlyWorld ReadOnly => new(this);
        public WorldAccess Access => new(this);

        internal ArchetypeRegistry Archetypes => _archetypes;

        private readonly EntityManager _entities;
        private readonly ComponentRegistry _components = new();
        private readonly ArchetypeRegistry _archetypes;

        private readonly int _chunkCapacity;
        private readonly HashSet<long> _queryLeases = [];
        private long _nextQueryLease;
        private bool _executingSystems;

        internal void BeginSystems()
        {
            EnsureStructuralAccess();
            _executingSystems = true;
        }

        internal void EndSystems() => _executingSystems = false;

        public World(int initialEntityCapacity = 64, int chunkCapacity = 256)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkCapacity);

            _entities = new(initialEntityCapacity);
            _archetypes = new(_components);
            _chunkCapacity = chunkCapacity;
        }

        public int RegisterComponent<T>() where T : unmanaged
        {
            EnsureStructuralAccess();
            return _components.GetId<T>();
        }

        public Archetype GetOrCreateArchetype(ReadOnlySpan<int> componentIds)
        {
            EnsureStructuralAccess();
            return _archetypes.GetOrCreate(componentIds);
        }

        public bool IsAlive(EntityHandle entity) => _entities.IsAlive(entity);
        public bool TryGetLocation(EntityHandle entity, out EntityLocation location) => _entities.TryGetLocation(entity, out location);

        public EntityHandle Create() => Create(EmptyArchetype);

        public EntityHandle CreateEntity() => Create();
        public bool DestroyEntity(EntityHandle entity) => Destroy(entity);

        /// <summary>Creates an entity with zero-initialized components in the specified archetype.</summary>
        public EntityHandle Create(Archetype archetype)
        {
            EnsureStructuralAccess();
            ArgumentNullException.ThrowIfNull(archetype);
            if (!ReferenceEquals(archetype.Registry, _archetypes))
                throw new ArgumentException("The archetype belongs to another world.", nameof(archetype));

            var chunk = archetype.GetOrCreateChunk(_chunkCapacity);
            _entities.EnsureCapacity(_entities.Count + 1);

            var entity = _entities.Create();
            int row = chunk.Add(entity);
            _entities.SetLocation(entity, new(chunk, row));

            return entity;
        }

        public bool Destroy(EntityHandle entity)
        {
            EnsureStructuralAccess();
            if (!_entities.TryGetLocation(entity, out var location)) return false;

            var chunk = location.Chunk!;
            var moved = chunk.RemoveAt(location.Row);

            if (moved.IsValid) _entities.SetLocation(moved, new(chunk, location.Row));

            _entities.SetLocation(entity, default);
            return _entities.Destroy(entity);
        }

        /// <summary>The reference is valid only until the next structural change.</summary>
        public ref T GetRef<T>(EntityHandle entity) where T : unmanaged
        {
            if (!_entities.TryGetLocation(entity, out var location))
                throw new InvalidOperationException("The entity is not alive.");

            return ref location.Chunk!.GetRef<T>(location.Row);
        }

        public void Clear()
        {
            EnsureStructuralAccess();
            while (_entities.Count > 0) Destroy(_entities.Entities[^1]);
        }

        /// <summary>Returns false for dead handles and absent or unregistered components.</summary>
        public bool Has<T>(EntityHandle entity) where T : unmanaged =>
            _entities.TryGetLocation(entity, out var location) &&
            _components.TryGetId<T>(out int id) && location.Chunk!.Archetype.Signature.Contains(id);

        /// <summary>The reference is valid only until the next structural change.</summary>
        public ref T Get<T>(EntityHandle entity) where T : unmanaged => ref GetRef<T>(entity);

        /// <summary>Adds a component, registering its type if needed. Dead handles and duplicate components throw.</summary>
        public void Add<T>(EntityHandle entity, in T value) where T : unmanaged
        {
            EnsureStructuralAccess();
            var source = RequireLocation(entity);
            int id = _components.GetId<T>();
            var ids = source.Chunk!.Archetype.ComponentIds;
            if (source.Chunk.Archetype.Signature.Contains(id))
                throw new InvalidOperationException("The entity already has this component.");

            // Snapshot before moving: value may itself refer to component storage.
            T addedValue = value;
            int[] targetIds = new int[ids.Length + 1];
            ids.CopyTo(targetIds);
            targetIds[^1] = id;
            var target = _archetypes.GetOrCreate(targetIds).GetOrCreateChunk(_chunkCapacity);
            int row = PrepareMigration(entity, source, target);
            try
            {
                target.GetRef<T>(row) = addedValue;
            }
            catch
            {
                target.RemoveAt(row);
                throw;
            }
            CommitMigration(entity, source, target, row);
        }

        /// <summary>Returns false for dead handles and absent components. Does not register types.</summary>
        public bool Remove<T>(EntityHandle entity) where T : unmanaged
        {
            EnsureStructuralAccess();
            if (!_entities.TryGetLocation(entity, out var source) || !_components.TryGetId<T>(out int id))
                return false;
            var ids = source.Chunk!.Archetype.ComponentIds;
            int index = ids.BinarySearch(id);
            if (index < 0) return false;

            int[] targetIds = new int[ids.Length - 1];
            ids[..index].CopyTo(targetIds);
            ids[(index + 1)..].CopyTo(targetIds.AsSpan(index));
            var target = _archetypes.GetOrCreate(targetIds).GetOrCreateChunk(_chunkCapacity);
            int row = PrepareMigration(entity, source, target);
            CommitMigration(entity, source, target, row);
            return true;
        }

        public QueryBuilder CreateQueryBuilder() => new(this);

        internal long BeginQuery()
        {
            long lease = checked(++_nextQueryLease);
            _queryLeases.Add(lease);
            return lease;
        }

        internal int RequireComponentId<T>() where T : unmanaged =>
            _components.TryGetId<T>(out int id) ? id :
                throw new InvalidOperationException("Register the component before building a query.");

        internal void EndQuery(long lease) => _queryLeases.Remove(lease);

        private EntityLocation RequireLocation(EntityHandle entity)
        {
            if (!_entities.TryGetLocation(entity, out var location))
                throw new InvalidOperationException("The entity is not alive.");
            return location;
        }

        // All allocation happens before the source is touched. A failed copy rolls back
        // the newly appended destination row; source data and locations remain unchanged.
        private static int PrepareMigration(EntityHandle entity, EntityLocation source, Chunk target)
        {
            int row = target.Add(entity);
            try
            {
                foreach (int id in source.Chunk!.Archetype.ComponentIds)
                    if (target.Archetype.Signature.Contains(id))
                        source.Chunk.CopyComponentTo(id, source.Row, target, row);
                return row;
            }
            catch
            {
                target.RemoveAt(row);
                throw;
            }
        }

        // No allocation or user code in this phase. Row, type and liveness invariants
        // are established before entry; the manager's dense list and generation do not change.
        private void CommitMigration(EntityHandle entity, EntityLocation source, Chunk target, int row)
        {
            _entities.SetLocation(entity, new(target, row));
            var moved = source.Chunk!.RemoveAt(source.Row);
            if (moved.IsValid) _entities.SetLocation(moved, new(source.Chunk, source.Row));
        }

        internal void EnsureStructuralAccess()
        {
            if (_executingSystems)
                throw new InvalidOperationException("Structural operations and playback are forbidden while systems execute.");

            if (_queryLeases.Count != 0)
                throw new InvalidOperationException("Structural changes are not allowed during query iteration.");
        }

        internal void ValidateQuery(long lease)
        {
            if (!_queryLeases.Contains(lease))
                throw new InvalidOperationException("The query iteration has ended.");
        }
    }
}
