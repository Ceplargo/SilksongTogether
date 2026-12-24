using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

// 0.7.1 sounds B (NOTES 3198): the Crawfather's Chain Attack Start ends by its animation's trigger, sent as FINISHED,
// before its delayed chain break is due; the copy played it, the host's game never does (2026-12-21_163406-sweep-pair4)
public class DelayedEarlyEndTests {
    [Fact]
    public void A_state_that_ends_itself_before_the_delay_never_plays_the_sound() {
        Assert.True(DelayedOneShots.EndsBefore([0.05f], 0.3f)); // the Crawfather's Chain Attack Start
        Assert.True(DelayedOneShots.EndsBefore([1.75f, 0.25f], 10.5f)); // the first end counts
    }

    [Fact]
    public void One_that_ends_later_or_not_by_itself_plays_it() {
        Assert.False(DelayedOneShots.EndsBefore([0.7f], 0.5f)); // the Widow's SlamString 1
        Assert.False(DelayedOneShots.EndsBefore([1.75f], 1.75f)); // due in the frame it ends
        Assert.False(DelayedOneShots.EndsBefore([], 0.5f)); // ends as its actions finish, the sound among them
    }
}
