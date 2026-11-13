// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Server;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.Cooperative.Tests
{
    /// <summary>Checks the full untrusted movement domain, compatibility admission inputs and pre-Awake scene/native ownership policy.</summary>
    public sealed class CoopAdmissionTests
    {
        private readonly List<Object> _owned = new List<Object>();
        /// <summary>Releases only transient objects created by this test fixture.</summary>
        [TearDown]
        public void Cleanup() { for (int i = _owned.Count - 1; i >= 0; i--) if (_owned[i]) Object.DestroyImmediate(_owned[i]); _owned.Clear(); }
        /// <summary>Exhausts every two-byte input combination, ensuring malformed and diagonal inputs never exceed server speed.</summary>
        [Test]
        public void EveryQuantizedInputIsFiniteAndSpeedBounded()
        {
            for (int x = -128; x <= 127; x++) for (int y = -128; y <= 127; y++)
            {
                Vector2 value = CoopPredictedPawn.Decode((sbyte)x, (sbyte)y);
                Assert.That(value.sqrMagnitude, Is.LessThanOrEqualTo(1.000001f));
                if (x == -128 || y == -128) Assert.That(value, Is.EqualTo(Vector2.zero));
            }
            Assert.That(CoopPredictedPawn.Sanitize(new Vector2(float.NaN, 1)), Is.EqualTo(Vector2.zero));
            Assert.That(CoopPredictedPawn.Sanitize(new Vector2(1, float.PositiveInfinity)), Is.EqualTo(Vector2.zero));
        }
        /// <summary>Rejects empty, excessive and malformed endpoint data before socket acquisition.</summary>
        [Test]
        public void EndpointAdmissionIsBoundedAndSteamIdsStayLossless()
        {
            foreach (string address in new[] { null, "", " ", "host name", "host\n", new string('a', 254) }) Assert.That(MultiplayerSessionService.IsValidAddress(COOP_TRANSPORT.LOCAL_TUGBOAT, address), Is.False);
            foreach (string address in new[] { "localhost", "127.0.0.1", "::1", "coop.example" }) Assert.That(MultiplayerSessionService.IsValidAddress(COOP_TRANSPORT.LOCAL_TUGBOAT, address), Is.True);
            Assert.That(MultiplayerSessionService.IsValidAddress(COOP_TRANSPORT.STEAM_P2P, "76561198000000001"), Is.True);
            foreach (string address in new[] { "localhost", "0", "00000000000000000", "+76561198000000001", "76561198000000001 " }) Assert.That(MultiplayerSessionService.IsValidAddress(COOP_TRANSPORT.STEAM_P2P, address), Is.False);
        }
        /// <summary>Fails closed on hidden-scene persistence, automatic hosting, active roots and missing spawnable registration.</summary>
        [Test]
        public void UnsafeManagerPolicyIsRejectedBeforeAwake()
        {
            var profile = CreateProfile(out var manager, out _); Assert.That(profile.ValidateProfile(), Is.Empty);
            SetBool(manager, "_dontDestroyOnLoad", true); Assert.That(profile.ValidateProfile(), Does.Contain("Dont Destroy"));
            SetBool(manager, "_dontDestroyOnLoad", false); manager.GetComponent<ServerManager>().SetStartOnHeadless(true); Assert.That(profile.ValidateProfile(), Does.Contain("headless"));
            manager.GetComponent<ServerManager>().SetStartOnHeadless(false); manager.SpawnablePrefabs.Clear(); Assert.That(profile.ValidateProfile(), Does.Contain("Register"));
            Assert.That(NetworkManager.Instances.Count, Is.Zero, "Validation must never Awake a manager.");
        }
        /// <summary>Rejects Steam claims on a local transport and changes compatibility when cadence or simulation rules change.</summary>
        [Test]
        public void CompatibilityIncludesTimingRulesAndDeclaredContent()
        {
            var profile = CreateProfile(out _, out var pawn); var configuration = new MultiplayerConfiguration(); uint first = profile.Fingerprint(configuration);
            configuration.snapshotRate = 20; Assert.That(profile.Fingerprint(configuration), Is.Not.EqualTo(first)); configuration.snapshotRate = 30;
            var serialized = new SerializedObject(pawn); serialized.FindProperty("_speed").floatValue = 7; serialized.ApplyModifiedPropertiesWithoutUndo(); Assert.That(profile.Fingerprint(configuration), Is.Not.EqualTo(first));
            serialized = new SerializedObject(profile); serialized.FindProperty("_transport").intValue = 1; serialized.ApplyModifiedPropertiesWithoutUndo(); Assert.That(profile.ValidateProfile(), Does.Contain("FishySteamworks"));
        }
        /// <summary>Constructs a passive transient profile for admission-policy checks.</summary>
        private MultiplayerNetworkProfile CreateProfile(out NetworkManager manager, out CoopPredictedPawn pawn)
        {
            var root = new GameObject("CTRL_Multiplayer_PolicyFixture"); _owned.Add(root); root.SetActive(false);
            var transport = root.AddComponent<Tugboat>(); root.AddComponent<TransportManager>().Transport = transport; root.AddComponent<ServerManager>().SetStartOnHeadless(false);
            manager = root.AddComponent<NetworkManager>(); SetBool(manager, "_dontDestroyOnLoad", false);
            var pawnRoot = new GameObject("OBJ_Multiplayer_PolicyPawn"); _owned.Add(pawnRoot); pawnRoot.SetActive(false);
            var networkObject = pawnRoot.AddComponent<NetworkObject>(); SetBool(networkObject, "_enablePrediction", true); SetBool(networkObject, "_enableStateForwarding", true); pawn = pawnRoot.AddComponent<CoopPredictedPawn>();
            var prefabs = ScriptableObject.CreateInstance<SinglePrefabObjects>(); _owned.Add(prefabs); prefabs.AddObject(networkObject, false, false); manager.SpawnablePrefabs = prefabs;
            var profile = ScriptableObject.CreateInstance<MultiplayerNetworkProfile>(); _owned.Add(profile); var data = new SerializedObject(profile);
            var protocol = ScriptableObject.CreateInstance<MultiplayerProtocolDefinition>(); _owned.Add(protocol); data.FindProperty("_protocol").objectReferenceValue = protocol;
            data.FindProperty("_managerPrefab").objectReferenceValue = manager; data.FindProperty("_playerPrefab").objectReferenceValue = pawn; data.ApplyModifiedPropertiesWithoutUndo(); return profile;
        }
        /// <summary>Changes only a transient fixture property through Unity serialization.</summary>
        private static void SetBool(Object target, string field, bool value) { var data = new SerializedObject(target); data.FindProperty(field).boolValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
