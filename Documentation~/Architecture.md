# Package architecture

Package version: 0.1.0. Commandments source: 0.62.0 at `2d7e3ff8038da1398532786f0f53206b1345d5c1`, read from the clean `C:/Dev/SRCmd` checkout and checked against remote main on 15 October 2026.

## Existing brick review

The current catalogue contains twelve published owners. God supplies brick discovery, lifecycle, capability ownership, per-brick settings, platform/network/scene contracts and the canonical Editor theme. Steam owns native activation, callback pumping, shutdown and platform identity. Scene Loading owns retained bootstrap and content transitions; its neutral network coordinator contract is not an installed networking implementation. Diagnostics owns optional capture and developer presentation. Save and Load owns local gameplay persistence; Settings owns preferences. Audio, Object Pooling and User Interface retain their existing specialized APIs. Angels owns project tools; BigBang owns initial installation; the old Commandments package is a passive compatibility adapter.

The concrete preparation templates inspected were Save and Load's `SaveLoadBrick`, Steam's configuration/window/authoring, and God's actual runtime and Editor contracts. Exact catalogue source references are recorded in `SourceReview.json`. No existing owner is modified by this candidate. The assigned Unity folder was empty during inspection; this short source root avoids putting package authoring files into a consumer project or pretending a Unity project was available there.

## Layout and ownership

| Path | Responsibility |
|---|---|
| `Runtime/` | Attributed brick, strict serializable configuration, preparation service, budget calculation, bounded RTT utility and stripping declarations. |
| `Editor/` | Editor-only menu/God embedding, shared Forge theme, real Odin configuration inspector, inline findings and guarded explicit saves. |
| `Tests/Editor/` | Behavioral configuration, preservation, lifecycle and telemetry checks. |
| `Documentation~/` | This package's usage, integration plan and evidence boundaries. |
| `Samples~/` | Explicitly imported human local/Steam test recipes; no sample network implementation is claimed. |
| `Tools~/` | Source validation and isolated-fixture/player verification tooling, excluded from normal Unity imports. |

`MultiplayerPrayersBrick` implements God's `IBrick` and `IBrickSettingsValidation`, has a parameterless constructor, `[Brick]` and `[Preserve]`, exact package/version constants and `link.xml`. God is its only required Forge brick. `Start` reads validated defaults and publishes one offline service; `Stop` invalidates it. Startup writes no settings and creates no objects, callbacks or sockets.

The Editor assembly alone references God's Editor API. The standalone opener carries `BrickEditorMenu` and uses `ForgeEditorTheme.OpenWindow`; the view uses `ApplyToolkit`, `ForgeAuthoringSection` and `ForgeThemedEditor`. Configuration findings remain visible in the always-visible summary even while another tab is selected. There are no package management controls or automatic online checks.

## Networking implementation sequence

1. Establish reproducible external versions and compile the actual FishNet/FishySteamworks/Steamworks.NET cohort. Inspected upstream tags and their package metadata differ: FishNet tag **4.7.3** declares **4.7.2**, and FishySteamworks tag **4.1.1** declares **4.1.0**. Record both identities, not an invented matching version. These are inspected candidates, not a certified compatibility profile.
2. Add the FishNet adapter under this owning networking package, using supported public APIs. It must retain bootstrap scene ownership and disable the vendor's automatic persistence before initialization. No alternative networking stack or independent lifecycle initializer is introduced.
3. Provide explicit no-code Host, Join, Leave and observed-session controls using the same public service path. Keep unconfigured local development available with Tugboat. Joining or starting a host must be deliberate.
4. Integrate Steam through God's neutral platform status and one existing native owner. Concrete cooperation with an optional peer belongs in a separate integration owner; no Steam SDK types enter God or unrelated bricks.
5. Add game-owned replication/prediction examples with host validation, interest management, compact serializers and bounded workloads. Player movement, combat semantics and join permissions require the actual consuming game's design.
6. Adapt God's existing network/scene contracts only when their complete authority, readiness, disconnect and cleanup behavior is implemented. An offline preparation service must never advertise an active `IForgeNetworkContext` or scene coordinator.

Host migration, replacement-session reconnection, dedicated servers, lobby/invite UI and gameplay rollback are not implicit capabilities of the first client-host milestone. Departed-host handling must have an explicit outcome before release.
