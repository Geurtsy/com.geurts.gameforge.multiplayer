# Local co-op example — 0.2.0

Use Multiplayer Prayers > Setup > Create local Tugboat assets to generate the playable sample with Unity-authored metadata. Place its Session Controls prefab in retained SCN_BigBang and explicitly Host / Join in Play. Follow Documentation~/GettingStarted.md.

Use 2–8 players including host, WASD / left stick, and a host IP/DNS address with matching UDP port 7770. This is predicted bounded plane movement without collision/combat. Compatibility and initial scene readiness precede spawn. Rejoining is explicit; host departure ends the session.

Test two/eight processes, late join, capacity/profile rejection, immediate owner response, settled authority, leave/rejoin, host loss and cleanup. Repeat with delay variation, loss and reordering and record observations. These results cannot establish Steam routing.
