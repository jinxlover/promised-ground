using System.Numerics;
using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>Build 4, item 13 (track gaps): the hide key (F10) can be rebound. Code checks only.</summary>
public class B4GapsUiTests
{
    /// <summary>A map with hide on F8: the map says F8, Bare hides on F8 and brings back on F8, and F10 does nothing. A function key pressed is seen though it types nothing.</summary>
    [Fact]
    public void HideFollowsItsKey()
    {
        var map = new KeyMap(false, new Dictionary<string, string> { ["hide"] = "F8" }); Assert.Equal("F8", map["hide"]);
        var bare = new Bare { Seconds = 2 }; var input = new PlayInput { Dt = 0.05f };
        input.Pressed.Add("F10"); bare.Step(input, false, false, map["hide"]); Assert.False(bare.On);
        input.Pressed.Clear(); input.Pressed.Add("F8"); bare.Step(input, false, false, map["hide"]); Assert.True(bare.On);
        input.Pressed.Clear(); input.Pressed.Add("F8"); bare.Step(input, false, false, map["hide"]); Assert.False(bare.On);
        Assert.Equal("F8", KeysPage.FunctionKey(["LeftShift", "F8"])); Assert.Null(KeysPage.FunctionKey(["A"]));
    }

    /// <summary>The game's own keys are refused for every deed (Esc, Space, F9, F11, F12, W in the WASD layout), and hiding takes only a function key; F8 is fine.</summary>
    [Fact]
    public void TheGamesOwnKeysAreRefused()
    {
        foreach (var k in (string[])["Escape", "Space", "F9", "F11", "F12"]) { Assert.NotNull(KeysPage.Refused("hide", k, false)); Assert.NotNull(KeysPage.Refused("attack", k, false)); }
        Assert.NotNull(KeysPage.Refused("attack", "W", true)); Assert.Null(KeysPage.Refused("attack", "W", false));
        Assert.NotNull(KeysPage.Refused("hide", "N", false)); Assert.Null(KeysPage.Refused("hide", "F8", false)); Assert.Null(KeysPage.Refused("hide", "F10", true));
        var map = new KeyMap(false); Assert.NotNull(KeysPage.SwapRefused(map, "attack", "F10")); Assert.Null(KeysPage.SwapRefused(map, "attack", "F8")); Assert.Null(KeysPage.SwapRefused(map, "hide", "F8")); // a swap never hands hiding a letter
    }
}
