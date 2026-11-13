// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;

namespace Geurts.GameForge.Multiplayer
{
    /// <summary>Describes which authority may originate one application operation.</summary>
    public enum MULTIPLAYER_DIRECTION { BIDIRECTIONAL, CLIENT_INTENT, HOST_STATE }

    /// <summary>Immutable application-defined message rule, independent of game content and transport.</summary>
    public sealed class MultiplayerMessageContract
    {
        public ushort Operation { get; }
        public MULTIPLAYER_LANE Lane { get; }
        public int MaximumBytes { get; }
        public MULTIPLAYER_DIRECTION Direction { get; }
        /// <summary>Defines a bounded operation; zero and the internal repair operation are reserved.</summary>
        public MultiplayerMessageContract(ushort operation, MULTIPLAYER_LANE lane, int maximumBytes,
            MULTIPLAYER_DIRECTION direction = MULTIPLAYER_DIRECTION.BIDIRECTIONAL)
        {
            if (operation == 0 || operation == ushort.MaxValue || (byte)lane > 2 || maximumBytes < 0 || maximumBytes > MultiplayerPacketCodec.MaximumMessageBytes || (uint)direction > 2)
                throw new ArgumentException("Invalid application message contract.");
            Operation = operation; Lane = lane; MaximumBytes = maximumBytes; Direction = direction;
        }
    }

    /// <summary>Game-supplied operation table shared by local dispatch, outbound validation and inbound framing.</summary>
    /// <remarks>Help: define a stable operation number, delivery lane, payload bound and sender direction for each message. This validates transport intent; games still validate authentication and gameplay permissions.</remarks>
    public sealed class MultiplayerProtocolContract
    {
        private readonly Dictionary<ushort, MultiplayerMessageContract> _messages = new Dictionary<ushort, MultiplayerMessageContract>();
        /// <summary>Copies an explicit operation table and rejects ambiguous or empty protocols.</summary>
        public MultiplayerProtocolContract(IEnumerable<MultiplayerMessageContract> messages)
        {
            if (messages == null) throw new ArgumentNullException(nameof(messages));
            foreach (var message in messages)
            {
                if (message == null || _messages.ContainsKey(message.Operation)) throw new ArgumentException("Duplicate or missing application operation.");
                _messages.Add(message.Operation, message);
            }
            if (_messages.Count == 0) throw new ArgumentException("Define at least one application operation.");
        }
        /// <summary>Returns the declared lane, rejecting undeclared operations.</summary>
        public MULTIPLAYER_LANE Lane(ushort operation)
        { return Require(operation).Lane; }
        /// <summary>Checks the complete logical size before reassembly allocation or local dispatch.</summary>
        public void Validate(ushort operation, MULTIPLAYER_LANE lane, int length, bool senderIsHost)
        {
            var message = Require(operation);
            if (lane != message.Lane || length < 0 || length > message.MaximumBytes ||
                senderIsHost && message.Direction == MULTIPLAYER_DIRECTION.CLIENT_INTENT || !senderIsHost && message.Direction == MULTIPLAYER_DIRECTION.HOST_STATE)
                throw new InvalidDataException("Application message lane, length or sender direction rejected.");
        }
        /// <summary>Resolves a declared operation without inventing a default delivery policy.</summary>
        private MultiplayerMessageContract Require(ushort operation)
        {
            if (!_messages.TryGetValue(operation, out var message)) throw new InvalidDataException("Undeclared application operation.");
            return message;
        }
    }
}
