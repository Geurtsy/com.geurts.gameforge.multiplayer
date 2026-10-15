# Steam co-op test recipe

Version 0.1.0. Human implementation/acceptance recipe; native integration is pending.

After a compatible adapter exists, deliberately configure the existing Steam native owner and FishySteamworks peer-to-peer transport. Use distinct accounts on separate devices. One host executable runs both server and local client. Join remote clients using the supported authenticated session flow; a raw Steam ID alone is not gameplay authorization.

Record real devices, roles, dependency commits, AppID context, backend, network conditions, relay observations, performance and cleanup. Keep credentials and tickets out of diagnostics. Compare against local Tugboat evidence without claiming equivalence. Follow Documentation~/SteamIntegration.md.
