using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Ecs.Commands.Recording;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Components;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Engine.Ecs.Commands
{
    /// <summary>
    /// Single-threaded, world-bound structural command buffer. Playback is ordered, not transactional.
    /// Creation results survive playback until Clear or the next successful recording operation.
    /// </summary>
    public sealed class CommandBuffer
    {
        public int Count => _commands.Count;
        public CommandWriter Writer => new(this);

        private readonly World _world;

        private readonly ComponentCommandRegistry _types = new();
        private readonly CreationCommandRegistry _creations = new();
        private readonly List<CommandRecord> _commands = [];
        private readonly List<EntityHandle> _results = [];

        private byte[] _payload = [];
        private int _payloadLength;
        private long _epoch = 1;
        private bool _completed;

        public CommandBuffer(World world)
        {
            ArgumentNullException.ThrowIfNull(world);
            _world = world;
        }

        public DeferredEntity Create()
        {
            ReserveCommand();
            _results.EnsureCapacity(_completed ? 1 : checked(_results.Count + 1));

            BeginRecording();
            int index = _results.Count;
            _results.Add(default);
            _commands.Add(new() { Kind = CommandKind.Create, DeferredIndex = index });

            return new(this, _epoch, index);
        }

        public DeferredEntity Create<T1>(in T1 first) where T1 : unmanaged =>
            RecordCreate(new CreationValues<T1>(first));

        public DeferredEntity Create<T1, T2>(in T1 first, in T2 second)
            where T1 : unmanaged where T2 : unmanaged =>
            RecordCreate(new CreationValues<T1, T2>(first, second));

        public DeferredEntity Create<T1, T2, T3>(in T1 first, in T2 second, in T3 third)
            where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged =>
            RecordCreate(new CreationValues<T1, T2, T3>(first, second, third));

        public void Destroy(EntityHandle entity) => Record(CommandKind.Destroy, entity, -1, 0);
        public void Destroy(DeferredEntity entity) => Record(CommandKind.Destroy, default, RequirePending(entity), 0);

        public void Add<T>(EntityHandle entity, in T value) where T : unmanaged => RecordValue(CommandKind.Add, entity, -1, value);
        public void Add<T>(DeferredEntity entity, in T value) where T : unmanaged => RecordValue(CommandKind.Add, default, RequirePending(entity), value);

        public void Set<T>(EntityHandle entity, in T value) where T : unmanaged => RecordValue(CommandKind.Set, entity, -1, value);
        public void Set<T>(DeferredEntity entity, in T value) where T : unmanaged => RecordValue(CommandKind.Set, default, RequirePending(entity), value);

        public void Remove<T>(EntityHandle entity) where T : unmanaged => Record(CommandKind.Remove, entity, -1, _types.GetId<T>());
        public void Remove<T>(DeferredEntity entity) where T : unmanaged
        {
            int index = RequirePending(entity);
            Record(CommandKind.Remove, default, index, _types.GetId<T>());
        }

        public void AddTag<T>(EntityHandle entity) where T : unmanaged, ITag
        {
            ComponentContract<T>.Validate();
            Record(CommandKind.AddTag, entity, -1, _types.GetId<T>());
        }
        public void AddTag<T>(DeferredEntity entity) where T : unmanaged, ITag
        {
            int index = RequirePending(entity);
            ComponentContract<T>.Validate();
            Record(CommandKind.AddTag, default, index, _types.GetId<T>());
        }

        public void RemoveTag<T>(EntityHandle entity) where T : unmanaged, ITag => Remove<T>(entity);
        public void RemoveTag<T>(DeferredEntity entity) where T : unmanaged, ITag => Remove<T>(entity);

        /// <summary>Returns the created handle, even if a later command destroyed it. Check World.IsAlive separately.</summary>
        public bool TryResolve(DeferredEntity entity, out EntityHandle handle)
        {
            handle = _completed && Owns(entity) ? _results[entity.Index] : default;

            return handle.IsValid;
        }

        public EntityHandle Resolve(DeferredEntity entity) => TryResolve(entity, out var handle) ? handle :
            throw new InvalidOperationException("The deferred entity has not been created, is foreign, or has expired.");

        /// <summary>
        /// Executes in recording order. On failure, earlier commands remain applied and the remainder is discarded.
        /// A query-access rejection occurs before execution and preserves the pending batch.
        /// </summary>
        public void Playback()
        {
            _world.Execution.EnsureStructuralAccess();
            if (_commands.Count == 0) return;

            try
            {
                for (int index = 0; index < _commands.Count; index++)
                {
                    var command = _commands[index];

                    try
                    {
                        Execute(command);
                    }
                    catch (Exception exception)
                    {
                        string target = command.DeferredIndex >= 0 ?
                            $"DeferredEntity(epoch={_epoch}, index={command.DeferredIndex}), Entity={_results[command.DeferredIndex]}" :
                            $"Entity={command.Entity}";

                        string component = command.Kind is CommandKind.Add or CommandKind.Set or CommandKind.Remove or CommandKind.AddTag ?
                            $", ComponentTypeId={command.ComponentId} (buffer-local)" : string.Empty;

                        throw new InvalidOperationException($"Playback command index={index}, operation={command.Kind}, {target}{component} failed.", exception);
                    }
                }
            }
            finally
            {
                _commands.Clear();
                _payloadLength = 0;
                _completed = true;
            }
        }

        /// <summary>Discards pending commands and creation results, retaining allocated capacities.</summary>
        public void Clear()
        {
            long nextEpoch = checked(_epoch + 1);

            _commands.Clear();
            _results.Clear();

            _payloadLength = 0;
            _epoch = nextEpoch;

            _completed = false;
        }

        internal void CopyResultsTo(DeferredEntityResults results)
        {
            if (!_completed) return;

            for (int i = 0; i < _results.Count; i++)
                if (_results[i].IsValid)
                    results.Add(new(this, _epoch, i), _results[i]);
        }

        private void Execute(in CommandRecord command)
        {
            if (command.Kind == CommandKind.Create)
            {
                _results[command.DeferredIndex] = command.ComponentId == 0 ? _world.Create() :
                    _creations.Create(command.ComponentId, _world, _payload.AsSpan(command.PayloadOffset));
                return;
            }

            var entity = command.DeferredIndex < 0 ? command.Entity : _results[command.DeferredIndex];
            if (command.DeferredIndex >= 0 && !entity.IsValid)
                throw new InvalidOperationException("The deferred entity's Create command has not executed.");

            switch (command.Kind)
            {
                case CommandKind.Destroy: _world.Destroy(entity); break;

                case CommandKind.Add:
                    _types.Add(command.ComponentId, _world, entity, _payload.AsSpan(command.PayloadOffset));
                    break;

                case CommandKind.Set:
                    _types.Set(command.ComponentId, _world, entity, _payload.AsSpan(command.PayloadOffset));
                    break;

                case CommandKind.Remove: _types.Remove(command.ComponentId, _world, entity); break;

                case CommandKind.AddTag: _types.AddTag(command.ComponentId, _world, entity); break;

                default: throw new InvalidOperationException("Unknown command kind.");
            }
        }

        private void Record(CommandKind kind, EntityHandle entity, int deferredIndex, int componentId)
        {
            ReserveCommand();
            BeginRecording();

            _commands.Add(new() { Kind = kind, Entity = entity, DeferredIndex = deferredIndex, ComponentId = componentId });
        }

        private void RecordValue<T>(CommandKind kind, EntityHandle entity, int deferredIndex, in T value) where T : unmanaged
        {
            ComponentContract<T>.RequireValue();
            int id = _types.GetId<T>();
            int size = Unsafe.SizeOf<T>();

            ReserveCommand();
            ReservePayload(size);

            BeginRecording();

            MemoryMarshal.Write(_payload.AsSpan(_payloadLength, size), in value);
            _commands.Add(new()
            {
                Kind = kind,
                Entity = entity,
                DeferredIndex = deferredIndex,
                ComponentId = id,
                PayloadOffset = _payloadLength
            });

            _payloadLength += size;
        }

        private DeferredEntity RecordCreate<T>(T values) where T : unmanaged, ICreationValues
        {
            values.Validate();
            int id = _creations.GetId<T>();
            int size = Unsafe.SizeOf<T>();
            ReserveCommand();
            _results.EnsureCapacity(_completed ? 1 : checked(_results.Count + 1));
            ReservePayload(size);

            BeginRecording();
            int index = _results.Count;
            MemoryMarshal.Write(_payload.AsSpan(_payloadLength, size), in values);
            _results.Add(default);
            _commands.Add(new()
            {
                Kind = CommandKind.Create,
                DeferredIndex = index,
                ComponentId = id,
                PayloadOffset = _payloadLength
            });
            _payloadLength += size;
            return new(this, _epoch, index);
        }

        private void ReservePayload(int size)
        {
            int required = checked(_payloadLength + size);
            if (required > _payload.Length)
                Array.Resize(ref _payload, (int)Math.Max(required,
                    Math.Min(Array.MaxLength, Math.Max(256L, _payload.Length * 2L))));
        }

        private void ReserveCommand()
        {
            if (_completed && _epoch == long.MaxValue) throw new InvalidOperationException("Command buffer epochs exhausted.");
            _commands.EnsureCapacity(checked(_commands.Count + 1));
        }

        private void BeginRecording()
        {
            if (!_completed) return;
            _epoch++;
            _results.Clear();
            _completed = false;
        }

        private bool Owns(DeferredEntity entity) => ReferenceEquals(entity.Owner, this) &&
            entity.Epoch == _epoch && (uint)entity.Index < (uint)_results.Count;

        private int RequirePending(DeferredEntity entity)
        {
            if (!Owns(entity) || _completed)
                throw new ArgumentException("The deferred entity must be pending in this buffer's current batch.", nameof(entity));

            return entity.Index;
        }
    }
}
