using Dirtside.Play;

/// <summary>When main memory is full the game says so and refuses more, instead of closing (docs/DEMO.md "The last test").</summary>
public sealed class HeadroomTests
{
    [Fact]
    public void Room_left_lets_them_in() => Assert.Null(Headroom.Refuse(1000, 40, 8UL << 30));

    [Fact]
    public void Nearly_full_memory_refuses_in_plain_words()
    {
        var no = Headroom.Refuse(10, Headroom.MostLoad, 8UL << 30);
        Assert.NotNull(no); Assert.Contains("memory", no, StringComparison.OrdinalIgnoreCase); Assert.Contains("90%", no);
    }

    [Fact]
    public void Too_many_for_what_is_free_is_refused() => Assert.NotNull(Headroom.Refuse(1000, 50, 1000 * (ulong)Headroom.PerBody - 1));

    [Fact]
    public void Unknown_memory_never_stands_in_the_way() => Assert.Null(Headroom.Refuse(1000, -1, 0));

    [Fact]
    public void Running_out_anyway_is_told_not_silent()
    {
        var words = Headroom.Words(new AggregateException(new OutOfMemoryException()));
        Assert.Contains("out of memory", words, StringComparison.OrdinalIgnoreCase); Assert.Equal("boom", Headroom.Words(new InvalidOperationException("boom")));
    }

    [Fact]
    public void This_pc_answers() { var (load, free) = Headroom.Now(); Assert.InRange(load, -1, 100); Assert.True(free > 0); }
}
