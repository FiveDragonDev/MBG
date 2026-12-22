using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Ecs.Execution;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs
{
    /// <summary>Owns entity lifetimes and storage. Single-threaded; handles are world-local.</summary>
    public sealed partial class World
    {
        public int EntityCount => _entities.Count;
        public Archetype EmptyArchetype => _archetypes.Empty;
        public ReadOnlyWorld ReadOnly => new(this);
        public SystemWorld Access => new(this);

        internal WorldExecution Execution { get; } = new();

        private readonly EntityManager _entities;
        private readonly ComponentRegistry _components = new();
        private readonly ArchetypeRegistry _archetypes;
        private readonly Dictionary<QueryDescription, CompiledQuery> _queries = [];

        private readonly int _chunkCapacity;

        public World(int initialEntityCapacity = 64, int chunkCapacity = 256)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkCapacity);

            _entities = new(initialEntityCapacity);
            _archetypes = new(_components);
            _chunkCapacity = chunkCapacity;
        }

        public int RegisterComponent<T>() where T : unmanaged
        {
            Execution.EnsureStructuralAccess();
            return _components.GetId<T>();
        }

        public Archetype GetOrCreateArchetype(ReadOnlySpan<int> componentIds)
        {
            Execution.EnsureStructuralAccess();
            return _archetypes.GetOrCreate(componentIds);
        }

        public bool IsAlive(EntityHandle entity) => _entities.IsAlive(entity);
        public bool TryGetLocation(EntityHandle entity, out EntityLocation location) => _entities.TryGetLocation(entity, out location);

        public EntityHandle Create() => Create(EmptyArchetype);

        /// <summary>Creates an entity with zero-initialized components in the specified archetype.</summary>
        public EntityHandle Create(Archetype archetype)
        {
            Execution.EnsureStructuralAccess();
            ArgumentNullException.ThrowIfNull(archetype);
            if (!ReferenceEquals(archetype.Registry, _archetypes))
                throw new ArgumentException("The archetype belongs to another world.", nameof(archetype));

            var chunk = archetype.GetOrCreateChunk(_chunkCapacity);
            _entities.EnsureCapacity(_entities.Count + 1);

            var entity = _entities.Create();
            int row = -1;
            try
            {
                row = chunk.Add(entity);
                _entities.SetLocation(entity, new(chunk, row));
            }
            catch
            {
                if (row >= 0) chunk.RemoveAt(row);
                _entities.SetLocation(entity, default);
                _entities.Destroy(entity);
                throw;
            }

            return entity;
        }

        public bool Destroy(EntityHandle entity)
        {
            Execution.EnsureStructuralAccess();
            if (!_entities.TryGetLocation(entity, out var location)) return false;

            var chunk = location.Chunk!;
            var moved = chunk.RemoveAt(location.Row);

            if (moved.IsValid) _entities.SetLocation(moved, new(chunk, location.Row));

            _entities.SetLocation(entity, default);
            return _entities.Destroy(entity);
        }

        public void Clear()
        {
            Execution.EnsureStructuralAccess();
            while (_entities.Count > 0) Destroy(_entities.Entities[^1]);
        }

        internal CompiledQuery GetQuery(QueryDescription description)
        {
            ArgumentNullException.ThrowIfNull(description);
            if (_queries.TryGetValue(description, out var query)) return query;

            query = new(_components, _archetypes, Execution, description);
            _queries.Add(description, query);
            
            return query;
        }

        private EntityLocation RequireLocation(EntityHandle entity)
        {
            if (!_entities.TryGetLocation(entity, out var location))
                throw new InvalidOperationException("The entity is not alive.");
            return location;
        }
    }
}
