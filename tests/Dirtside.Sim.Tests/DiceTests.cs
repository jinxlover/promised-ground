using Dirtside.Sim;

public class DiceTests
{
    [Fact]
    public void SameSeedSameRolls()
    {
        Dice a = new(7), b = new(7), c = new(8);
        var x = Enumerable.Range(0, 100).Select(_ => a.Next()).ToArray(); var y = Enumerable.Range(0, 100).Select(_ => b.Next()).ToArray();
        Assert.Equal(x, y); Assert.NotEqual(x[0], c.Next());
        Assert.All(Enumerable.Range(0, 10000), _ => Assert.InRange(a.Unit(), 0f, 0.99999999f));
    }
}
