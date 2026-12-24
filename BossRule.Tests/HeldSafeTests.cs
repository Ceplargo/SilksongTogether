using System.Collections.Generic;
using Xunit;

namespace BossRule.Tests;

/// <summary>
/// (0.7.1 World, NOTES 3236) A player held by another player's cutscene takes no enemy hit while held, and can always be
/// hurt again after: one test for each way a hold ends. The hero is what the game keeps: a set of reasons it is safe,
/// ours one of them.
/// </summary>
public class HeldSafeTests {
    private const string Ours = "ours";
    private readonly HashSet<string> _reasons = new();
    private readonly HeldSafe _safe;

    public HeldSafeTests() => _safe = new HeldSafe(on => {
        if (on) _reasons.Add(Ours);
        else _reasons.Remove(Ours);
    });

    private void Hold(float now = 0f) => _safe.Hold(control: false, now);

    [Fact]
    public void A_held_player_is_safe_from_the_hold_on() {
        Hold();
        Assert.Contains(Ours, _reasons);
        _safe.Frame(control: false, dead: false, now: 1f);
        Assert.Contains(Ours, _reasons);
    }

    // a crest reloads its room and the game clears every reason as a room is left (HeroController.LeavingScene)
    [Fact]
    public void Safe_again_after_the_rooms_own_reload() {
        Hold();
        _reasons.Clear();
        _safe.Frame(control: false, dead: false, now: 1f);
        Assert.Contains(Ours, _reasons);
    }

    // the normal end, and the doer gone or disconnected: this game's cutscene runs on alone and gives control back
    [Fact]
    public void Hurtable_once_control_is_back() {
        Hold();
        _safe.Frame(control: true, dead: false, now: 1f);
        Assert.Empty(_reasons);
    }

    // held again later by something else (a talk, a bench): not this cutscene's hold
    [Fact]
    public void Not_safe_again_when_control_goes_later() {
        Hold();
        _safe.Frame(control: true, dead: false, now: 1f);
        _safe.Frame(control: false, dead: false, now: 2f);
        Assert.Empty(_reasons);
    }

    // the cutscene's release or cancel state, a room left, a disconnect or a quit (CutsceneFollower ends it at each)
    [Fact]
    public void Hurtable_once_ended_though_control_is_not_back() {
        Hold();
        _safe.End();
        Assert.Empty(_reasons);
        _safe.Frame(control: false, dead: false, now: 1f);
        Assert.Empty(_reasons);
    }

    [Fact]
    public void Ended_by_a_death() {
        Hold();
        _safe.Frame(control: false, dead: true, now: 1f);
        Assert.Empty(_reasons);
        _safe.Frame(control: false, dead: false, now: 2f);
        Assert.Empty(_reasons);
    }

    // the doer went and this game's cutscene never ends: not for good
    [Fact]
    public void Ended_by_the_time_limit() {
        Hold(now: 10f);
        _safe.Frame(control: false, dead: false, now: 10f + HeldSafe.LimitS - 1f);
        Assert.Contains(Ours, _reasons);
        _safe.Frame(control: false, dead: false, now: 10f + HeldSafe.LimitS);
        Assert.Empty(_reasons);
    }

    // a hero the follow did not take (dead: RelinquishControl leaves it its input)
    [Fact]
    public void Not_safe_with_control() {
        _safe.Hold(control: true, now: 0f);
        Assert.Empty(_reasons);
    }

    // the game's own reason, or another cutscene's, stays when ours goes, and nothing is taken off that we never put on
    [Fact]
    public void Another_reason_to_be_safe_is_left() {
        _reasons.Add("the game's");
        _safe.End();
        Hold();
        _safe.Frame(control: true, dead: false, now: 1f);
        Assert.Equal(new[] { "the game's" }, _reasons);
    }
}
