# Getting started

Package version: 0.1.0. Scope: offline preparation, not playable multiplayer.

## Help

1. Open **Multiplayer Prayers** from God's installed brick menu or **Tools > Geurts Game Forge**. This does not start a service, load native Steam or fetch dependencies.
2. In **Configuration**, edit total players, timing and provisional review budgets. Maximum players includes the host's local client. Snapshot frequency is separate from simulation frequency.
3. Choose **Save preparation defaults**. God's owning store writes only `ProjectSettings/GeurtsGameForge/com.geurts.gameforge.multiplayerprayers.json`, retaining the enabled preference. Play, compilation, imports or build activity block saves through God's Editor operation guard. A stale saved revision blocks replacement.
4. In **Budget review**, enter an estimated payload rate to each remote client. Review tick/snapshot intervals, planned interpolation delay and equal-recipient upload fan-out. Header/retry/burst costs remain additional; this is not a measured pass.
5. God reads the defaults on its next start and publishes `MultiplayerPreparationService`. Disabling this brick withdraws the capability and invalidates retained service references. Re-enabling starts a fresh service.

Do not create an independent manager to use this preparation service. Resolve its concrete package-owned API with the existing God's registry `TryGet<MultiplayerPreparationService>`. `CopyConfiguration` returns a caller-owned copy, `Review` evaluates a payload estimate, and disposal makes further use fail explicitly. Normal preparation needs no C#.

`LatencyWindow` is an extension utility for the future networking adapter. Feed only real measured RTT samples through `Record`, call `Read` on demand and `Clear` when the connection/session changes. It is main-thread owned and not thread safe. It sends no pings, subscribes to no transport and cannot establish packet loss or gameplay authority. Unknown samples remain unknown.

## Settings failures

The supported configuration schema is 1. Wrong types, invalid values, malformed envelopes, wrong identities and unsupported schemas are rejected through God's settings validation. No automatic migration or reset occurs. Preserve the original file and follow God's documented manual repair/reset workflow. Unrecognized saved fields must be retained safely by God's store or the save remains blocked; the draft is not permission to discard newer data.

Closing a window retains its draft across that window's script reload; saving is explicit. An independent standalone window and God-embedded view use separate drafts. Reload prompts before discarding a loaded draft. A failed reload preserves the existing view.

God's build export owns project defaults; player overrides belong below `Application.persistentDataPath/GeurtsGameForge`. These settings are module configuration, never gameplay saves or Steam Cloud payloads.
