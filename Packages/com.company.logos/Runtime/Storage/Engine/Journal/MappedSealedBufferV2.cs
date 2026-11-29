using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Logos.Storage
{
    internal sealed partial class MappedSealedBuffer
    {
        internal const string V2FileName = ".logos-sealed-v2";
        internal const int V2FileBytes = 135168;
        private const int ControlBytes = 1024;
        private const int ClassBytes = (V2FileBytes - ControlBytes) / 2;
        internal const int SubCapacity = ClassBytes / 2 - HeaderSize;
        private const int FullMarker = 0x4D534633;
        private const int SubMarker = 0x4D535333;
        private const int PendingMarker = 0x4D535033;
        // Independent mode words are outside both overlapping payloads and the pending header.
        // 0 = split; FullMarker with no publication = interrupted full preparation/retirement.
        private static int ModeOffset(bool error) => error ? 484 : 480;
        private static readonly byte[][] V2Domains = {
            DomainFor("normal/sub0"), DomainFor("normal/sub1"), DomainFor("error/sub0"),
            DomainFor("error/sub1"), DomainFor("normal/full"), DomainFor("error/full"), DomainFor("pending")
        };
        private static byte[] DomainFor(string name) => Encoding.ASCII.GetBytes("Logos.Map/v2/" + name);
        internal bool IsV2 { get; }
        internal System.Action<string> Transition { get; set; }

        internal static MappedSealedBuffer OpenV2(string path, bool create, KeyMaterial controlKey)
            => new MappedSealedBuffer(path, create, controlKey, true);

        internal static bool IsErrorSlot(int slot) => slot == 2 || slot == 3 || slot == 5;
        private static int Capacity(int slot) => slot < 4 ? SubCapacity : StorageRuntimeLimits.MaxWireBlockBytes;
        private int Marker(int slot) => IsV2 ? (slot < 4 ? SubMarker : FullMarker) : Published;
        private long SlotOffset(int slot)
        {
            if ((uint)slot > 5 || (!IsV2 && slot < 4)) throw new ArgumentOutOfRangeException(nameof(slot));
            if (!IsV2) return slot == 5 ? SlotSize : 0;
            return ControlBytes + (IsErrorSlot(slot) ? ClassBytes : 0)
                + (slot < 4 && (slot & 1) != 0 ? ClassBytes / 2 : 0);
        }

        internal bool HasSlot(int slot)
        {
            if ((uint)slot > 5 || (!IsV2 && slot < 4)) return false;
            if (IsV2 && (view.ReadInt32(ModeOffset(IsErrorSlot(slot))) != 0) != (slot >= 4)) return false;
            return view.ReadInt32(SlotOffset(slot)) != 0;
        }

        internal int SlotLength(int slot) => HasSlot(slot) ? view.ReadInt32(SlotOffset(slot) + 4) : 0;

        private bool CanPublish(int slot)
        {
            bool error = IsErrorSlot(slot);
            if (HasSlot(error ? 5 : 4)) return false;
            if (slot < 4) return IsV2 && !HasSlot(slot);
            return !HasSlot(error ? 2 : 0) && !HasSlot(error ? 3 : 1);
        }

        internal int SelectSlot(bool error, int wireBytes, bool early)
        {
            if (wireBytes < BlockCodec.MinPhysicalWireBlockBytes ||
                wireBytes > StorageRuntimeLimits.MaxWireBlockBytes) return -1;
            int first = error ? 2 : 0;
            if (IsV2 && early && wireBytes <= SubCapacity)
                return CanPublish(first) ? first : CanPublish(first + 1) ? first + 1 : -1;
            int full = error ? 5 : 4;
            return CanPublish(full) ? full : -1;
        }

        private void PrepareMode(int slot)
        {
            bool error = IsErrorSlot(slot);
            if (slot < 4)
            {
                if (view.ReadInt32(ModeOffset(error)) != 0) EnterSubMode(error);
                return;
            }
            view.Write(ModeOffset(error), FullMarker);
            Thread.MemoryBarrier();
            Transition?.Invoke("full-mode");
        }

        private void EnterSubMode(bool error)
        {
            // This offset can contain ciphertext, even bytes copied from a genuine subslot.
            // The full publication is already invalid. Erase this word before exposing subslots.
            view.Write(SlotOffset(error ? 3 : 1), 0);
            Thread.MemoryBarrier();
            Transition?.Invoke("sub1-cleared");
            view.Write(ModeOffset(error), 0);
            Thread.MemoryBarrier();
            Transition?.Invoke("sub-mode");
        }

        private static readonly int[] ReplayOrder = { 5, 2, 3, 4, 0, 1 };
        internal int NextReplaySlot()
        {
            int next = -1;
            long earliest = long.MaxValue;
            foreach (var slot in ReplayOrder)
            {
                if (!HasSlot(slot)) continue;
                long target = view.ReadInt64(SlotOffset(slot) + TargetOffset);
                if (next < 0 || (target > 0 && target < earliest))
                {
                    next = slot;
                    if (target > 0) earliest = target;
                }
            }
            return next;
        }

        internal void WritePendingHeader(VerifiedFileHeader file, long cleanup)
        {
            if (!IsV2) throw new InvalidOperationException();
            var bytes = file.CopyBytes();
            byte[] prefix = new byte[8];
            Wire.Put64(prefix, 0, cleanup);
            var tag = new byte[32];
            Authenticate(6, prefix, bytes, tag);
            view.Write(0, 0);
            Thread.MemoryBarrier();
            Transition?.Invoke("pending-invalid");
            view.WriteArray(8, prefix, 0, 8);
            Transition?.Invoke("pending-prefix");
            view.WriteArray(16, tag, 0, 32);
            Transition?.Invoke("pending-tag");
            view.WriteArray(512, bytes, 0, bytes.Length);
            Thread.MemoryBarrier();
            Transition?.Invoke("pending-data");
            view.Write(0, PendingMarker);
            Transition?.Invoke("pending-published");
        }

        internal string ReadPendingKeyId(long day, long cleanup, byte[] directoryId)
        {
            var bytes = ReadAuthenticatedPendingBytes(day, cleanup, directoryId);
            if (bytes == null) return null;
            try { return JournalIo.ReadKeyId(bytes, 64, 65); }
            catch (StorageFormatException) { return null; }
        }

        internal VerifiedFileHeader ReadPendingHeader(long day, long cleanup, byte[] directoryId, KeyMaterial dataKey)
        {
            var bytes = ReadAuthenticatedPendingBytes(day, cleanup, directoryId);
            if (bytes == null) return null;
            try { return FileHeaderCodec.Verify(bytes, dataKey); }
            catch (StorageFormatException) { return null; }
        }

        private byte[] ReadAuthenticatedPendingBytes(long day, long cleanup, byte[] directoryId)
        {
            if (!IsV2 || view.ReadInt32(0) != PendingMarker || view.ReadInt64(8) != cleanup) return null;
            byte[] prefix = new byte[8], bytes = new byte[512], expected = new byte[32];
            view.ReadArray(8, prefix, 0, 8);
            view.ReadArray(16, expected, 0, 32);
            view.ReadArray(512, bytes, 0, bytes.Length);
            Span<byte> tag = stackalloc byte[32];
            Authenticate(6, prefix, bytes, tag);
            return CryptographicOperations.FixedTimeEquals(expected, tag) && Wire.I64(prefix, 0) == cleanup
                && Wire.I64(bytes, 16) == day && CryptographicOperations.FixedTimeEquals(bytes.AsSpan(48, 16), directoryId)
                ? bytes : null;
        }
    }
}
