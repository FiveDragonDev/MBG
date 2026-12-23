using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Commands.Recording
{
    internal enum CommandKind : byte { Create, Destroy, Add, Set, Remove, AddTag }

    internal struct CommandRecord
    {
        public CommandKind Kind;

        public EntityHandle Entity;

        public int DeferredIndex;
        public int ComponentId;
        public int PayloadOffset;
    }
}
