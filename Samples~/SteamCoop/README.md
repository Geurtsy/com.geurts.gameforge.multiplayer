# Steam co-op example — 0.2.0

Follow Documentation~/SteamIntegration.md for the exact unmodified FishySteamworks import layout and Steamworks.NET pin. Preserve provenance/licences and use the existing Steam brick's native owner. Never import a second SteamManager.

Create Steam P2P assets, place the Steam Session Controls prefab in retained bootstrap, then Host only after the Steam owner reports READY. Join by host SteamID64 from a distinct account on another device. The same prediction and host authority apply.

Compiling the transport and testing native-off rejection do not establish actual relay latency or account policy. Native acceptance remains separate. Lobby/invites, ticket authentication and migration are not implemented.
