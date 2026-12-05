using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Squads go into bunkers and board trucks by order (owner of this file: the bunkers track). The contracts step left the doors only: nothing here acts yet, so a Move or Attack
// with What = 2 is an ordinary move, and nobody is ever inside.
public sealed partial class BattleSim
{
    /// <summary>Whether this group could go into what stands at X, Z if told now. Uses <see cref="EnterTarget"/>, as the order does.</summary>
    public EnterGuess CanEnter(int group, float x, float z) => new(false, 0, "");

    /// <summary>The one finder of what stands at X, Z to go into, for the cursor and the order alike: our finished bunker with room (its Number), or our cargo truck with seats (its body). False: nothing.</summary>
    private bool EnterTarget(float x, float z, out int building, out int truck) { building = -1; truck = -1; return false; }

    /// <summary>A Move or Attack with What = 2 (from <see cref="GiveHands"/>). False: there is nothing to go into, and it is taken as an ordinary move.</summary>
    private bool Enter(Squad q, in Told o) => false;

    /// <summary>The ghosts of such an order: each man at the place inside he would take (from <see cref="CopyPosts(ReadOnlySpan{Told}, Span{PostGuess})"/>). False: as an ordinary move.</summary>
    private bool EnterPosts(in Told o, Span<PostGuess> into, out int n) { n = 0; return false; }

    /// <summary>A building falls (from <see cref="Wreck"/>): whoever is inside is put out at the door.</summary>
    private void Evict(Structure s) { }
}
