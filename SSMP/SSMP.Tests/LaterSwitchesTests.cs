using System.Collections.Generic;
using System.Linq;
using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class LaterSwitchesTests {
    /// <summary>A copy's pending resets (ActivateGameObject resetOnExit) and its objects' on/off, as
    /// EntityFsmActions runs them: a replayed switch, then the state changes it gets in the scene host's samples.</summary>
    private sealed class Copy {
        private readonly List<(string State, string Target, bool To)> _resets = [];
        public readonly Dictionary<string, bool> On = new();

        public void Switch(string state, string target, bool to) {
            foreach (var r in _resets.Where(r => LaterSwitches.RunsFirst(r.State, r.Target, state, target)).ToList()) {
                On[r.Target] = r.To;
                _resets.Remove(r);
            }

            On[target] = to;
            _resets.Add((state, target, !to));
        }

        public void Change(string entered) {
            foreach (var r in _resets.Where(r => r.State != entered).ToList()) {
                On[r.Target] = r.To;
                _resets.Remove(r);
            }
        }
    }

    // the trace run 2026-12-01_122437-sweep-pair2: Wall Slam's switch-on reached the friend's game while it still held
    // the host in Charge (Slam L and Charge Spear missed), and the change to Wall Slam then ran Charge's reset
    [Fact]
    public void Wall_slams_box_stays_on_when_its_switch_comes_before_the_state_change() {
        var copy = new Copy();
        copy.Change("Charge");
        copy.Switch("Charge", "Charge Collider", true);
        copy.Switch("Wall Slam", "Charge Collider", true);
        copy.Change("Wall Slam");
        Assert.True(copy.On["Charge Collider"]);
        copy.Change("Tele Out");
        Assert.False(copy.On["Charge Collider"]);
    }

    // the same state's switch again (a state entered anew) leaves its reset to the state change, as before
    [Fact]
    public void The_same_states_switch_runs_no_reset() {
        Assert.False(LaterSwitches.RunsFirst("Charge", "Charge Collider", "Charge", "Charge Collider"));
    }

    // another object's switch in the next state leaves the first one's reset to the state change
    [Fact]
    public void Another_objects_switch_runs_no_reset() {
        var copy = new Copy();
        copy.Switch("Charge", "Charge Collider", true);
        copy.Switch("Wall Slam", "Roar Collider", true);
        Assert.True(copy.On["Charge Collider"]);
        copy.Change("Wall Slam");
        Assert.False(copy.On["Charge Collider"]);
        Assert.True(copy.On["Roar Collider"]);
    }
}
