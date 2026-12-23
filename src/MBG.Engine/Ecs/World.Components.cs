using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Components;

namespace MBG.Engine.Ecs
{
    public sealed partial class World
    {
        /// <summary>The reference is valid only until the next structural change.</summary>
        public ref T Write<T>(EntityHandle entity) where T : unmanaged
        {
            ComponentContract<T>.RequireValue();
            var location = RequireLocation(entity);
            return ref location.Chunk!.GetRef<T>(location.Row);
        }

        /// <summary>Returns false for dead handles and absent or unregistered components.</summary>
        public bool Has<T>(EntityHandle entity) where T : unmanaged =>
            _entities.TryGetLocation(entity, out var location) &&
            _components.TryGetId<T>(out int id) && location.Chunk!.Archetype.Signature.Contains(id);

        /// <summary>The reference is valid only until the next structural change.</summary>
        public ref readonly T Read<T>(EntityHandle entity) where T : unmanaged => ref Write<T>(entity);

        /// <summary>Replaces an existing component without changing structure. Missing components and dead handles throw.</summary>
        public void Set<T>(EntityHandle entity, in T value) where T : unmanaged => Write<T>(entity) = value;

        /// <summary>Adds a component, registering its type if needed. Dead handles and duplicate components throw.</summary>
        public void Add<T>(EntityHandle entity, in T value) where T : unmanaged
        {
            ComponentContract<T>.RequireValue();
            AddType(entity, value);
        }

        public void AddTag<T>(EntityHandle entity) where T : unmanaged, ITag => AddTagType<T>(entity);
        public bool RemoveTag<T>(EntityHandle entity) where T : unmanaged, ITag => Remove<T>(entity);

        /// <summary>Returns false for dead handles and absent components. Does not register types.</summary>
        public bool Remove<T>(EntityHandle entity) where T : unmanaged
        {
            Execution.EnsureStructuralAccess();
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

        internal void AddTagType<T>(EntityHandle entity) where T : unmanaged => AddType(entity, default(T));

        private void AddType<T>(EntityHandle entity, in T value) where T : unmanaged
        {
            Execution.EnsureStructuralAccess();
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
                if (!ComponentContract<T>.IsTag) target.GetRef<T>(row) = addedValue;
            }
            catch
            {
                target.RemoveAt(row);
                throw;
            }

            CommitMigration(entity, source, target, row);
        }
    }
}
