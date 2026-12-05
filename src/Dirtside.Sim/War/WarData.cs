namespace Dirtside.Sim.Battle;

/// <summary>The numbers of the war (data/battle/war.json, hive.json). They are part of the battle's numbers, so F1, the recording and live changes work for them too.</summary>
public sealed partial class BattleData
{
    public required BuildingData[] Buildings; public required RecipeData[] Recipes; public required MakeData[] Makes; public required SupplyData Supply; public required BuilderData Builders; public required StartData Start; public required SteadyData Steady; public required MarchData March; public required SightData Sight; public required HiveData Hive; public required ArmedData Armed;

    /// <param name="Holds">The most of each kind of goods in its store.</param>
    /// <param name="Reach">Depot, ship: how far it serves squads. Mine: how near the ore must be. Gun: how near a store must be. Tower: its link.</param>
    /// <param name="Rate">Mine, farm: pieces a minute with a full crew.</param>
    /// <param name="Crew">Workers it needs (a gun: its own crew, who come with it).</param>
    /// <param name="Seconds">Building time with one team of Engineers at work. A bank: for each metre. A trench line: for each metre too; its price is for each LineStep metres.</param>
    /// <param name="Gap">Metres to the next building of the same kind (mines: 25). 0: none.</param>
    public sealed record BuildingData(string Name, string Shown, string Side, Purpose Does, string Means, float HalfWide, float HalfDeep, float Height, float Health, float Armour, float Seconds, int Crew, int Holds, float Reach, float Rate,
        int Iron, int Copper, int Nitre, int Food, int Howitzer, int Mortar, bool CanBuild, string? Needs, float Gap = 0)
    { public Cost Cost => new(Iron, Copper, Nitre, Food, Howitzer, Mortar); public Side Whose => Side == "bugs" ? Sim.Side.Bugs : Sim.Side.Humans; }

    /// <param name="Raises">Not goods but a vehicle with its crew: "gun_truck". Then Makes is none.</param>
    public sealed record RecipeData(string Name, string Shown, string At, Good Makes, int Many, float Seconds, int Iron, int Copper, int Nitre, string? Raises = null) { public Cost Cost => new(Iron, Copper, Nitre, 0); }

    /// <summary>The gun truck: a truck with a machine gun and a crew, made at the gun works.</summary>
    /// <param name="Most">The most at once. Each is also one of the 80 trucks and one of the 128 squads.</param>
    /// <param name="Crew">People on it: the sergeant, the gunner, a loader.</param>
    /// <param name="Health">Its health (an ordinary truck's is in bodies.json).</param>
    /// <param name="CrateEvery">Seconds between two crates it takes from a store in reach.</param>
    public sealed record ArmedData(int Most, int Crew, float Health, float CrateEvery);

    /// <summary>What a headquarters makes. A research entry unlocks what "needs" its name, or raises one number by a share.</summary>
    /// <param name="Needs">Research that must be known before it can be ordered.</param>
    /// <param name="Raises">Research only: the number it raises ("supply.truckCarries", "mines.rate"), by the share By (0.5: half as much again).</param>
    public sealed record MakeData(string Name, string Shown, string At, Made Made, string Means, float Seconds, int Iron, int Copper, int Nitre, int Food, string? Needs = null, string? Raises = null, float By = 0) { public Cost Cost => new(Iron, Copper, Nitre, Food); }

    /// <param name="Fetch">How far a squad's runner goes for a crate.</param>
    /// <param name="LowDepot">Share of its room a depot keeps filled unless told otherwise.</param>
    /// <param name="TruckCarries">Pieces of one kind of goods in one truck. The research "bigger trucks" raises this number.</param>
    /// <param name="TruckLoading">Seconds to load or unload one piece.</param>
    /// <param name="CutFor">Seconds a line counts as cut after a truck was lost on it; no truck drives it meanwhile.</param>
    /// <param name="Least">The smallest load worth a drive.</param>
    /// <param name="DigRich">Ore left in a field at which a mine digs at its rate; richer faster (up to DigMost times), poorer slower (down to a quarter).</param>
    /// <param name="CratesPerMinute">Crates of rounds a squad uses in a minute of fighting: only for the minutes a depot shows.</param>
    /// <param name="ScorchEvery">Seconds of work after which a mine or works burns a little more of its ground.</param>
    /// <param name="ShipKeeps">Of each ore and food, what the headquarters keeps for building and people: works are brought only what lies above it.</param>
    public sealed record SupplyData(float Fetch, float LowDepot, int TruckCarries, float TruckLoading, int BombsPerShell, int RocketsPerCrate, int RoundsPerCrate, float CutFor, int Least, float DigRich, float DigMost, float CratesPerMinute, float ScorchEvery, int ShipKeeps = 100);

    /// <param name="Near">Metres from the wall at which Engineers work.</param>
    /// <param name="Mend">Health a second that one team mends, for MendIron iron every 10 seconds.</param>
    /// <param name="DigAfter">Seconds a squad stands before its engineer begins to heap banks.</param>
    /// <param name="DeadLie">Seconds the dead lie before they are gone, if nobody fetches them.</param>
    /// <param name="AfterThree">What each team of Engineers beyond three on one building adds, as a share of a team.</param>
    /// <param name="SmallArms">Share of a rifle's or machine gun's damage that counts against a building (before its armour).</param>
    /// <param name="Kit">Banks one squad engineer heaps in one place before his kit is empty; it is full again when the squad has moved on.</param>
    /// <param name="SquadEngineer">What a squad's own engineer builds, as a share of a team of Engineers (his squad digs with him).</param>
    /// <param name="LineStep">Metres of a bank or trench line that one price pays for.</param>
    /// <param name="Longest">The longest bank or trench line one order draws.</param>
    /// <param name="DugStrike">Share of a bug's blow that reaches a man standing in a dug trench line (it must reach down to him).</param>
    /// <param name="DugBlast">Share of a blast's splinters that reach a man in a dug trench line, unless it falls right beside him.</param>
    public sealed record BuilderData(float Near, float Busy, float Mend, int MendIron, float TakenDown, float Steep, float DigAfter, float BankSeconds, float BankHeight, float BankRadius, float RefillReach, float DeadLie,
        float AfterThree = 0.35f, float SmallArms = 0.25f, int Kit = 8, float SquadEngineer = 0.5f, float LineStep = 10, float Longest = 300, float DugStrike = 0.6f, float DugBlast = 0.15f);

    public sealed record StartData(int Iron, int Copper, int Nitre, int Food, int Rounds, int Shells, int Engineers, int Workers, int Trucks, int Mortars, int Howitzers, int PatchNear, int PatchFar);

    /// <param name="Far">Times the ordinary range at which green soldiers open fire; Near: the same for veterans.</param>
    /// <param name="Aim">How much better veterans hit: this share less spread.</param>
    /// <param name="Officer">How much of that an officer gives to green ones near him.</param>
    /// <param name="Kills">Bugs a squad has to bring down before it counts as fully seasoned.</param>
    /// <param name="Landed">Officers who land with the ship, each with a squad of his own.</param>
    /// <param name="Flee">Metres broken men run, away from the bugs they know of.</param>
    /// <param name="Loose">Metres between men in the loose formation. Tight, Wide: the least and most between men on a line drawn with the mouse.</param>
    /// <param name="Ring">Least radius of a ring. Eye: how high the gunner of a gun truck looks and shoots from, over the ground.</param>
    public sealed record SteadyData(float Far, float Near, float Aim, float Officer, float OfficerReach, int Kills, int Landed = 2, float Flee = 150, float Loose = 7, float Tight = 1.5f, float Wide = 8, float Ring = 4, float Eye = 2.6f);

    /// <summary>Metres. Far, Building: how far people and buildings see the land. Bugs: how far both see bugs. Landed: what is known round the ship at the start.</summary>
    public sealed record SightData(float Far, float Building, float Bugs, float Landed);

    /// <param name="RideFrom">Squads told to move at least this far are fetched by a truck.</param>
    /// <param name="RideReach">If an empty one is this near.</param>
    /// <param name="Boarding">Seconds a truck waits for those who aren't in yet.</param>
    /// <param name="GetOut">They get out this far before the place.</param>
    /// <param name="RoadFaster">How much faster trucks are on a worn road.</param>
    /// <param name="Wading">How much of everybody's speed deep water takes.</param>
    public sealed record MarchData(float RideFrom, float RideReach, float Boarding, float GetOut, float RoadFaster, float Wading);

    /// <param name="Most">The most bugs alive at once.</param>
    /// <param name="Wake">Seconds from the first wound until the whole hive is awake.</param>
    /// <param name="Keep">Share of the fighters that stays at home.</param>
    /// <param name="Most1">The most nests in one attack.</param>
    /// <param name="Between">Seconds between attacks at boldness 0.5.</param>
    /// <param name="GiveUp">Losses at which an attack is called back.</param>
    /// <param name="Returns">Share of a body's price that comes back when it is carried home.</param>
    /// <param name="Link">How far the Hive's own link reaches.</param>
    /// <param name="Grace">Minutes of calm at the start: its carriers and new places keep Spare metres from our buildings.</param>
    /// <param name="Home">Bugs the Hive's own place feeds; Place: bugs a new place feeds.</param>
    /// <param name="Spread">Seconds between two new places, at least. Reach: how far from its places it goes to raise one. Full: share of room taken before it spreads.</param>
    /// <param name="Dig">Seconds a worker digs or picks to fill a basket; Basket: pieces in one. Fetch: how far from a burrow carriers go for the dead.</param>
    /// <param name="Guard">Metres round a place in which our people are attacked. Hear: round a hurt building of theirs, they find who did it.</param>
    /// <param name="Gather">Metres from its aim at which an attack gathers. Long: seconds an attack may last. Strong: fighters it must have before it goes for the ship. Scout: seconds between scouting parties.</param>
    /// <param name="Guess">Metres: the circle in which orbit saw the Hive at the landing, shown on the map until the Hive is found. 0: none.</param>
    /// <param name="Change">How fast it changes: the share of new nests that take the shell that did best against what killed most of them. 0: never.</param>
    public sealed record HiveData(int Most, int Iron, int Copper, int Nitre, int Food, int Pits, int Gardens, int Burrows, float Wake, float Think, float Keep, float Boldness, int Most1, float Between, float GiveUp, float Far, float Unknown,
        float Returns, float Link, float LinkPsybug, float Waver, float Spread, float Workers,
        float Grace = 60, float Spare = 800, int Home = 4000, int Place = 1500, float Reach = 6000, float Full = 0.9f, float Dig = 8, int Basket = 5, float Fetch = 400,
        float Guard = 1200, float Hear = 1000, float Gather = 800, float Long = 1200, int Strong = 4000, float Scout = 600, float Change = 0.5f, float Guess = 2500);
}
