using System.Collections.Generic;
using BossRule;
using Xunit;

namespace BossRule.Tests;

public class ZoneStepsTests {
    private readonly ZoneSteps<string> _steps = new();
    private readonly HashSet<string> _holding = new();
    private readonly List<string> _calls = new();

    private string Look(params string[] now) {
        _calls.Clear();
        _steps.Look([.. now], _holding.Contains, z => { _calls.Add("+" + z); _holding.Add(z); },
            z => { _calls.Add("-" + z); _holding.Remove(z); });
        return string.Join(" ", _calls);
    }

    [Fact]
    public void Goes_in_once_and_out_once() {
        Assert.Equal("+music", Look("music"));
        Assert.Equal("", Look("music"));
        Assert.Equal("+dark", Look("music", "dark"));
        Assert.Equal("-music", Look("dark"));
        Assert.Equal("-dark", Look());
        Assert.Equal("", Look());
    }

    [Fact]
    public void Goes_in_again_when_the_zone_forgot_or_refused() {
        Look("lock");
        _holding.Clear();
        Assert.Equal("+lock", Look("lock"));
        _holding.Clear();
        Assert.Equal("-lock", Look());
    }

    [Fact]
    public void A_zone_that_held_the_player_already_is_left_too() {
        _holding.Add("music");
        Assert.Equal("", Look("music"));
        Assert.Equal("-music", Look());
    }
}
