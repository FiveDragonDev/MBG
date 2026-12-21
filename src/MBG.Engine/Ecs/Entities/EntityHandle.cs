using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Engine.Ecs.Entities
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public readonly struct EntityHandle : IEquatable<EntityHandle>
    {
        #region Constants
        public const int ByteSize = sizeof(long);

        public const int IdPartSize = 24;
        public const int GenPartSize = 40;

        public const ulong IdPartMask = 0x0000_0000_00FF_FFFFul;
        public const ulong GenPartMask = 0xFFFF_FFFF_FF00_0000ul;

        public const uint MaxIdValue = 0xFF_FFFFu;
        public const ulong MaxGenValue = 0xFF_FFFF_FFFFul;

        #endregion

        #region Values

        public static readonly EntityHandle None = default;

        #endregion

        #region Properties

        public uint Id
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (uint)(Raw & IdPartMask);
        }

        public ulong Gen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Raw >> IdPartSize;
        }

        public bool IsValid
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Gen != 0;
        }

        #endregion

        public ulong Raw { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private EntityHandle(ulong raw) => Raw = raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static EntityHandle FromRawUnsafe(ulong raw) => new(raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static EntityHandle FromRaw(ulong raw)
        {
            ArgumentOutOfRangeException.ThrowIfZero(raw & GenPartMask, $"gen ({nameof(raw)} & {nameof(GenPartMask)})");
            return new(raw);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static EntityHandle FromIdGenUnsafe(uint id, ulong gen) => new(id | (gen << IdPartSize));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static EntityHandle FromIdGen(uint id, ulong gen)
        {
            ArgumentOutOfRangeException.ThrowIfZero(gen);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(id, MaxIdValue);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(gen, MaxGenValue);

            return new(id | (gen << IdPartSize));
        }

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Deconstruct(out uint id, out ulong gen) => (id, gen) = (Id, Gen);

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(EntityHandle a, EntityHandle b) => a.Equals(b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(EntityHandle a, EntityHandle b) => !(a == b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(EntityHandle other) => Raw == other.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object? obj) => obj is EntityHandle other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => unchecked((int)(Raw ^ (Raw >> 32)) * (int)0x9E47_78B9);

        #endregion

        #region Parsing / Formatting

        public override string ToString() => $"ent_{Raw:X16}";

        #endregion
    }
}
