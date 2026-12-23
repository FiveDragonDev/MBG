using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Ecs
{
    public sealed partial class World
    {
        // All allocation happens before the source is touched. A failed copy rolls back
        // the newly appended destination row; source data and locations remain unchanged.
        private static int PrepareMigration(EntityHandle entity, EntityLocation source, Chunk target)
        {
            int row = target.Add(entity);
            try
            {
                foreach (var info in source.Chunk!.Archetype.ComponentTypes)
                    if (!info.IsTag && target.Archetype.Signature.Contains(info.ComponentTypeId))
                        source.Chunk.CopyComponentTo(info.ComponentTypeId, source.Row, target, row);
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
    }
}
