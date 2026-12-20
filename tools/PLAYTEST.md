# CupHeads 1.7.0 multiplayer playtest

Use two Steam accounts and two separate game installations. Start with a spare slot on the host. Leave the guest's save unchanged. Capture F9 diagnostics on both machines if a check fails. Note the level, the player who acted, the last visible HP on each screen, and the action that restored play.

Run the following checks with latency-friendly damage enabled on both machines. Repeat the combat checks with the setting disabled on both machines.

| Check | Action | Expected on both screens |
| --- | --- | --- |
| Pairing | Connect mismatched versions, then mismatched damage modes, then matching builds. | The first two attempts explain the mismatch. The third connects without restarting Steam. |
| Guest controls | Enter a shop, open and close both equipment cards, then enter a run-and-gun stage. Switch one player from keyboard to controller. | Each player can move, shoot and parry. Closing a menu leaves neither player stuck. |
| Damage | Stand in a hazard through the invulnerability window. Repeat in an airplane stage and with a shield. | The same player loses the same hearts. An absorbed hit does not cause an extra loss. |
| Boss hits | On protocol 7, have only the guest fire a spread shot against Cagney. Then have both players fire a super across a phase boundary. | Both health bars agree, the phase changes once and hit-stop releases. Compare the boss phase index and timeline damage in both reports. |
| Separate targets | Disconnect after the potato, then rejoin at the carrot. Repeat during the skeleton on Phantom Express. | The guest finishes earlier targets and catches up. A completed target cannot die twice. Check the guest missed-update count. |
| Special attacks | Compare the Baroness miniboss order, frog clap and firefly attacks, pirate peashots, bee black holes and mouse cherry bombs. Retry with different frame caps. | Both players see the same attack sequence. Check the order of hazards as well as the boss sprite. |
| Animation | Pause in a looping attack, resume and trigger a super. Repeat while one player has higher latency. | No permanent slow motion, frozen animations, doubled projectile bursts or repeated phase entrances. |
| Recovery during a phase | Press F6 just before the next phase while both players fire. Repeat on a scaled boss with scaling enabled only on the host. | The guest sees the host's HP maximum, current phase and death-card progress. No extra hit is applied by recovery. |
| Ghost | Let each player die in turn. Drift sideways and parry the ghost near the edge of the screen. | One ghost disappears, control resumes at the revive point and neither player loses an extra heart. |
| Donation | Let the ghost leave the frame and press the revive button repeatedly. Repeat with the partner down to one HP. | The first attempt spends one donated heart. A player on their last heart cannot donate. |
| Donation race | With the host dead, hit the guest from two HP down to one while the request is in flight. | A declined payment leaves the host down. A confirmed payment spends one heart and revives once. |
| Joining | Refresh the lobby roster as the guest finishes connecting. Change the host's slot and move both characters. | Both peers receive the selected slot and movement without reopening the lobby. |
| Slow load | Retry twice while the guest is still loading. Pause as the slower player enters the level. | Both enter the latest attempt. The shared pause persists until its owner resumes. |
| Both down | Lose both final hearts nearly together. Retry immediately three times and have the guest request one retry. | Both see the loss screen and restart with fresh HP. No last-attempt hit, phantom jump, or stuck pause carries over. |
| Knockout | Finish the boss while one player is down. Repeat with a delayed guest connection. | The guest waits for the host's result. A delayed result cannot turn a loss into a win. |
| Recovery | Use F6 during a phase change, then disconnect and reconnect during a fight and on the defeat screen. | A recovery in the current fight does not restart it. Both games converge on the host's scene and result. |
| HUD | Toggle F7 and F10 at 1280x720 and 1920x1080. Play a multi-phase fight, including a skipped phase, and a plane fight. | The timer follows game time, counters survive retries, and the bar follows the level timeline. Text clears the connection tag. |
| Saves | Return to title, end the session and reopen the guest's original save. | Guest slot and progress are intact. Host progress reflects the shared run. |
| Main menu | Open the Germanized badge with the mouse, then Back. Try Credits from the controller. | Both open the same paper card. Back restores the previous selection. A connection notice temporarily hides the badge. |
| Pointer | Hold the left button on a menu label, drag away and release. Scroll over a lobby picker. Move with the D-pad while the mouse stays still. | Dragging away cancels the click. Scrolling changes only the hovered picker. A parked cursor leaves the D-pad selection alone. |
| Input handoff | Start on Xbox, switch to keyboard in a fight and return to the pad. Repeat in the other direction. Plug in a second controller in local play. | The active player keeps control without an extra join. The second controller can join couch co-op. |
| Session totals | Disable the results card on one PC and finish a fight. Delay the other report by more than five seconds. | The visible card receives both reports. A late report replaces “No report” without reopening the panel. |

For performance comparisons, replay the same encounter with the same resolution, frame cap and player count on both builds. Compare frame times and garbage collections during active play and level transitions. Record latency and the F9 diagnostics alongside each run.
