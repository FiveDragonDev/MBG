using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Entities;

namespace MBG.Engine.Ecs
{
    /// <summary>Owns entity lifetimes and storage. Single-threaded; handles are world-local.</summary>
    public sealed class World
    {
        public int EntityCount => _entities.Count;
        public Archetype EmptyArchetype => _archetypes.Empty;

        private readonly EntityManager _entities;
        private readonly ComponentRegistry _components = new();
        private readonly ArchetypeRegistry _archetypes;

        private readonly int _chunkCapacity;

        public World(int initialEntityCapacity = 64, int chunkCapacity = 256)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkCapacity);

            _entities = new(initialEntityCapacity);
            _archetypes = new(_components);
            _chunkCapacity = chunkCapacity;
        }

        public int RegisterComponent<T>() where T : unmanaged => _components.GetId<T>();
        public Archetype GetOrCreateArchetype(ReadOnlySpan<int> componentIds) => _archetypes.GetOrCreate(componentIds);
        public bool IsAlive(EntityHandle entity) => _entities.IsAlive(entity);
        public bool TryGetLocation(EntityHandle entity, out EntityLocation location) => _entities.TryGetLocation(entity, out location);

        public EntityHandle Create() => Create(EmptyArchetype);

        /// <summary>Creates an entity with zero-initialized components in the specified archetype.</summary>
        public EntityHandle Create(Archetype archetype)
        {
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

        public void Clear() => _entities.Clear();
    }
}
