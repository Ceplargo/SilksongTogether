using System.Linq;
using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

/// <summary>
/// (coop, 0.7.1 looks) A copy takes the hit sparks and death burst its own FSM's "Set Memory Version" gives it, only where
/// that state gets that far: in a map zone the state's test turns away, nothing. The actions are the Coral Conch
/// Driller's, in order (Memory_Coral_Tower and Coral_38's room dumps).
/// </summary>
public class MemoryEffectsTests {
    private static readonly string[] Driller = ["In Memory = False", "zone test", "sparks", "burst", "In Memory = True"];

    private static string[] Reached(string state, bool inMemory) => MemoryEffects.Reached(state, Driller,
        action => action == "zone test" && MemoryEffects.Leaves(inMemory, null, "FINISHED")).ToArray();

    [Fact]
    public void In_a_memory_the_state_gives_both() {
        var reached = Reached("Set Memory Version", true);
        Assert.Contains("sparks", reached);
        Assert.Contains("burst", reached);
    }

    [Fact]
    public void Elsewhere_the_state_leaves_before_them() =>
        Assert.Equal(["In Memory = False"], Reached("Set Memory Version", false));

    [Fact]
    public void No_other_state_gives_any() => Assert.Empty(Reached("Init", true));

    [Theory]
    [InlineData(true, null, "FINISHED", false)]
    [InlineData(false, null, "FINISHED", true)]
    [InlineData(true, "MEMORY", null, true)] // a state that leaves for its memory version instead
    [InlineData(false, "MEMORY", null, false)]
    [InlineData(false, null, "", false)]
    public void The_test_leaves_by_the_event_it_sends(bool holds, string? ifTrue, string? ifFalse, bool leaves) =>
        Assert.Equal(leaves, MemoryEffects.Leaves(holds, ifTrue, ifFalse));
}
