// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer
{
    /// <summary>Authors a reusable, transport-independent operation table without embedding game content or authority policy.</summary>
    [CreateAssetMenu(menuName = "Game Forge/Multiplayer/Protocol Definition", fileName = "DATA_Multiplayer_Protocol")]
    public sealed class MultiplayerProtocolDefinition : ScriptableObject
    {
        /// <summary>Serialized wire-boundary identity, delivery policy and payload limit for one application operation.</summary>
        [Serializable]
        public sealed class MessageDefinition
        {
            [Tooltip("Stable wire operation number; zero and 65535 are reserved."), MinValue(1), MaxValue(65534)]
            public ushort Operation = 1;
            [Tooltip("Delivery lane; reliable control, replaceable realtime state, or selectively repaired bulk data.")]
            public MULTIPLAYER_LANE Lane = MULTIPLAYER_LANE.CONTROL;
            [Tooltip("Maximum logical payload in bytes, from zero through 65535."), MinValue(0), MaxValue(65535)]
            public int MaximumBytes = 1024;
            [Tooltip("Permitted sender role. Games must additionally validate gameplay permissions.")]
            public MULTIPLAYER_DIRECTION Direction;
        }

        [SerializeField, ForgeSection("Messages"), BoxGroup("Messages/Definitions", false), ListDrawerSettings(ShowFoldout = false), InlineProperty, Tooltip("Unique operation rules shared by all peers in this game's protocol.")]
        private MessageDefinition[] _messages = { new MessageDefinition() };

        /// <summary>Copies authored rules into a validated immutable contract for a new connection.</summary>
        public MultiplayerProtocolContract CreateContract()
        {
            if (_messages == null) throw new InvalidOperationException("Assign at least one protocol operation.");
            var contracts = new MultiplayerMessageContract[_messages.Length];
            for (int index = 0; index < contracts.Length; index++)
            {
                var message = _messages[index] ?? throw new InvalidOperationException("Remove missing protocol entries.");
                contracts[index] = new MultiplayerMessageContract(message.Operation, message.Lane, message.MaximumBytes, message.Direction);
            }
            return new MultiplayerProtocolContract(contracts);
        }

        /// <summary>Returns actionable authoring feedback without changing the asset or starting networking.</summary>
        public string Validate()
        {
            try { CreateContract(); return string.Empty; }
            catch (ArgumentException error) { return error.Message; }
            catch (InvalidOperationException error) { return error.Message; }
        }
    }
}
