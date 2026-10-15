# Multiplayer Prayers Steam Integration — 0.2.0, unreleased

## Help

This optional integration is a separate God lifecycle owner. It depends on both Multiplayer Prayers and the existing Steam brick so God stops its transport lease **before** stopping native Steam. It initializes no native session and pumps no callbacks.

For Steam P2P, install this package explicitly from the same reviewed repository commit using Git subpath Integrations~/Steam. Install its two owning bricks, FishySteamworks and Steamworks.NET through their documented workflows. Enable the integration in God, configure the Steam owner deliberately and wait for READY before Host/Join. Local Tugboat requires no integration package or Steam brick.

When Steam or multiplayer is disabled, the integration synchronously closes FishySteamworks transport sockets/callbacks while the native owner still exists. A closed Steam transport requires a fresh supported native session and re-enabled multiplayer owner before retrying. It does not shut down Steam itself.

The core BindSteamLifetime API accepts only this owner's God context. It is an ownership contract, not account authentication. Lobby membership, tickets, entitlement and permissions remain game-specific work. Real native shutdown/routing acceptance remains unverified until tested on distinct devices/accounts. See the core package's SteamIntegration.md and ValidationResults.json for the cohort and exact evidence.
