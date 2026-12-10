# v0.3.2 track: ragdoll (G17, dead bugs as live ragdolls)

Plan: E:/Dirtside-data/v032-prep/plan-v032-ragdoll.md. Contract: E:/Dirtside-data/v032-prep/contract.md (section 6.7).
Branch `track/v032-ragdoll` from `5acdd415`. No tests written or run; the game was never run.

## Status
- [ ] Bug rig and mesh fitting (`Anim/BugRagdoll.cs`, `Anim/RagdollRig.cs`)
- [ ] Live world learns bug slots (`Anim/RagdollLive.cs`), curl, rest
- [ ] Crowd: who gets one, start, curl, stills, lost limbs handed to the gore (`Crowd/CrowdLive.cs`)
- [ ] CrowdPart `Where`, `Sunk`, `Landed`, `Slot.Frozen`; GorePart
- [ ] Data note, GAME_BIBLE 8.37, comments

## Notes for the lead
- Nothing in View.cs, WarView.cs or SideView.cs. No rules change, nothing online, nothing saved, no keys, no icons.
