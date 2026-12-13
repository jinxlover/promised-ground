# v0.3.9 medics (issue 39)

## Who sent the crowd
`Assign` in `Battle/BattleSim.Squads.cs`. Each squad looked only among its own men for somebody already helping. For a wounded man whose squad had one able man or none near, every squad within 30 m sent a helper, and none of them let go when another already had him. Crew rescue (`FootCrews.cs`) and the stretcher duty picked helpers separately on top of that.

## What changed (wars only; battles outside a war keep the old rules)
- **One job list** for all squads and teams (`War/BattleSim.War.Rescue.cs`). A bleeding man is a job for one medic. A heavy wound or a gassed man is a job for two. A taken job stays taken until it is done, dropped, or its taker is down or dead. An open job calls the nearest free medic every 3 seconds, never everybody.
- **Only medics** treat, drag and carry. Any man binds himself after 25 seconds if no medic is on his way and no bug is near.
- **A medic in every rifle squad.** If he dies, the nearest able man takes the kit for good. If he is only away in a bed, a stand-in does it until he is back.
- **Medic team:** four medics, made at the ship, the Muster hall and the Quarters (30 s, 4 iron, 12 food). Own panel, map sign, picture and settings. Left alone it works within 150 m of where it was sent. Right click a wounded man to send it to him.
- **Stretcher:** a real model between two bearers. If one falls, the other drags. A medic alone waits 12 seconds for a second man, then drags.
- **The ship:** with no free hospital bed the wounded are laid beside the ship and heal there in 240 seconds (a hospital takes 120). A Medic team carries there from anywhere, a squad's medic only within 500 m.
- **Crawling:** a downed man crawls up to 8 m to cover, then raises an arm. Bugs may attack him while he crawls.
- **Leg wounds** limp until bound and for 90 seconds after. The bandage mark stays on him.

## Report lines
- `View.cs`: new read-only `BodyView.Downed` (down, whatever he is doing). The places in Play, `RemoteWar.cs` and `BattleMap.cs` that asked for `Act.Wounded` ask for it now. No protocol change.
- `State.cs`: `Body.Leg, Crawl, LimpUntil, CoverX, CoverZ, ActsMedic, RoleWas`.
- `GAME_BIBLE.md` 8.53: the open stretcher, the Medic team, the ship's bay. Written after the stretcher was modelled, not before as the rule asks.
- Numbers are in `data/battle/war.json` `medics`, each with a settings line.
- Art: `assets/places/stretcher.place` (840 / 496 / 136 triangles), `assets/ui/cards/make.medics.png`, and the icon sheet remade with that one picture added.

## Limits
- The new motions (bent drag, bearers, lying flat, limp, kneeling treatment) come with issue 40. Until then the old clips play in their place. The "Medic" icon over a man comes with issue 41.
- Hauling a man out of a Lych's pit is still its own emergency: any man near does it.
- Men inside a bunker are tended by a medic only if he is in there with them. Without one they bind themselves.

**Saves:** older ones load; jobs under way in them are dropped and called again.
**Checked:** Release build, 0 errors, 18 warnings, as on main; the icon check passes; the stretcher and the card were looked at as renders. No tests and no game runs (the one crash check comes at issue 43), so nobody has seen any of this in play.
**Cost:** the job list runs once a second on one thread and allocates nothing. The stretchers are one more model in the places pass, only while one is out.
