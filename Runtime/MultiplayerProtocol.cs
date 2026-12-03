// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;

namespace Geurts.GameForge.Multiplayer
{
    /// <summary>Separates timely replaceable state, durable decisions and bounded world transfers.</summary>
    public enum MULTIPLAYER_LANE : byte { CONTROL, REALTIME, BULK }

    /// <summary>Validated fragment view. The caller owns the input buffer until consumption completes.</summary>
    public readonly struct MultiplayerPacket
    {
        public readonly MULTIPLAYER_LANE Lane;
        public readonly ushort Operation;
        public readonly ulong Session;
        public readonly uint Sequence;
        public readonly ushort Length;
        public readonly byte Index, Count;
        public readonly ArraySegment<byte> Payload;

        /// <summary>Captures a validated packet without copying its payload.</summary>
        internal MultiplayerPacket(MULTIPLAYER_LANE lane, ushort operation, ulong session, uint sequence, ushort length, byte index, byte count, ArraySegment<byte> payload)
        { Lane = lane; Operation = operation; Session = session; Sequence = sequence; Length = length; Index = index; Count = count; Payload = payload; }
    }

    /// <summary>Defines the new GGF2 wire family with fixed little-endian framing and allocation-free header decoding.</summary>
    public static class MultiplayerPacketCodec
    {
        public const byte Version = 1;
        public const int HeaderBytes = 24, FragmentBytes = 960, MaximumMessageBytes = 65535;
        private const uint Magic = 0x32464747;

        /// <summary>Writes one bounded fragment into caller-owned storage.</summary>
        /// <returns>The complete datagram length.</returns>
        public static int Write(byte[] destination, MULTIPLAYER_LANE lane, ushort operation, ulong session, uint sequence, byte[] payload, int index)
        {
            if (payload == null || payload.Length > MaximumMessageBytes || (byte)lane > 2 || session == 0 || operation == 0)
                throw new ArgumentException("Invalid multiplayer message.");
            int count = Math.Max(1, (payload.Length + FragmentBytes - 1) / FragmentBytes);
            if (index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index));
            int offset = index * FragmentBytes, length = Math.Min(FragmentBytes, payload.Length - offset);
            if (destination == null || destination.Length < HeaderBytes + length) throw new ArgumentException("Datagram storage is too small.");
            Put(destination, 0, Magic, 4); destination[4] = Version; destination[5] = (byte)lane;
            Put(destination, 6, operation, 2); Put(destination, 8, session, 8); Put(destination, 16, sequence, 4);
            Put(destination, 20, (ushort)payload.Length, 2); destination[22] = (byte)index; destination[23] = (byte)count;
            Buffer.BlockCopy(payload, offset, destination, HeaderBytes, length);
            return HeaderBytes + length;
        }

        /// <summary>Checks framing, exact lengths and session binding before exposing a payload view.</summary>
        public static MultiplayerPacket Read(ArraySegment<byte> bytes, ulong expectedSession)
        {
            if (bytes.Array == null || bytes.Count < HeaderBytes || bytes.Count > HeaderBytes + FragmentBytes)
                throw new InvalidDataException("Invalid multiplayer datagram size.");
            byte[] buffer = bytes.Array; int start = bytes.Offset;
            if (Get(buffer, start, 4) != Magic || buffer[start + 4] != Version || buffer[start + 5] > 2)
                throw new InvalidDataException("Incompatible multiplayer protocol.");
            ulong session = Get(buffer, start + 8, 8); ushort operation = (ushort)Get(buffer, start + 6, 2);
            int length = (ushort)Get(buffer, start + 20, 2), index = buffer[start + 22], count = buffer[start + 23];
            int expectedCount = Math.Max(1, (length + FragmentBytes - 1) / FragmentBytes);
            if (session == 0 || expectedSession != 0 && session != expectedSession || operation == 0 || count != expectedCount || index >= count ||
                bytes.Count - HeaderBytes != Math.Min(FragmentBytes, length - index * FragmentBytes))
                throw new InvalidDataException("Invalid multiplayer fragment or session.");
            return new MultiplayerPacket((MULTIPLAYER_LANE)buffer[start + 5], operation, session, (uint)Get(buffer, start + 16, 4),
                (ushort)length, (byte)index, (byte)count, new ArraySegment<byte>(buffer, start + HeaderBytes, bytes.Count - HeaderBytes));
        }

        /// <summary>Writes an unsigned little-endian field.</summary>
        private static void Put(byte[] buffer, int offset, ulong value, int count)
        { for (int index = 0; index < count; index++) buffer[offset + index] = (byte)(value >> (index * 8)); }

        /// <summary>Reads an unsigned little-endian field.</summary>
        private static ulong Get(byte[] buffer, int offset, int count)
        { ulong value = 0; for (int index = 0; index < count; index++) value |= (ulong)buffer[offset + index] << (index * 8); return value; }
    }

    /// <summary>Bounds reassembly memory, rejects shape changes and expires incomplete messages without extending their deadlines.</summary>
    public sealed class MultiplayerReassembler
    {
        /// <summary>Owns the fixed shape and received-fragment bitmap for one message.</summary>
        private sealed class Pending
        {
            internal MultiplayerPacket First;
            internal byte[] Bytes;
            internal bool[] Parts;
            internal int Received;
            internal double Started;
        }
        private readonly Dictionary<uint, Pending> _pending = new Dictionary<uint, Pending>();
        private readonly List<uint> _expired = new List<uint>();
        private int _allocated;
        private double _oldestBulkStart = double.PositiveInfinity;
        private double _oldestOtherStart = double.PositiveInfinity;
        private readonly HashSet<uint> _completed = new HashSet<uint>();
        private readonly Queue<uint> _completionOrder = new Queue<uint>();
        private uint _highest;
        private bool _hasHighest;
        private readonly Dictionary<ushort, uint> _latestRealtime = new Dictionary<ushort, uint>();
        public int PendingBytes => _allocated;
        public int PendingCount => _pending.Count;
        public bool LastFragmentAccepted { get; private set; }

        /// <summary>Admits one fragment. Null means the message is still incomplete.</summary>
        public byte[] Add(MultiplayerPacket packet, double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now)) throw new ArgumentOutOfRangeException(nameof(now));
            LastFragmentAccepted = false;
            if (packet.Lane == MULTIPLAYER_LANE.REALTIME && _latestRealtime.TryGetValue(packet.Operation, out uint latest) && packet.Sequence <= latest) return null;
            if (_completed.Contains(packet.Sequence)) { LastFragmentAccepted = true; return null; }
            if (_hasHighest && packet.Sequence < _highest && _highest - packet.Sequence >= 256 && !_pending.ContainsKey(packet.Sequence)) return null;
            ExpirePending(now);
            if (packet.Count == 1)
            {
                if (_pending.ContainsKey(packet.Sequence)) throw new InvalidDataException("Multiplayer fragment shape changed.");
                var result = new byte[packet.Payload.Count];
                Buffer.BlockCopy(packet.Payload.Array, packet.Payload.Offset, result, 0, result.Length);
                LastFragmentAccepted = true; Complete(packet); return result;
            }
            if (!_pending.TryGetValue(packet.Sequence, out Pending pending))
            {
                while (_pending.Count >= 8 || _allocated + packet.Length > 262144)
                {
                    // Missing replaceable frames must not disconnect a healthy client under packet loss.
                    if (packet.Lane != MULTIPLAYER_LANE.REALTIME) throw new InvalidDataException("Multiplayer reassembly budget exceeded.");
                    uint oldest = 0; double started = double.MaxValue; bool found = false;
                    foreach (var pair in _pending)
                        if (pair.Value.First.Lane == MULTIPLAYER_LANE.REALTIME && pair.Value.Started < started)
                        { oldest = pair.Key; started = pair.Value.Started; found = true; }
                    if (!found) return null;
                    Remove(oldest);
                }
                pending = new Pending { First = packet, Bytes = new byte[packet.Length], Parts = new bool[packet.Count], Started = now };
                _pending.Add(packet.Sequence, pending); _allocated += packet.Length;
                TrackStart(pending);
            }
            if (pending.First.Session != packet.Session || pending.First.Operation != packet.Operation || pending.First.Lane != packet.Lane ||
                pending.Bytes.Length != packet.Length || pending.Parts.Length != packet.Count) throw new InvalidDataException("Multiplayer fragment shape changed.");
            int offset = packet.Index * MultiplayerPacketCodec.FragmentBytes;
            if (pending.Parts[packet.Index])
            {
                for (int index = 0; index < packet.Payload.Count; index++)
                    if (pending.Bytes[offset + index] != packet.Payload.Array[packet.Payload.Offset + index]) throw new InvalidDataException("Conflicting duplicate fragment.");
                LastFragmentAccepted = true;
                return null;
            }
            Buffer.BlockCopy(packet.Payload.Array, packet.Payload.Offset, pending.Bytes, offset, packet.Payload.Count);
            pending.Parts[packet.Index] = true;
            LastFragmentAccepted = true;
            if (++pending.Received != pending.Parts.Length) return null;
            Remove(packet.Sequence);
            Complete(packet);
            return pending.Bytes;
        }

        /// <summary>Scans only when a tracked start time could be past its lane's original age limit.</summary>
        private void ExpirePending(double now)
        {
            // Removed messages can only make these lower bounds older than the remaining messages.
            if (_pending.Count == 0 || (now - _oldestBulkStart <= 12 && now - _oldestOtherStart <= 3)) return;

            _oldestBulkStart = _oldestOtherStart = double.PositiveInfinity;
            _expired.Clear();
            foreach (var pair in _pending)
            {
                Pending pending = pair.Value;
                if (now - pending.Started > (pending.First.Lane == MULTIPLAYER_LANE.BULK ? 12 : 3))
                    _expired.Add(pair.Key);
                else
                    TrackStart(pending);
            }
            foreach (uint sequence in _expired) Remove(sequence);
        }

        /// <summary>Tracks the earliest possible expiry input for each timeout duration.</summary>
        private void TrackStart(Pending pending)
        {
            if (pending.First.Lane == MULTIPLAYER_LANE.BULK)
                _oldestBulkStart = Math.Min(_oldestBulkStart, pending.Started);
            else
                _oldestOtherStart = Math.Min(_oldestOtherStart, pending.Started);
        }

        /// <summary>Retains a bounded completion window so duplicate traffic never dispatches twice.</summary>
        private void Complete(MultiplayerPacket packet)
        {
            uint sequence = packet.Sequence;
            _completed.Add(sequence); _completionOrder.Enqueue(sequence);
            if (_completionOrder.Count > 256) _completed.Remove(_completionOrder.Dequeue());
            if (!_hasHighest || sequence > _highest) { _highest = sequence; _hasHighest = true; }
            if (packet.Lane == MULTIPLAYER_LANE.REALTIME)
            {
                if (!_latestRealtime.ContainsKey(packet.Operation) && _latestRealtime.Count >= 128) throw new InvalidDataException("Realtime operation budget exceeded.");
                _latestRealtime[packet.Operation] = sequence;
                _expired.Clear();
                foreach (var pair in _pending)
                    if (pair.Value.First.Lane == packet.Lane && pair.Value.First.Operation == packet.Operation && pair.Key < sequence) _expired.Add(pair.Key);
                foreach (uint key in _expired) Remove(key);
            }
        }

        /// <summary>Releases one completed or expired message's memory budget.</summary>
        private void Remove(uint sequence)
        { if (_pending.TryGetValue(sequence, out Pending pending)) { _allocated -= pending.Bytes.Length; _pending.Remove(sequence); } }

        /// <summary>Discards all pending state at session teardown.</summary>
        public void Clear()
        {
            _pending.Clear();
            _oldestBulkStart = _oldestOtherStart = double.PositiveInfinity;
            _allocated = 0; _completed.Clear(); _completionOrder.Clear(); _latestRealtime.Clear();
            _hasHighest = false; _highest = 0; LastFragmentAccepted = false;
        }
    }
}
