using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;

namespace MBG.Demo
{
    internal static class Program
    {
        private enum Phase { Filling, Draining }

        private struct Channel
        {
            public bool IsOpen;

            public int Capacity;
            public int FillAmount;

            public Phase Current;
            public Phase? Pending;

            public int Cycle;

            public long Produced;
            public long Consumed;
        }

        private struct Item
        {
            public int Number;
        }

        private sealed class ProducerSystem : ITickSystem
        {
            private int _seq;

            private readonly EntityHandle _channel;
            private readonly int _perTick;

            public ProducerSystem(EntityHandle channel, int perTick)
            {
                _channel = channel;
                _perTick = perTick;
            }

            public void Tick(in TickSystemContext context)
            {
                ref var ch = ref context.World.Write<Channel>(_channel);
                if (!ch.IsOpen) return;

                if (ch.Pending.HasValue)
                {
                    var from = ch.Current;
                    ch.Current = ch.Pending.Value;
                    ch.Pending = null;
                    Console.WriteLine(
                        $"[tick {context.Time.Tick,5}] {from,-8} --> {ch.Current,-8} | " +
                        $"fill={ch.FillAmount,2}/{ch.Capacity} " +
                        $"cycle={ch.Cycle,-3} " +
                        $"prod={ch.Produced,5} " +
                        $"cons={ch.Consumed,5}");
                }

                if (ch.Current != Phase.Filling) return;

                for (int i = 0; i < _perTick && ch.FillAmount < ch.Capacity; i++)
                {
                    context.Commands.Create(new Item { Number = _seq++ });
                    ch.FillAmount++;
                    ch.Produced++;
                }

                if (ch.FillAmount >= ch.Capacity)
                    ch.Pending = Phase.Draining;
            }
        }

        private sealed class ConsumerSystem : ITickSystem
        {
            private static readonly QueryDescription Items = QueryDescription.Create().WithAll<Item>().Build();

            private readonly EntityHandle _channel;
            private readonly int _perTick;

            public ConsumerSystem(EntityHandle channel, int perTick)
            {
                _channel = channel;
                _perTick = perTick;
            }

            public void Initialize(in SystemInitializationContext context) => context.PrepareQuery(Items);

            public void Tick(in TickSystemContext context)
            {
                ref var ch = ref context.World.Write<Channel>(_channel);
                if (!ch.IsOpen) return;
                if (ch.Current != Phase.Draining) return;

                int taken = 0;
                foreach (var chunk in context.World.Query(Items))
                {
                    for (int i = 0; i < chunk.Count && taken < _perTick; i++)
                    {
                        context.Commands.Destroy(chunk.Entities[i]);
                        taken++;
                    }
                    if (taken >= _perTick) break;
                }

                ch.FillAmount -= taken;
                ch.Consumed += taken;

                if (ch.FillAmount <= 0)
                {
                    ch.Pending = Phase.Filling;
                    ch.Cycle++;
                }
            }
        }

        private sealed class VerifierFrameSystem : IFrameSystem
        {
            public int Frames { get; private set; }

            private readonly EntityHandle _channel;

            public VerifierFrameSystem(EntityHandle channel)
            {
                _channel = channel;
            }

            public void Frame(in FrameSystemContext context)
            {
                Frames++;

                int count = 0;
                foreach (var chunk in context.World.Query<Item>()) count += chunk.Count;

                var ch = context.World.Read<Channel>(_channel);

                if (ch.FillAmount != count || ch.Produced - ch.Consumed != count ||
                    count < 0 || count > ch.Capacity)
                {
                    throw new InvalidOperationException(
                        $"  !!! VIOLATION fill={ch.FillAmount} entities={count} " +
                        $"phase={ch.Current} tick={context.Time.SimulationTime.Tick}");
                }
            }
        }

        private static int Main(string[] args)
        {
            const int capacity = 3;
            const int producerPerTick = 3;
            const int consumerPerTick = 1;
            const int tickRate = 50;
            const int frameRate = 60;

            int? smokeFrames = null;
            if (args.Length != 0)
            {
                if (args.Length != 2 || args[0] != "--smoke" ||
                    !int.TryParse(args[1], out int frames) || frames <= 0)
                {
                    Console.Error.WriteLine("Usage: MBG.Demo [--smoke <positive frame count>]");
                    return 2;
                }
                smokeFrames = frames;
            }

            World world = new();

            var channelEntity = world.Create(new Channel()
            {
                IsOpen = true,

                Capacity = capacity,
                FillAmount = 0,

                Current = Phase.Filling,
                Pending = null,

                Cycle = 0,

                Produced = 0,
                Consumed = 0,
            });

            VerifierFrameSystem verifier = new(channelEntity);
            ManualTimeSource? manualTime = smokeFrames.HasValue ? new() : null;

            var builder = SimulationHost.CreateBuilder()
                .WithWorld(world)
                .WithTickRate(tickRate)
                .AddSystem(new ProducerSystem(channelEntity, producerPerTick))
                .AddSystem(new ConsumerSystem(channelEntity, consumerPerTick))
                .AddSystem(verifier);

            if (manualTime is not null) builder.WithTimeSource(manualTime);
            
            using var host = builder.Build();
            host.Initialize();

            using var stop = new ManualResetEventSlim(false);
            Console.CancelKeyPress += OnCancel;

            try
            {
                Console.WriteLine(
                    $"Ping-pong sim. TickRate={host.Rate.TicksPerSecond} Hz, " +
                    $"capacity={capacity}, producer={producerPerTick}/tick, consumer={consumerPerTick}/tick. " +
                    (smokeFrames.HasValue ? $"Smoke frames={smokeFrames}; one tick/frame." :
                        $"Frame target={frameRate} Hz. Ctrl+C to stop."));
                Console.WriteLine();

                TimeSpan frameBudget = TimeSpan.FromSeconds(1.0 / frameRate);
                TimeSpan smokeStep = TimeSpan.FromSeconds(host.Rate.DeltaTimeAsDouble);

                while (!stop.IsSet && (!smokeFrames.HasValue || verifier.Frames < smokeFrames.Value))
                {
                    manualTime?.Advance(smokeStep);
                    host.Update();
                    if (manualTime is null) stop.Wait(frameBudget);
                }

                var ch = world.Read<Channel>(channelEntity);
                Console.WriteLine();
                Console.WriteLine(
                    $"Stopped. tick={host.Clock.Current.Tick} cycles={ch.Cycle} " +
                    $"produced={ch.Produced} consumed={ch.Consumed} fill={ch.FillAmount}");

                if (smokeFrames is int expected)
                {
                    int fillingTicks = (capacity + producerPerTick - 1) / producerPerTick;
                    int drainingTicks = (capacity + consumerPerTick - 1) / consumerPerTick;

                    long cycles = expected / (fillingTicks + drainingTicks);
                    int remainder = expected % (fillingTicks + drainingTicks);

                    long produced = cycles * capacity + Math.Min(capacity, remainder * producerPerTick);
                    long consumed = cycles * capacity + Math.Min(capacity, Math.Max(0, remainder - fillingTicks) * consumerPerTick);

                    if (verifier.Frames != expected || host.Clock.Current.Tick != (ulong)expected ||
                        ch.Cycle != cycles || ch.Produced != produced || ch.Consumed != consumed ||
                        ch.FillAmount != produced - consumed)
                        throw new InvalidOperationException("Smoke result differs from the expected producer/consumer cycle.");

                    Console.WriteLine($"SMOKE PASS frames={verifier.Frames} ticks={host.Clock.Current.Tick}");
                }
                return 0;
            }
            finally
            {
                Console.CancelKeyPress -= OnCancel;
            }

            void OnCancel(object? _, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                stop.Set();
            }
        }
    }
}
