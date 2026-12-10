using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (v032-workers, G02): a standing mine, farm, furnace or works of ours shows its crew on its own row, "Labourers 3 of 5", with - and + beside it: how many labourers it wants
// (0 up to its kind's crew, BuildingNow.CrewMost). The automatic share fills it up to that number; those sent by hand count first. Several of one kind chosen: each is set from its own.
public sealed partial class WarPanels
{
    private string _crewWords = ""; private (int Crew, int Full) _crewOf = (-1, -1);

    partial void CrewRow(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (b.CrewMost <= 0 || b.Side != c.Me || _war is null) return;
        if (_crewOf != (b.Crew, b.CrewFull)) { _crewOf = (b.Crew, b.CrewFull); _crewWords = $"Labourers {b.Crew} of {b.CrewFull}"; }
        ui.Call("building.crew"); ui.Text(_crewWords, b.Crew < b.CrewFull ? Amber : Ui.Bone, 14); ui.SameLine();
        ui.Call("building.crew.less"); if (ui.Button("-", 30, b.CrewFull <= 0 ? "None wanted" : null)) Crew(c, -1);
        ui.SameLine(); ui.Call("building.crew.more"); if (ui.Button("+", 30, b.CrewFull >= b.CrewMost ? "Full crew" : null)) Crew(c, 1);
    }

    /// <summary>Every chosen site one more or one fewer than it wants now.</summary>
    private void Crew(PlayContext c, int by)
    {
        foreach (var n in Chosen(c)) if (_war!.Building(n, out var one) && one.CrewMost > 0 && one.Side == c.Me) c.Battle.Give(new Order(OrderKind.Crew, n, What: Math.Clamp(one.CrewFull + by, 0, one.CrewMost)));
        c.Deeds.Did(by > 0 ? "crew more" : "crew less");
    }
}
