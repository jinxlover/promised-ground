using System.Numerics;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// The balance panel, by the same script, in the real window.
public sealed partial class PlaySmoke
{
    private void Balance()
    {
        IChanging Rules() => (IChanging)C.Live.Sim; var own = BattleData.Load(); Vector2 Number(string label) => Where(label) + new Vector2(504, 4);
        Press("F1"); Do(5, () => Check(_app.Ui.Find("Rifle damage") is null && _app.Ui.Find("Save as...") is not null, "F1 didn't open the balance panel on its first tab")); Picture("balance.png", 20); Click("Weapons");
        Mouse(() => Number("Rifle damage"), 3); Button(0); Do(2, () => _app.Hands.Type("54")); Press("Enter"); Do(5, () => Check(Rules().Data.Rifle.Damage == 54, $"54 was typed for the rifle's damage, the battle has {Rules().Data.Rifle.Damage}"));
        Do(3, () => _app.Hands.Key("F2", true)); Do(3, () => Check(Rules().Data.Rifle.Damage == own.Rifle.Damage, "F2 didn't bring the game's own numbers back")); Do(3, () => _app.Hands.Key("F2", false)); Do(3, () => Check(Rules().Data.Rifle.Damage == 54, "letting go of F2 didn't bring the player's back"));
        Mouse(() => Where("How tough bugs are (%)") + new Vector2(360, 4), 3); Do(3, () => _app.Hands.Button(0, true)); Mouse(() => Where("How tough bugs are (%)") + new Vector2(405, 4), 5); Do(3, () => _app.Hands.Button(0, false)); Do(3, () => Check(Rules().Data.Kinds[0].Health > own.Kinds[0].Health * 1.1f, $"dragging the handle left Blade bugs at {Rules().Data.Kinds[0].Health}"));
        Click("+"); Click("Counts"); Mouse(() => Where("Rifle damage"), 3); Picture("balance-changed.png", 40); Click("Counts"); Click("-"); Click("Copy my changes"); Presets(); Click("Reset all"); Click("Yes, reset all"); Do(3, () => Check(Rules().Data.Rifle.Damage == own.Rifle.Damage, "Reset all left the rifle changed")); Press("F1"); Mouse(() => _app.Ui.Size / 2);
    }
}
