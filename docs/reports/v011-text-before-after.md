# v0.1.1 text sweep: before and after

Every player-facing string the text sweep changed, grouped by file. `{...}` is filled in by the game (a key, a name, a number).

## src/Dirtside/Play/Tutorial.cs

| Before | After |
|---|---|
| Welcome. This is your ship, your headquarters. If it falls, you lose. Click Next. | This is your ship, your headquarters. If it falls, you lose. Click Next. |
| Look around: move the mouse to the edge of the screen, or press {pan}. Press {K("ship")} to come back to your ship. | Move the view: push the mouse to a screen edge, or press {pan}. {K("ship")}: back to the ship. |
| Push the mouse against any edge of the screen. | Push the mouse to any screen edge. |
| Roll the mouse wheel to zoom in and out. | Roll the mouse wheel to zoom. |
| Roll the wheel a few clicks, either way. | Roll the wheel. |
| These are your soldiers. Click their squad's card at the bottom of the screen to select the whole squad. | These are your soldiers. Click their squad's card at the bottom to select the squad. |
| Now right-click on the ground. They walk there. | Right-click the ground. They walk there. |
| Right-click on the ground, a little away from them. | Right-click the ground, a little away from them. |
| Your base came with the ship: mines on iron and coal | Your starting base: mines on iron and coal |
| Build a hospital: click Hospital, then click on open ground near the ship. A yellow outline is waiting for goods. | Build a hospital: click Hospital, then open ground near the ship. Yellow outline: waiting for goods. |
| Hospital in the build menu, then a click where the outline is green. | Click Hospital, then where the outline is green. |
| Your base has a border round its buildings. New buildings must stand inside it. When you attempt | Your border runs round your buildings. Build inside it. When you attempt |
| The Engineers walk there and build it. Click 16x at the top to make time go faster. | The Engineers build it. Click 16x at the top to speed up time. |
| Wait until the hospital is built. 16x at the top is quicker. | Wait for the hospital. 16x at the top is quicker. |
| Deconstruct is in the Engineers' panel. You don't need it now. Click Next. | Deconstruct is in the Engineers' panel. Click Next. |
| Click Rifle squad. A squad needs idle workers: while it is grey, click Workers. | Click Rifle squad. If it is grey, click Workers first. |
| Workers or belts carry ammunition from the works to the supply depot. Runners carry it on to the ammo crates. Click Next. | Workers or belts take ammunition from the works to the supply depot; runners take it on to ammo crates. Click Next. |
| The numbers along the top are what you have. Click Next. | The top bar shows what you have. Click Next. |
| A squad low on ammunition says so over its men. Supply shows what is short. Click Next. | A squad low on ammunition shows it over its men. Supply shows what is short. Click Next. |
| then click the ground. They fight whatever they meet on the way." | then click the ground. They fight on the way." |
| Stop: press {K("stop")}. They stop where they are. | Stop: press {K("stop")}. |
| Hold: press {K("hold")}. They stay on this spot and fight from it. | Hold: press {K("hold")}. They stay and fight here. |
| Fall back: press {K("back")}. They go away from the bugs, to cover. Hold Shift with an order to do it after the one they have. | Fall back: press {K("back")}. They pull back to cover. Hold Shift to give an order after the current one. |
| Hold the right button and drag. Each soldier shows where he will stand. Let go, and they go there. | Hold the right button and drag to set where each soldier stands. Let go to send them. |
| Click one soldier: only he is selected, and only he takes your orders. Hold Ctrl and press a number: the men selected become a squad of their own. | Click one soldier to order him alone. Ctrl+number makes the selected men a new squad. |
| Until now your squads held their fire. Now they shoot at bugs in range. A bug colony | Your squads now shoot at bugs in range. A bug colony |
| Your goal: destroy the Hive and keep your ship standing. The Hive is inside the red circle on the small map ({K("map")}: the whole map). The tutorial ends here. | Goal: destroy the Hive and keep your ship. The Hive is in the red circle on the small map ({K("map")}: whole map). |
| "Skip this step", 150 | "Skip step", 150 |
| "End the tutorial", 170 | "End tutorial", 170 |

## src/Dirtside.Sim/War/BattleSim.War.Build.cs

| Before | After |
|---|---|
| "An offshore pump must stand at the water's edge" | "Needs the water's edge" |
| "Something of the yard stands there" | "Something is in the way" |
| "There is no ore here" | "No ore here" |
| RallyGone = "Meeting point lost: the building is gone" | RallyGone = "Meeting point lost" |
| $"Meeting point lost: the {KindOf(on).Shown.ToLowerInvariant()} is gone" | $"Meeting point lost: {KindOf(on).Shown.ToLowerInvariant()} gone" |
| "No Engineers left: the ship makes more" | "No Engineers left" |
| "Engineers: more squads on that building won't help. One went to other work" | "Enough Engineers on it: one went to other work" |
| "Every squad has an officer already" | "Every squad has an officer" |

## src/Dirtside.Sim/War/BattleSim.War.Yards.cs

| Before | After |
|---|---|
| "Something of the yard stands there" | "Something is in the way" |
| "A yard is marked out: belts and inserters go on its grid" | "Yard marked out" |

## src/Dirtside.Sim/War/Commander.Base.cs

| Before | After |
|---|---|
| "Out of rockets: no supply depot or repair depot with rockets near" | "Out of rockets, none near" |

## tests/Dirtside.Tests/V011BuildBarTests.cs

| Before | After |
|---|---|
| "There is no ore here" | "No ore here" |

## tests/Dirtside.Sim.Tests/WarBuildTests.cs

| Before | After |
|---|---|
| "No Engineers left: the ship makes more" | "No Engineers left" |

## tests/Dirtside.Sim.Tests/B5DetachTests.cs

| Before | After |
|---|---|
| "He is running: wait until he steadies" | "He is running" |

## src/Dirtside/Play/Commands.cs

| Before | After |
|---|---|
| "He is running: wait until he steadies" | "He is running" |
| "Nobody is selected. Click a soldier or drag a box first" | "Nobody selected" |
| "This building sends nobody out: only the ship and the gun works have a meeting point" | "No meeting point here" |
| "There are no guns left to fire" | "No guns left" |
| "Not following any more" | "Stopped following" |
| $"Nothing is on {k} yet. Select squads, then press Ctrl+{k}" | $"Nothing on {k}. Ctrl+{k} sets it" |
| "These guns do this next, after what is on its way" | "Queued" |
| "On its way. After this the computer commands these guns again" | "On its way" |
| $"{_men.Length} men at most: take whole squads by their cards" | $"{_men.Length} men at most" |

## src/Dirtside.Sim/War/BattleSim.War.Supply.cs

| Before | After |
|---|---|
| "There is no ore here" | "No ore here" |
| "Nothing to make is chosen" | "Nothing to make" |
| "Ore fills this supply depot" | "Full of ore" |

## src/Dirtside.Sim/War/BattleSim.War.Armed.cs

| Before | After |
|---|---|
| "Too near: inside its least range" | "Too near" |
| "Too far: beyond its reach" | "Too far" |
| "Moving: it fires only when stopped" | "Stop to fire" |
| "It carries no smoke rockets" | "No smoke rockets" |
| "Out of rockets: no supply depot or repair depot with rockets near" | "Out of rockets, none near" |
| "Stop first, then set the legs down" | "Stop first" |
| "No more squads fit into this war" | "No room for more squads" |

## src/Dirtside.Sim/War/BattleSim.War.GunTank.cs

| Before | After |
|---|---|
| "Too near: inside its least range" | "Too near" |
| "Too far: beyond its reach" | "Too far" |
| "Moving: it fires only when stopped" | "Stop to fire" |
| "It carries no smoke shells" | "No smoke shells" |
| "No more squads fit into this war" | "No room for more squads" |

## src/Dirtside.Sim/War/BattleSim.War.Plough.cs

| Before | After |
|---|---|
| "No more squads fit into this war" | "No room for more squads" |
| "Bugs near: holding, scoop stowed" | "Bugs near: holding" |

## src/Dirtside.Sim/War/BattleSim.War.Tank.cs

| Before | After |
|---|---|
| "No more squads fit into this war" | "No room for more squads" |
| "Battle tank lost: its crew got out" | "Battle tank crew got out" |

## src/Dirtside.Sim/War/BattleSim.War.cs

| Before | After |
|---|---|
| "No more guns fit into this war" | "No room for more guns" |
| "We have landed. Build, make ammunition, and destroy the Hive." | "Landed. Destroy the Hive." |

## src/Dirtside.Sim/War/BattleSim.War.BreakWorks.cs

| Before | After |
|---|---|
| "A blast broke belts in a yard: Engineers will mend them" | "Belts broken by a blast" |
| "Bugs are carrying goods off our belts" | "Bugs raiding our belts" |

## src/Dirtside.Sim/War/BattleSim.War.DigIn.cs

| Before | After |
|---|---|
| $"No more foxholes: the most there may be is {di.Most}" | $"Most foxholes: {di.Most}" |

## src/Dirtside.Sim/War/BattleSim.War.Fence.cs

| Before | After |
|---|---|
| "A thump post is broken: the fence has a gap. Engineers mend it" | "A thump post is broken" |
| "Each post needs a pole's square on it" | "The rest need a pole near" |

## src/Dirtside.Sim/War/BattleSim.War.Garrison.cs

| Before | After |
|---|---|
| "Only people on foot go in" | "Men on foot only" |
| "Construction Vehicles have no seats" | "No seats" |
| "Sowers have no seats" | "No seats" |
| "It has no seats" | "No seats" |

## src/Dirtside.Sim/War/BattleSim.War.Haul.cs

| Before | After |
|---|---|
| "A truck was lost. Its road is shut for a while." | "A truck was lost" |

## src/Dirtside.Sim/War/BattleSim.War.Sight.cs

| Before | After |
|---|---|
| "A listening post hears digging under the ground here" | "Digging heard underground" |

## src/Dirtside.Sim/War/BattleSim.War.Steady.cs

| Before | After |
|---|---|
| "Every squad has an officer already" | "Every squad has an officer" |

## src/Dirtside.Sim/War/BattleSim.War.Tanks.cs

| Before | After |
|---|---|
| "This vehicle comes in a later part of the build" | "Not in this build" |

## src/Dirtside.Sim/War/BattleSim.War.Kit.cs

| Before | After |
|---|---|
| $"Squad {q.I + 1}: only soldiers' squads take kit" | $"Squad {q.I + 1}: soldiers only" |
| $"Squad {q.I + 1} has no engineer to carry charges" | $"Squad {q.I + 1} has no engineer" |

## src/Dirtside.Sim/War/BattleSim.War.Power.cs

| Before | After |
|---|---|
| "No pole reaches it: put a pole beside it" | "No pole near" |
| "No steam engine joined to it" | "No steam engine" |

## src/Dirtside.Sim/Battle/BattleSim.Detach.cs

| Before | After |
|---|---|
| "He is running: wait until he steadies" | "He is running" |
| "Squads can be split only in a war" | "Only in a war" |

## src/Dirtside.Sim/Battle/BattleSim.Fires.cs

| Before | After |
|---|---|
| "Nobody is left at the guns" | "Nobody at the guns" |
| "Too far for these guns" | "Too far" |

## src/Dirtside.Sim/Battle/BattleSim.Fight.cs

| Before | After |
|---|---|
| "Somebody of ours has died" | "One of ours died" |

## src/Dirtside.Sim/Battle/BattleSim.Steer.cs

| Before | After |
|---|---|
| "Scoop stowed: it works only when let go" | "Scoop stowed" |

## src/Dirtside/Play/WarPanels.cs

| Before | After |
|---|---|
| "Marked to take down: workers come for it. Keep it takes the mark off." | "Marked for Deconstruct" |
| "Deconstruct: not built yet, so it is given up at once and its price comes back." | "Not built yet: full refund" |
| "First: Engineers and trucks see to it before all others." | "First: seen to before all others" |
| "To move this gun: build a new pit where you want it, then Deconstruct this one. The gun goes to the nearest store, and trucks bring it to the new pit." | "To move the gun: build a new pit, then Deconstruct this one" |
| "Fit a squad with kit. It must stand within reach of the hall." | "Fit a squad near the hall with kit" |
| "No squad stands here. Choose one and bring it near the hall." | "No squad near" |
| ui.Text("A squad takes only so many kits (F1: Kit slots), each once. The men keep it: a new man takes a dead man's kit. Veterans can't be made here: they are made in battle.", Ui.Dim, 13); | (removed) |
| "Waiting now (click one to take it back and get its price back):" | "Queue (click to cancel):" |
| "Nothing waits." | "Nothing queued" |
| "Make (several can wait)" | "Make" |
| "Research (one at a time; the first in the queue goes on)" | "Research" |
| "Nothing is being researched." | "Nothing being researched" |
| "Stands still. Choose what it makes:" | "Choose what to make:" |
| " (the ship keeps back what building needs: F1, The ship keeps for building)" | " (kept for building)" |
| {w.TrucksIdle} with nothing to do.    Workers | {w.TrucksIdle} idle.    Workers |
| "Nothing is First. Choose a building and press First." | "Nothing is First" |

## src/Dirtside/Play/WarLabels.cs

| Before | After |
|---|---|
| "No power: put a pole's square over its belt" | "No power: no pole near" |
| "Stuck: the belt ahead is full or stopped" | "Stuck: belt ahead full" |
| "No power: put a pole's square over it" | "No power: no pole near" |

## src/Dirtside/Play/WarMap.cs

| Before | After |
|---|---|
| "Waits for something" | "Supply held up" |
| "A road the trucks have worn" | "Truck road" |
| "The Hive's link reaches here" | "Hive link reach" |
| "Orbit saw the Hive in this circle" | "The Hive is in this circle" |
| "Engineers, and what is being built" | "Engineers and building sites" |
| "The ground shakes: bugs dig below" | "Bugs digging below" |
| "Bugs somebody sees" | "Bugs in sight" |
| $"Dark: nobody has been there" | $"Dark: unexplored" |
| "Click: go there    Right click: send who is chosen there    Wheel, drag: move the map    L or Esc: close" | "Click: go there    Right click: send selected    Wheel, drag: move    L or Esc: close" |
| "A listening post hears digging under the ground here" | "Digging heard underground" |
| "The ground shakes here: bugs are digging below, somewhere near" | "Bugs digging below" |
| "Orbit saw the Hive somewhere in this circle. Send a squad to find it." | "The Hive is somewhere in this circle" |

## src/Dirtside/Play/ResearchTree.cs

| Before | After |
|---|---|
| "Nothing is being researched. Click a card, then Research." | "Nothing being researched" |
| "Click a card to see what it costs, what it needs and what it opens." | "Click a card for details" |
| "Green: known. Amber: can be researched now. Red: something must be known first; researching it puts that first in the queue." | "Green: known. Amber: ready. Red: needs research first." |
| "Drag to move the tree; the wheel zooms." | "Drag: move. Wheel: zoom." |
| "Find: type a name or what you want ("inserter", "rockets"); matching cards stay lit. Enter: the next one. Esc clears it." | "Find: type a name. Enter: next. Esc: clear." |
| "Known." | "Known" |
| ". Waiting: " + head.Why | ". " + head.Why |
| "Can be researched now." | "Ready" |
| "Needs research first." | "Needs research first" |
| "Needs nothing first." | "Needs nothing" |
| "Already waiting" | "Queued" |
| "It is first already" | "First already" |
| "Take it out of the queue" | "Remove from queue" |
| "Putting it first stops what is being researched now; its price is paid back, and it starts again later." | "Stops the current research; its price comes back" |
| "Queue (the first is researched):" | "Queue:" |
| "Nothing waits." | "Nothing queued" |

## src/Dirtside/Play/CommandsDraw.cs

| Before | After |
|---|---|
| "Click where the commander advances towards.  Right click or Esc: towards the Hive, or where orbit saw it" | "Click where the commander advances to.  Right click or Esc: toward the Hive" |
| "Press and drag a line for the smoke, then let go.  Esc or right click: never mind" | "Drag a line for the smoke.  Esc or right click: cancel" |
| "Press and drag a line where the shells should fall, then let go.  Now: short (G: longer)  Esc or right click: never mind" | "Drag a line where the shells fall.  Now: short (G: longer)  Esc or right click: cancel" |
| "Press and drag a line where the shells should fall, then let go.  Now: long (G: until you say stop)  Esc or right click: never mind" | "Drag a line where the shells fall.  Now: long (G: until stopped)  Esc or right click: cancel" |
| "Press and drag a line where the shells should fall, then let go.  They fire until you select them and press H (G: short)  Esc or right click: never mind" | "Drag a line where the shells fall.  Now: until stopped (G: short)  Esc or right click: cancel" |
| "Wider is thinner. Let go to fire.  Right click: never mind" | "Wider is thinner. Let go to fire.  Right click: cancel" |
| "Our own people are in there. Press and hold for one second to fire anyway.  Right click: never mind" | "Our own people are in there. Hold one second to fire anyway.  Right click: cancel" |
| "Click where they fire, or drag a line.  Esc: never mind" | "Click where they fire, or drag a line.  Esc: cancel" |
| "Click or drag where they attack. On a bug: that one.  Esc: never mind" | "Click or drag where they attack.  Esc: cancel" |
| "Click the other end of the patrol.  Esc: never mind" | "Click the other end of the patrol.  Esc: cancel" |
| "Click where they should go, or drag a line.  Esc: never mind" | "Click where they go, or drag a line.  Esc: cancel" |
| "Let go: they go in.  Drag: the line they stand on.  Left click: never mind" | "Let go: they go in.  Drag: the line they stand on.  Left click: cancel" |
| "Let go: they do it.  Left click: never mind" | "Let go: they do it.  Left click: cancel" |
| "Drag the way they should look, then let go" | "Drag the way they face, then let go" |
| "Drag: the line they stand on. Let go: they go. Left click: never mind" | "Drag: the line they stand on. Let go: they go. Left click: cancel" |
| "Workers: Build for trench lines and banks they dig, Deconstruct to take things down" | "Workers: Build, Deconstruct" |
| "Click to select them.  Ctrl+click: all of that kind on screen.  Double click: follow" | "Click: select.  Ctrl+click: all of that kind.  Double click: follow" |
| $"Click a soldier or drag a box to take command.  {KeyMap.Shown(_map["artillery"])}: draw artillery on the ground" | $"Click or drag a box to select.  {KeyMap.Shown(_map["artillery"])}: artillery" |
| "These guns wait for you.  Draw where the shells fall, or right click for a short one" | "Guns ready.  Draw where the shells fall, or right click for a short one" |

## src/Dirtside/Play/CommandsOrders.cs

| Before | After |
|---|---|
| "Nobody is selected. Click a soldier or drag a box first" | "Nobody selected" |
| "Hold fire: off. They shoot at any bug in range" | "Hold fire: off" |
| $"Hold fire: on. They shoot only when attacked. {KeyMap.Shown(c.Map["holdfire"])} again: off" | $"Hold fire: on. {KeyMap.Shown(c.Map["holdfire"])} again: off" |
| "No Engineers are idle" | "No idle Engineers" |
| "No squad is idle" | "No idle squad" |
| "Only one kind is selected" | "One kind selected" |
| "Never mind" | "Cancelled" |
| "Double right-click: they go regardless of danger" | "Double right-click: they go whatever the danger" |
| "Next, after what they do now" | "Queued" |

## src/Dirtside/Play/CommandPanel.cs

| Before | After |
|---|---|
| "Hold fire: they fire only when told" | "Hold fire" |

## src/Dirtside/Play/CommandsAide.cs

| Before | After |
|---|---|
| "Nobody is selected. Click a soldier or drag a box first" | "Nobody selected" |
| "The computer commands them again" | "Back to the computer" |
| "The commander. Select squads first to hand them over" | "Select squads for the commander" |
| "Hand them to the commander: Advance or Defend. Ctrl+U again: Advance" | "Commander: Advance or Defend. Ctrl+U again: Advance" |
| "Hand them to the commander: Advance or Defend. Ctrl+U again: Defend" | "Commander: Advance or Defend. Ctrl+U again: Defend" |
| "Guns stay yours: the commander takes squads, Engineers and Sowers" | "Guns stay yours" |
| "The commander has them: Advance. A quarter stay to hold the base line; the rest dig in and creep forward a line at a time. Any order takes a squad back" | "Commander: Advance. Any order takes a squad back" |
| "The commander has them: Defend. At the base it digs a base line all round, in depth; elsewhere it holds its lines. Any order takes a squad back" | "Commander: Defend. Any order takes a squad back" |
| "They are all yours again" | "All yours again" |
| "Advance: dig in, then a new line further on, again and again. Defend: hold and strengthen. It never builds anything with a price and never makes troops." | "Advance: dig in and push on. Defend: hold." |

## src/Dirtside/Play/CommandsIntent.cs

| Before | After |
|---|---|
| "Meeting point: new people go to that building" | "Meeting point set" |
| "Meeting point set: new people go there" | "Meeting point set" |
| "Not all fit: the rest take cover around it" | "Not all fit" |
| "They drive to the repair depot to be mended" | "Off to the repair depot" |
| "Only rifle squads and Engineers join; guns, Sowers and Construction Vehicles don't" | "Only rifle squads and Engineers join" |
| "Select two or more squads of one kind to join them" | "Select two or more squads of one kind" |
| "Only squads of one kind join: rifles with rifles, Engineers with Engineers" | "Only squads of one kind join" |
| $"{squads} squads fight as one now. {KeyMap.Shown(_map["part"])}: split them again" | $"{squads} squads merged. {KeyMap.Shown(_map["part"])}: split" |
| "Nothing in hand is joined" | "No merged squad selected" |
| $"{why}. {KeyMap.Shown(_map["join"])} joins squads of one kind" | why |
| "Split: each squad stands on its own again" | "Split" |
