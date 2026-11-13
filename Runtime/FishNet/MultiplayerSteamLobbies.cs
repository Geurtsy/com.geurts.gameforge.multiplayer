// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Steamworks;

namespace Geurts.GameForge.Multiplayer.FishNet
{
    /// <summary>Safe Steam lobby metadata, independent of Unity Services and native SDK object lifetimes.</summary>
    public sealed class MultiplayerSteamLobby
    {
        public ulong Id, Host, Session;
        public string Name, Compatibility;
        public int Players, Capacity;
    }

    /// <summary>Owns filtered Steam lobby operations and invitation callbacks for an already initialized native owner.</summary>
    /// <remarks>Help: instantiate only after explicit native activation. Call Tick even while an operation is pending. Dispose before shutting down the owning Steam session.</remarks>
    public sealed class MultiplayerSteamLobbies : IDisposable
    {
        private readonly string _compatibility;
        private readonly string _game;
        private readonly Callback<GameLobbyJoinRequested_t> _invite;
        private readonly CallResult<LobbyCreated_t> _created;
        private readonly CallResult<LobbyEnter_t> _entered;
        private readonly CallResult<LobbyMatchList_t> _listed;
        private TaskCompletionSource<MultiplayerSteamLobby> _pendingLobby;
        private TaskCompletionSource<MultiplayerSteamLobby[]> _pendingList;
        private double _deadline;
        private bool _disposed;
        private string _name;
        private ulong _session;
        public ulong CurrentLobby { get; private set; }
        public event Action<ulong> InviteRequested;

        /// <summary>Registers owned callbacks and an exact compatibility filter without starting another native session.</summary>
        public MultiplayerSteamLobbies(string game, string compatibility)
        {
            if (string.IsNullOrWhiteSpace(game) || game.Length > 64) throw new ArgumentException("A bounded game identity is required.");
            _game = game;
            if (string.IsNullOrWhiteSpace(compatibility) || compatibility.Length > 200) throw new ArgumentException("A bounded compatibility identity is required.");
            _compatibility = compatibility;
            _invite = Callback<GameLobbyJoinRequested_t>.Create(value => InviteRequested?.Invoke(value.m_steamIDLobby.m_SteamID));
            _created = CallResult<LobbyCreated_t>.Create(Created);
            _entered = CallResult<LobbyEnter_t>.Create(Entered);
            _listed = CallResult<LobbyMatchList_t>.Create(Listed);
        }

        /// <summary>Creates a public or invite-only Steam lobby with exact game/protocol filtering.</summary>
        public Task<MultiplayerSteamLobby> Create(string name, bool privateLobby, int capacity, ulong session)
        {
            EnsureIdle();
            if (capacity < 2 || capacity > 64 || session == 0 || string.IsNullOrWhiteSpace(name) || name.Length > 48) throw new ArgumentException("Invalid lobby configuration.");
            _name = name; _session = session; _pendingLobby = new TaskCompletionSource<MultiplayerSteamLobby>();
            _created.Set(SteamMatchmaking.CreateLobby(privateLobby ? ELobbyType.k_ELobbyTypePrivate : ELobbyType.k_ELobbyTypePublic, capacity));
            return _pendingLobby.Task;
        }

        /// <summary>Joins one explicitly selected Steam lobby; transport admission remains a separate host decision.</summary>
        public Task<MultiplayerSteamLobby> Join(ulong lobby)
        {
            EnsureIdle(); if (lobby == 0) throw new ArgumentOutOfRangeException(nameof(lobby));
            _pendingLobby = new TaskCompletionSource<MultiplayerSteamLobby>(); _entered.Set(SteamMatchmaking.JoinLobby(new CSteamID(lobby)));
            return _pendingLobby.Task;
        }

        /// <summary>Lists at most fifty public lobbies matching this game's exact protocol/content identity.</summary>
        public Task<MultiplayerSteamLobby[]> Browse()
        {
            EnsureIdle(); _pendingList = new TaskCompletionSource<MultiplayerSteamLobby[]>();
            SteamMatchmaking.AddRequestLobbyListStringFilter("ggf_game", _game, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("ggf_build", _compatibility, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(50);
            _listed.Set(SteamMatchmaking.RequestLobbyList()); return _pendingList.Task;
        }

        /// <summary>Validates the selected Steam lobby owner, session and compatibility metadata.</summary>
        public MultiplayerSteamLobby Read(ulong id)
        {
            var lobby = new CSteamID(id);
            if (SteamMatchmaking.GetLobbyData(lobby, "ggf_game") != _game || SteamMatchmaking.GetLobbyData(lobby, "ggf_build") != _compatibility ||
                !ulong.TryParse(SteamMatchmaking.GetLobbyData(lobby, "ggf_session"), out ulong session) || session == 0)
                throw new InvalidOperationException("Steam lobby game, protocol or content does not match.");
            int capacity = SteamMatchmaking.GetLobbyMemberLimit(lobby);
            if (capacity < 2 || capacity > 64) throw new InvalidOperationException("Steam lobby capacity is incompatible.");
            return new MultiplayerSteamLobby { Id = id, Host = SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID, Session = session,
                Name = SteamMatchmaking.GetLobbyData(lobby, "name"), Compatibility = _compatibility,
                Players = SteamMatchmaking.GetNumLobbyMembers(lobby), Capacity = capacity };
        }

        /// <summary>Checks admission against native lobby membership and the connection-derived Steam identity.</summary>
        public bool Contains(ulong user)
        {
            if (_disposed || CurrentLobby == 0 || user == 0) return false;
            var lobby = new CSteamID(CurrentLobby); int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            if (count > 6) return false;
            for (int index = 0; index < count; index++) if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, index).m_SteamID == user) return true;
            return false;
        }

        /// <summary>Leaves only this owner's current membership.</summary>
        public void Leave()
        { if (CurrentLobby != 0) { SteamMatchmaking.LeaveLobby(new CSteamID(CurrentLobby)); CurrentLobby = 0; } }

        /// <summary>Expires a pending operation while retaining its callback to clean up a late native success.</summary>
        public void Tick(double now)
        {
            if (_disposed || now < _deadline) return;
            _pendingLobby?.TrySetException(new TimeoutException("Steam lobby request timed out."));
            _pendingList?.TrySetException(new TimeoutException("Steam lobby search timed out."));
        }

        /// <summary>Refuses overlapping or unresolved native operations.</summary>
        private void EnsureIdle()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(MultiplayerSteamLobbies));
            if (_pendingLobby != null || _pendingList != null) throw new InvalidOperationException("A Steam lobby operation is still pending.");
            _deadline = UnityEngine.Time.realtimeSinceStartupAsDouble + 20;
        }

        /// <summary>Publishes complete creation metadata or releases a late/cancelled native lobby.</summary>
        private void Created(LobbyCreated_t value, bool failed)
        {
            var pending = _pendingLobby; _pendingLobby = null;
            if (failed || value.m_eResult != EResult.k_EResultOK) { pending?.TrySetException(new InvalidOperationException("Steam refused lobby creation: " + value.m_eResult)); return; }
            var lobby = new CSteamID(value.m_ulSteamIDLobby);
            if (_disposed || pending == null || pending.Task.IsCompleted) { SteamMatchmaking.LeaveLobby(lobby); return; }
            try
            {
                if (!SteamMatchmaking.SetLobbyData(lobby, "ggf_game", _game) || !SteamMatchmaking.SetLobbyData(lobby, "ggf_build", _compatibility) ||
                    !SteamMatchmaking.SetLobbyData(lobby, "ggf_session", _session.ToString()) || !SteamMatchmaking.SetLobbyData(lobby, "name", _name))
                    throw new InvalidOperationException("Steam lobby metadata could not be published.");
                CurrentLobby = value.m_ulSteamIDLobby; pending.TrySetResult(Read(CurrentLobby));
            }
            catch (Exception error) { SteamMatchmaking.LeaveLobby(lobby); CurrentLobby = 0; pending.TrySetException(error); }
        }

        /// <summary>Validates joined lobby metadata and releases failed or late admission.</summary>
        private void Entered(LobbyEnter_t value, bool failed)
        {
            var pending = _pendingLobby; _pendingLobby = null;
            if (failed || value.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            { pending?.TrySetException(new InvalidOperationException("Steam lobby admission failed.")); return; }
            var lobby = new CSteamID(value.m_ulSteamIDLobby);
            if (_disposed || pending == null || pending.Task.IsCompleted) { SteamMatchmaking.LeaveLobby(lobby); return; }
            try { var info = Read(value.m_ulSteamIDLobby); CurrentLobby = info.Id; pending.TrySetResult(info); }
            catch (Exception error) { SteamMatchmaking.LeaveLobby(lobby); pending.TrySetException(error); }
        }

        /// <summary>Returns validated public lobby results without trusting discovery as gameplay admission.</summary>
        private void Listed(LobbyMatchList_t value, bool failed)
        {
            var pending = _pendingList; _pendingList = null;
            if (_disposed || pending == null || pending.Task.IsCompleted) return;
            if (failed) { pending.TrySetException(new InvalidOperationException("Steam lobby search failed.")); return; }
            var results = new List<MultiplayerSteamLobby>();
            for (int index = 0; index < Math.Min(50, value.m_nLobbiesMatching); index++)
                try { results.Add(Read(SteamMatchmaking.GetLobbyByIndex(index).m_SteamID)); } catch (InvalidOperationException) { }
            pending.TrySetResult(results.ToArray());
        }

        /// <summary>Releases owned membership, callbacks and pending managed requests before native shutdown.</summary>
        public void Dispose()
        {
            if (_disposed) return; _disposed = true; Leave();
            _pendingLobby?.TrySetCanceled(); _pendingList?.TrySetCanceled();
            _created.Dispose(); _entered.Dispose(); _listed.Dispose(); _invite.Dispose(); InviteRequested = null;
        }
    }
}
