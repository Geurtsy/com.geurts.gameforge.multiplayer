# Multiplayer AI usage

| Task | Read |
|---|---|
| Create a small-party cooperative movement example | [Cooperative workflow](Cooperative.md) |
| Configure and host/join without game code | [Integration](Integration.md#help-no-code-setup) |
| Extend FishNet or the bounded protocol | [Runtime/API contract](Integration.md#runtime-and-protocol) |
| Bind game status to the existing God service | [Verified recipe](GameIntegration.md) |
| Review prerequisites and source profiles | [Dependencies](Integration.md#dependencies-and-provenance) |
| Validate/publish this owner | Tools~/Validate-Release.ps1 -CommandmentsSource <selected-validated-source> and AIUsabilityValidation.json |

Start with the selected current Commandments AGENTS.md and its task owners. Do not copy a game-specific rulebook or construct another God registry. The package owns only its module settings and explicit authoring actions. Opening tools never starts networking or updates packages. Native Steam and local transport evidence remain separate. Install/update live consumers only through their separately confirmed Git UPM workflow after publication.

The Multiplayer Editor window updates shared conflict and owner state on its attached refresh schedule. Stable local Commandments readiness is sampled every two seconds and invalidated by Commandments or project changes. Explicit actions recheck current admission before applying. Both template pickers describe their typed configuration and protocol assets.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.multiplayer",
  "packageVersion": "0.7.0",
  "dependencies": {
    "com.geurts.gameforge.god": "0.47.0",
    "com.firstgeargames.fishnet": "4.7.2",
    "com.rlabrecque.steamworks.net": "2025.165.0",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
