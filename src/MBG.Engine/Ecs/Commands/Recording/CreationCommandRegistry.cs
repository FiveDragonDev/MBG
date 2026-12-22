using System.Runtime.InteropServices;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Commands.Recording
{
    internal sealed class CreationCommandRegistry
    {
        private interface ICreationCommand
        {
            EntityHandle Create(World world, ReadOnlySpan<byte> payload);
        }

        private sealed class CreationCommand<T> : ICreationCommand where T : unmanaged, ICreationValues
        {
            public EntityHandle Create(World world, ReadOnlySpan<byte> payload) =>
                world.CreateWithValues(MemoryMarshal.Read<T>(payload));
        }

        private readonly Dictionary<Type, int> _ids = [];
        private readonly List<ICreationCommand> _commands = [];

        public int GetId<T>() where T : unmanaged, ICreationValues
        {
            if (_ids.TryGetValue(typeof(T), out int id)) return id;

            id = checked(_commands.Count + 1);
            _commands.EnsureCapacity(id);
            
            CreationCommand<T> command = new();
            
            _ids.Add(typeof(T), id);
            _commands.Add(command);
            
            return id;
        }

        public EntityHandle Create(int id, World world, ReadOnlySpan<byte> payload) =>
            _commands[id - 1].Create(world, payload);
    }
}
