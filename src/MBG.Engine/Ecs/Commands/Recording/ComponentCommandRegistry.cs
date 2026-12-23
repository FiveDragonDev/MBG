using System.Runtime.InteropServices;
using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Commands.Recording
{
    /// <summary>Buffer-local dispatch for typed structural commands.</summary>
    internal sealed class ComponentCommandRegistry
    {
        private interface IComponentCommand
        {
            void Add(World world, EntityHandle entity, ReadOnlySpan<byte> payload);
            void Set(World world, EntityHandle entity, ReadOnlySpan<byte> payload);
            void Remove(World world, EntityHandle entity);

            void AddTag(World world, EntityHandle entity);
        }

        private sealed class ComponentCommand<T> : IComponentCommand where T : unmanaged
        {
            public void Add(World world, EntityHandle entity, ReadOnlySpan<byte> payload) =>
                world.Add(entity, MemoryMarshal.Read<T>(payload));
            public void Set(World world, EntityHandle entity, ReadOnlySpan<byte> payload) =>
                world.Set(entity, MemoryMarshal.Read<T>(payload));
            public void Remove(World world, EntityHandle entity) => world.Remove<T>(entity);
            
            public void AddTag(World world, EntityHandle entity) => world.AddTagType<T>(entity);
        }

        private readonly Dictionary<Type, int> _ids = [];
        private readonly List<IComponentCommand> _commands = [];

        public int GetId<T>() where T : unmanaged
        {
            if (_ids.TryGetValue(typeof(T), out int id)) return id;
            id = checked(_commands.Count + 1);

            _commands.EnsureCapacity(id);
            
            ComponentCommand<T> command = new();
            _ids.Add(typeof(T), id);
            _commands.Add(command);
            
            return id;
        }

        public void Add(int id, World world, EntityHandle entity, ReadOnlySpan<byte> payload) =>
            _commands[id - 1].Add(world, entity, payload);

        public void Set(int id, World world, EntityHandle entity, ReadOnlySpan<byte> payload) =>
            _commands[id - 1].Set(world, entity, payload);

        public void Remove(int id, World world, EntityHandle entity) =>
            _commands[id - 1].Remove(world, entity);

        public void AddTag(int id, World world, EntityHandle entity) =>
            _commands[id - 1].AddTag(world, entity);
    }
}
