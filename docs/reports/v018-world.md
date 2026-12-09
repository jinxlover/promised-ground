# v0.1.8 track: world (diggers, foxholes, homes on ore, idle labourers)

Items 7, 8, 10, 15, 28 of E:/Dirtside-data/v018-prep/01-verified.md. All done; builds clean. No tests run, game not run.

| Item | Cause | Fix |
|---|---|---|
| 7 hole grows as dug | Ground was cut in 2 m pieces; a foxhole is 2 m, so it was one piece, cut at 100% | Pieces are now at most a quarter of the line (war.json builders.piece 2, piecesLeast 4): a foxhole shows at 25, 50, 75, 100%. Long trenches unchanged (2 m) |
| 8 empty ring on the rim | The digger was in his hole. His ring is drawn at his feet on the floor, over everything, so it showed on the near rim beside the hole | A man down in a trench or foxhole has his ring at the lip round him (CommandsDraw.Halo) |
| 10 foxhole lining | Timber only stood along the straight sides; the hole's ends are half circles | Each end of a run is planked round its half circle (4 planks), unless the trench goes on there. Pieces laid one after another are planked as one run, so short pieces don't get squeezed planks |
| 15 homes on ore | Nothing kept homes off ore; the kit asks CanBuild too | CanBuild: a home, bunkhouse or block whose footprint reaches an ore field is refused, "Not on ore". Improving one already there is allowed |
| 28 labourer knot | Every idle man went to the nearest home or depot, into a 7 x 3 grid before its door; men within 25 m stayed put | Each picks one of the homes and depots within works.idleShare (120 m) beyond the nearest, then his own spot all round it, idleYard 3 m off the walls, in three rows idleGap 2.5 m apart; he walks there unless within 6 m |

New numbers (data + settings.json lines): war.json builders.piece, builders.piecesLeast; works.json idleShare, idleYard, idleGap.
View.cs: not changed.

## After review
- Idle men no longer wander home to home every 3 minutes: each keeps the home or depot he waits by while it stands (Haulage.WaitAt).
- A spot that lands on another building is passed over for the next angle. A man who can't reach his spot within works.idleLeave tries another; after three he waits where he is.
- Homes on ore: the whole footprint (corners and long ends) is now tested against each ore ring, not a small circle in its middle.
- Foxhole planks: pieces of the same straight line are joined however they were laid (from the far end, several men at once, mixed with other lines), so short holes get whole planks.
- End planks: six round each end, each the width that fits halfway up the wall, so they sit close to the round wall instead of sticking into it.

## For the lead, in the game
- Order a lone man (or a squad of one) to Entrench: the hole should open in steps while he digs, and he stands in it; when picked, his ring is round him at the hole's lip.
- Finished foxhole: planks run round both rounded ends; no bare crescents. Look at a long trench's dead ends too (they get the same end planks).
- New war: no home or bunkhouse inside an ore ring. Try placing a home on the blue iron field: "Not on ore".
- Late war with labourers idle: they stand spread round several homes and depots, not one blob.
