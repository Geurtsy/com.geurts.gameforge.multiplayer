// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Serializing;
using FishNet.Transporting;

namespace Geurts.GameForge.Multiplayer.FishNet
{
    /// <summary>One bounded datagram. Custom serializers reject oversized wire buffers before allocation.</summary>
    public struct MultiplayerDatagram : IBroadcast { public ArraySegment<byte> Bytes; }

    /// <summary>Implements the exact bounded broadcast serializer used by the pinned FishNet code generator.</summary>
    public static class MultiplayerDatagramSerializers
    {
        /// <summary>Writes a bounded datagram without an unbounded generated collection serializer.</summary>
        public static void WriteMultiplayerDatagram(this Writer writer, MultiplayerDatagram value)
        {
            int length = value.Bytes.Count;
            if (length < MultiplayerPacketCodec.HeaderBytes || length > MultiplayerPacketCodec.HeaderBytes + MultiplayerPacketCodec.FragmentBytes)
                throw new InvalidDataException("Invalid multiplayer broadcast length.");
            writer.WriteUInt16((ushort)length); writer.WriteUInt8Array(value.Bytes.Array, value.Bytes.Offset, length);
        }

        /// <summary>Validates the length before allocating the datagram buffer.</summary>
        public static MultiplayerDatagram ReadMultiplayerDatagram(this Reader reader)
        {
            int length = reader.ReadUInt16();
            if (length < MultiplayerPacketCodec.HeaderBytes || length > MultiplayerPacketCodec.HeaderBytes + MultiplayerPacketCodec.FragmentBytes || length > reader.Remaining)
                throw new InvalidDataException("Multiplayer broadcast length rejected.");
            return new MultiplayerDatagram { Bytes = reader.ReadArraySegment(length) };
        }
    }

    /// <summary>Owns protocol bindings for one configured FishNet manager, with bounded bulk scheduling and peer-local assembly state.</summary>
    /// <remarks>Help: create a configured inactive manager prefab using the package Editor helper. The game owns admission and session identity. Dispose before destroying the manager or shutting down Steam.</remarks>
    public sealed class MultiplayerConnection : IDisposable
    {
        /// <summary>Owns one outgoing logical message while its fragments are scheduled.</summary>
        private sealed class Outgoing
        {
            internal int Peer, Index, RemainingFragments;
            internal ushort Operation;
            internal byte[] Payload;
            internal uint Sequence;
            internal ulong Session;
            internal MULTIPLAYER_LANE Lane;
            internal bool[] Acknowledged;
            internal double[] LastSent;
            internal double Deadline;
        }
        /// <summary>Tracks admission-independent resource limits for a connected transport peer.</summary>
        private sealed class PeerState
        {
            internal readonly MultiplayerReassembler[] Assemblies = { new MultiplayerReassembler(), new MultiplayerReassembler(), new MultiplayerReassembler() };
            internal double Window;
            internal int Bytes, Messages;
        }
        private readonly NetworkManager _manager;
        private readonly MultiplayerProtocolContract _protocol;
        private readonly Func<int, bool> _admission;
        private readonly Dictionary<int, PeerState> _peers = new Dictionary<int, PeerState>();
        private readonly Queue<Outgoing> _bulk = new Queue<Outgoing>();
        private readonly Dictionary<(int, uint), Outgoing> _pendingBulk = new Dictionary<(int, uint), Outgoing>();
        private const ushort FragmentAcknowledgement = ushort.MaxValue;
        private int _bulkBytes;
        private readonly uint[] _sequences = new uint[3];
        private double _lastFlush, _bulkTokens;
        private readonly byte[] _acknowledgement = new byte[5];
        private bool _disposed;
        public ulong Session { get; }
        public bool IsHost => _manager.IsServerStarted;
        public long SentBytes { get; private set; }
        public long ReceivedBytes { get; private set; }
        public int BulkBytes => _bulkBytes;
        public long BulkRetries { get; private set; }

        /// <summary>Reports retained world bytes for one peer so the gameplay producer can apply backpressure before queue limits.</summary>
        public int BulkBytesForPeer(int peer)
        {
            int bytes = 0; foreach (var outgoing in _bulk) if (outgoing.Peer == peer) bytes += outgoing.Payload.Length;
            return bytes;
        }
        public event Action<int, string> PeerConnected;
        public event Action<int> PeerDisconnected;
        public event Action<int, ushort, byte[]> Message;
        public event Action<string> Failed;

        /// <summary>Binds one already configured manager. Construction starts neither Steam nor a connection.</summary>
        public MultiplayerConnection(NetworkManager manager, ulong session, MultiplayerProtocolContract protocol = null, Func<int, bool> admission = null)
        {
            _protocol = protocol; _admission = admission;
            _manager = manager ? manager : throw new ArgumentNullException(nameof(manager)); Session = session;
            manager.ServerManager.RegisterBroadcast<MultiplayerDatagram>(ReceiveServer);
            manager.ClientManager.RegisterBroadcast<MultiplayerDatagram>(ReceiveClient);
            manager.ServerManager.OnRemoteConnectionState += RemoteState;
            manager.ServerManager.OnAuthenticationResult += AuthenticatedServer;
            manager.ClientManager.OnClientConnectionState += ClientState;
            manager.ClientManager.OnAuthenticated += AuthenticatedClient;
            manager.TimeManager.OnPostTick += Flush;
        }

        /// <summary>Starts one server and its local client using the configured transport.</summary>
        public bool StartHost()
        {
            if (_disposed || Session == 0) return false;
            if (!_manager.ServerManager.StartConnection()) return false;
            if (_manager.ClientManager.StartConnection()) return true;
            _manager.ServerManager.StopConnection(true); return false;
        }

        /// <summary>Starts an authoritative server whose game-owned local client uses the same admission rules.</summary>
        public bool StartServer() => !_disposed && Session != 0 && _manager.ServerManager.StartConnection();

        /// <summary>Starts a client connection using its configured Steam identity or local endpoint.</summary>
        public bool StartClient(string address)
        {
            if (_disposed || string.IsNullOrWhiteSpace(address)) return false;
            _manager.TransportManager.Transport.SetClientAddress(address);
            return _manager.ClientManager.StartConnection();
        }

        /// <summary>Queues a bounded logical message. Bulk messages consume a capped per-tick budget.</summary>
        public void Send(int peer, ushort operation, byte[] payload, MULTIPLAYER_LANE lane)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(MultiplayerConnection));
            if (_admission != null && !_admission(peer)) throw new InvalidOperationException("Complete cooperative admission before sending application messages.");
            if (Session == 0 || operation == 0 || operation == FragmentAcknowledgement || payload == null || payload.Length > MultiplayerPacketCodec.MaximumMessageBytes || (byte)lane > 2)
                throw new ArgumentException("Invalid multiplayer message.");
            _protocol?.Validate(operation, lane, payload.Length, IsHost);
            uint sequence = NextSequence(lane);
            if (lane == MULTIPLAYER_LANE.BULK)
            {
                if (_bulk.Count >= 32 || _bulkBytes + payload.Length > 262144) throw new InvalidOperationException("Multiplayer bulk queue is full.");
                var outgoing = new Outgoing { Peer = peer, Operation = operation, Payload = payload, Sequence = sequence, Session = Session, Lane = lane };
                // Retain immutable bytes: callers may reuse their source buffer after dispatch.
                outgoing.Payload = (byte[])payload.Clone();
                int fragments = Math.Max(1, (payload.Length + MultiplayerPacketCodec.FragmentBytes - 1) / MultiplayerPacketCodec.FragmentBytes);
                outgoing.Acknowledged = new bool[fragments]; outgoing.LastSent = new double[fragments];
                outgoing.RemainingFragments = fragments;
                outgoing.Deadline = UnityEngine.Time.realtimeSinceStartupAsDouble + 10;
                _bulk.Enqueue(outgoing); _pendingBulk.Add((peer, outgoing.Sequence), outgoing); _bulkBytes += payload.Length;
            }
            else
            {
                int count = Math.Max(1, (payload.Length + MultiplayerPacketCodec.FragmentBytes - 1) / MultiplayerPacketCodec.FragmentBytes);
                for (int index = 0; index < count; index++) SendPacket(peer, operation, payload, lane, Session, sequence, index);
            }
        }

        /// <summary>Schedules bounded selective repair on the unreliable channel so bulk never blocks reliable game decisions.</summary>
        public void Flush()
        {
            if (_disposed) return;
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            // Aggregate byte tokens cap bandwidth and prevent a stalled frame accumulating a large burst.
            _bulkTokens = Math.Min(15360, _bulkTokens + Math.Max(0, now - _lastFlush) * 65536); _lastFlush = now;
            int visits = Math.Min(512, _bulk.Count * 16), budget = 16;
            while (visits-- > 0 && budget > 0 && _bulk.Count > 0)
            {
                Outgoing outgoing = _bulk.Dequeue();
                if (outgoing.RemainingFragments == 0 || outgoing.Session != Session)
                { _pendingBulk.Remove((outgoing.Peer, outgoing.Sequence)); _bulkBytes -= outgoing.Payload.Length; continue; }
                if (now >= outgoing.Deadline)
                {
                    _pendingBulk.Remove((outgoing.Peer, outgoing.Sequence)); _bulkBytes -= outgoing.Payload.Length;
                    Disconnect(outgoing.Peer); Failed?.Invoke("World transfer timed out without acknowledgement."); continue;
                }
                // Round-robin messages and peers, retaining only unacknowledged fragments.
                for (int checkedParts = 0; checkedParts < outgoing.Acknowledged.Length && budget > 0; checkedParts++)
                {
                    int index = outgoing.Index++ % outgoing.Acknowledged.Length;
                    if (outgoing.Acknowledged[index] || outgoing.LastSent[index] > 0 && now - outgoing.LastSent[index] < .2) continue;
                    int length = MultiplayerPacketCodec.HeaderBytes + Math.Min(MultiplayerPacketCodec.FragmentBytes, outgoing.Payload.Length - index * MultiplayerPacketCodec.FragmentBytes);
                    if (_bulkTokens < length) break;
                    int next = outgoing.Index; outgoing.Index = index; WriteFragment(outgoing); outgoing.Index = next;
                    if (outgoing.LastSent[index] > 0) BulkRetries++;
                    outgoing.LastSent[index] = now; budget--; _bulkTokens -= length;
                    break;
                }
                _bulk.Enqueue(outgoing);
            }
        }

        /// <summary>Encodes one fragment and passes it to FishNet's selected delivery channel.</summary>
        /// <returns>Whether additional fragments remain.</returns>
        private bool WriteFragment(Outgoing outgoing)
        {
            SendPacket(outgoing.Peer, outgoing.Operation, outgoing.Payload, outgoing.Lane, outgoing.Session, outgoing.Sequence, outgoing.Index++);
            return outgoing.Index < Math.Max(1, (outgoing.Payload.Length + MultiplayerPacketCodec.FragmentBytes - 1) / MultiplayerPacketCodec.FragmentBytes);
        }

        /// <summary>Encodes into reusable storage; FishNet serializes the segment synchronously before it is returned to the pool.</summary>
        private void SendPacket(int peer, ushort operation, byte[] payload, MULTIPLAYER_LANE lane, ulong session, uint sequence, int index)
        {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(MultiplayerPacketCodec.HeaderBytes + MultiplayerPacketCodec.FragmentBytes);
            try
            {
                int length = MultiplayerPacketCodec.Write(buffer, lane, operation, session, sequence, payload, index);
                Channel channel = lane == MULTIPLAYER_LANE.CONTROL ? Channel.Reliable : Channel.Unreliable;
                var message = new MultiplayerDatagram { Bytes = new ArraySegment<byte>(buffer, 0, length) };
                if (IsHost)
                {
                    if (_manager.ServerManager.Clients.TryGetValue(peer, out NetworkConnection connection))
                        _manager.ServerManager.Broadcast(connection, message, true, channel);
                    else return;
                }
                else _manager.ClientManager.Broadcast(message, channel);
                SentBytes += length;
            }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
        }

        /// <summary>Receives a datagram with connection-derived remote identity.</summary>
        private void ReceiveServer(NetworkConnection connection, MultiplayerDatagram data, Channel channel) => Receive(connection.ClientId, data, channel);

        /// <summary>Receives a datagram only from the selected server connection.</summary>
        private void ReceiveClient(MultiplayerDatagram data, Channel channel)
        { if (!IsHost) Receive(-1, data, channel); }

        /// <summary>Checks the per-peer budget and session before reassembly and application dispatch.</summary>
        private void Receive(int peer, MultiplayerDatagram data, Channel channel)
        {
            if (_disposed) return;
            try
            {
                if (_admission != null && !_admission(peer)) throw new InvalidDataException("Application traffic arrived before cooperative admission.");
                if (!_peers.TryGetValue(peer, out PeerState state)) _peers.Add(peer, state = new PeerState());
                double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
                if (now - state.Window >= 1) { state.Window = now; state.Bytes = 0; state.Messages = 0; }
                int length = data.Bytes.Count;
                if (++state.Messages > 4096 || (state.Bytes += length) > 2097152) throw new InvalidDataException("Multiplayer receive budget exceeded.");
                MultiplayerPacket packet = MultiplayerPacketCodec.Read(data.Bytes, Session);
                if ((packet.Lane != MULTIPLAYER_LANE.CONTROL) != (channel == Channel.Unreliable)) throw new InvalidDataException("Incorrect multiplayer delivery channel.");
                ReceivedBytes += length;
                if (packet.Operation == FragmentAcknowledgement)
                {
                    if (packet.Lane != MULTIPLAYER_LANE.REALTIME || packet.Count != 1 || packet.Payload.Count != 5) throw new InvalidDataException("Malformed fragment acknowledgement.");
                    byte[] bytes = packet.Payload.Array; int offset = packet.Payload.Offset;
                    uint sequence = (uint)(bytes[offset] | bytes[offset + 1] << 8 | bytes[offset + 2] << 16 | bytes[offset + 3] << 24);
                    int index = bytes[offset + 4];
                    if (_pendingBulk.TryGetValue((peer, sequence), out Outgoing pending))
                    {
                        if (index >= pending.Acknowledged.Length) throw new InvalidDataException("Fragment acknowledgement index rejected.");
                        if (!pending.Acknowledged[index])
                        {
                            pending.Acknowledged[index] = true;
                            pending.RemainingFragments--;
                        }
                    }
                    return;
                }
                MultiplayerReassembler assembly = state.Assemblies[(int)packet.Lane];
                _protocol?.Validate(packet.Operation, packet.Lane, packet.Length, !IsHost);
                byte[] payload = assembly.Add(packet, now);
                if (payload != null) Message?.Invoke(peer, packet.Operation, payload);
                if (packet.Lane == MULTIPLAYER_LANE.BULK && assembly.LastFragmentAccepted) Acknowledge(peer, packet);
            }
            catch (Exception error) when (error is InvalidDataException || error is ArgumentException)
            { Disconnect(peer); Failed?.Invoke(error.Message); }
        }

        /// <summary>Acknowledges only a validated fragment, after successful application dispatch for a completed message.</summary>
        private void Acknowledge(int peer, MultiplayerPacket packet)
        {
            for (int index = 0; index < 4; index++) _acknowledgement[index] = (byte)(packet.Sequence >> (index * 8));
            _acknowledgement[4] = packet.Index;
            SendPacket(peer, FragmentAcknowledgement, _acknowledgement, MULTIPLAYER_LANE.REALTIME, Session, NextSequence(MULTIPLAYER_LANE.REALTIME), 0);
        }

        /// <summary>Keeps realtime traffic and repair acknowledgements from ageing out durable messages on another lane.</summary>
        private uint NextSequence(MULTIPLAYER_LANE lane)
        {
            int index = (int)lane;
            if (_sequences[index] == uint.MaxValue) throw new InvalidOperationException("Start a new session before sequence exhaustion.");
            return ++_sequences[index];
        }

        /// <summary>Publishes a connection with the identity supplied by the configured transport.</summary>
        private void RemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (_disposed) return;
            if (args.ConnectionState == RemoteConnectionState.Stopped) { ForgetPeer(connection.ClientId); PeerDisconnected?.Invoke(connection.ClientId); }
        }

        /// <summary>Publishes server peers only after FishNet authentication permits application broadcasts.</summary>
        private void AuthenticatedServer(NetworkConnection connection, bool authenticated)
        { if (!_disposed && authenticated) PeerConnected?.Invoke(connection.ClientId, _manager.TransportManager.Transport.GetConnectionAddress(connection.ClientId)); }

        /// <summary>Allows a client handshake only after FishNet's server authentication completes.</summary>
        private void AuthenticatedClient() { if (!_disposed && !IsHost) PeerConnected?.Invoke(-1, "server"); }

        /// <summary>Reports local client readiness or the selected host's departure.</summary>
        private void ClientState(ClientConnectionStateArgs args)
        {
            if (_disposed || IsHost) return;
            if (args.ConnectionState == LocalConnectionState.Stopped) { ForgetPeer(-1); PeerDisconnected?.Invoke(-1); }
        }

        /// <summary>Closes the selected peer, or the local client's server connection.</summary>
        public void Disconnect(int peer)
        {
            if (IsHost) { if (_manager.ServerManager.Clients.TryGetValue(peer, out NetworkConnection connection)) connection.Disconnect(true); }
            else _manager.ClientManager.StopConnection();
            ForgetPeer(peer);
        }

        /// <summary>Releases a departed peer's retained transfer budget immediately.</summary>
        private void ForgetPeer(int peer)
        {
            _peers.Remove(peer);
            int count = _bulk.Count;
            while (count-- > 0)
            {
                var outgoing = _bulk.Dequeue();
                if (outgoing.Peer != peer) _bulk.Enqueue(outgoing);
                else { _pendingBulk.Remove((peer, outgoing.Sequence)); _bulkBytes -= outgoing.Payload.Length; }
            }
        }

        /// <summary>Releases protocol bindings and stops only this manager's connections.</summary>
        public void Dispose()
        {
            if (_disposed) return; _disposed = true;
            _manager.TimeManager.OnPostTick -= Flush;
            _manager.ServerManager.UnregisterBroadcast<MultiplayerDatagram>(ReceiveServer);
            _manager.ClientManager.UnregisterBroadcast<MultiplayerDatagram>(ReceiveClient);
            _manager.ServerManager.OnRemoteConnectionState -= RemoteState;
            _manager.ServerManager.OnAuthenticationResult -= AuthenticatedServer;
            _manager.ClientManager.OnClientConnectionState -= ClientState;
            _manager.ClientManager.OnAuthenticated -= AuthenticatedClient;
            var failures = new List<Exception>();
            var transport = _manager.TransportManager.Transport;
            try
            {
                if (_manager.IsServerStarted)
                    _manager.ServerManager.SendDisconnectMessages(new List<NetworkConnection>(_manager.ServerManager.Clients.Values), true);
            }
            catch (Exception error) { failures.Add(error); }
            // Close individual native connections as well as the listen socket before Steam shutdown.
            foreach (int peer in new List<int>(_manager.ServerManager.Clients.Keys))
                try { transport.StopConnection(peer, true); } catch (Exception error) { failures.Add(error); }
            try { _manager.ClientManager.StopConnection(); } catch (Exception error) { failures.Add(error); }
            try { _manager.ServerManager.StopConnection(true); } catch (Exception error) { failures.Add(error); }
            try { transport.Shutdown(); } catch (Exception error) { failures.Add(error); }
            _bulk.Clear(); _pendingBulk.Clear(); _bulkBytes = 0; _peers.Clear();
            Message = null; PeerConnected = null; PeerDisconnected = null; Failed = null;
            if (failures.Count > 0) throw new AggregateException("Multiplayer transport cleanup failed.", failures);
        }
    }
}
