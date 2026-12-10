using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.3 contract (wave 0), E:/Dirtside-data/v033-prep/contract.md. Owned by the contract: the household panel's hooks a track fills in its own file (a partial method has one body).
// Until a track fills its hook the call is dropped by the compiler, so the panel works exactly as in v0.3.2.
public sealed partial class Commands
{
    /// <summary>v033-pit (H06): the household panel's "Lie in wait": arm the click on the ground (BugHands' Pit hand) for the chosen households.</summary>
    partial void PitArm(PlayContext c);
    /// <summary>v033-pit: "Lie in wait" lit while its click is armed.</summary>
    partial void PitLit(string name, ref bool lit);
    /// <summary>v033-pit: under the household's buttons, after its Medbugs: its Lychs (NestNow.Lychs, LychsBelow) and what one more costs (IBugWar.LychCost), red where short.</summary>
    partial void LychLine(PlayContext c, IUi ui, IBugWar b, IWar w);
}
