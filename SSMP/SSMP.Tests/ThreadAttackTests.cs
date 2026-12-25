using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.6 enemies B, Task 9) The scene host's Black Thread attack as its copy plays it (NOTES 1089).</summary>
public class ThreadAttackTests {
    [Fact]
    public void The_copy_plays_the_attack_of_the_hosts_name() {
        Assert.Equal(1, ThreadAttack.Pick(["Lunge", "MachineGun Shot"], "MachineGun Shot"));
        Assert.Equal(0, ThreadAttack.Pick(["MachineGun Shot"], "MachineGun Shot"));
    }

    [Fact]
    public void A_copy_without_that_attack_plays_none() {
        Assert.Equal(-1, ThreadAttack.Pick(["Lunge"], "MachineGun Shot"));
        Assert.Equal(-1, ThreadAttack.Pick([], "MachineGun Shot"));
    }

    [Theory]
    [InlineData(-1f, 2f, -2f)]  // the host's attack turned left: the copy's too, at its own size
    [InlineData(1f, -2f, 2f)]
    [InlineData(1f, 2f, 2f)]
    public void The_copys_attack_faces_as_the_hosts(float hostX, float copyX, float want) {
        Assert.Equal(want, ThreadAttack.Facing(hostX, copyX));
    }

    [Theory]
    [InlineData(true, "Pilgrim 01", true)]
    [InlineData(false, "Abyss Mass", true)] // the Summoned Saviour's room has him in it, and one from the pool
    [InlineData(false, "Abyss Mass(Clone)", true)]
    [InlineData(false, "Pilgrim 01", false)]
    public void The_Summoned_Saviour_throws_by_attack_children_too(bool blackThread, string enemy, bool want) =>
        Assert.Equal(want, ThreadAttack.ThrowsByChildren(blackThread, enemy));

    [Fact]
    public void A_copy_not_yet_shown_turns_visibly_threaded_as_the_game_does_or_at_once_when_late() {
        // (Task 9) the scene host's enemy turned visibly threaded: the copy's own wait never ends (NOTES 1095)
        Assert.Equal(ThreadAttack.Shown.Fade, ThreadAttack.ShowOf(false, false));
        Assert.Equal(ThreadAttack.Shown.AtOnce, ThreadAttack.ShowOf(false, true));
    }

    [Fact]
    public void A_copy_already_shown_does_nothing() {
        Assert.Equal(ThreadAttack.Shown.None, ThreadAttack.ShowOf(true, false));
        Assert.Equal(ThreadAttack.Shown.None, ThreadAttack.ShowOf(true, true));
    }

    [Fact]
    public void The_scene_host_follows_its_attack_spawns_and_the_others_put_theirs_back() {
        Assert.Equal(ThreadAttack.SpawnRole.Track, ThreadAttack.RoleOf(true, false, false));
        Assert.Equal(ThreadAttack.SpawnRole.PutBack, ThreadAttack.RoleOf(false, true, true));
    }

    [Fact]
    public void Another_spawn_or_a_hidden_original_has_no_role() {
        Assert.Equal(ThreadAttack.SpawnRole.None, ThreadAttack.RoleOf(false, false, false));
        Assert.Equal(ThreadAttack.SpawnRole.None, ThreadAttack.RoleOf(false, false, true));
        Assert.Equal(ThreadAttack.SpawnRole.None, ThreadAttack.RoleOf(true, false, true));  // the hidden original
        Assert.Equal(ThreadAttack.SpawnRole.None, ThreadAttack.RoleOf(false, true, false)); // the host's own copy
    }

    [Fact]
    public void Only_its_marker_is_a_thread_spawn() {
        Assert.True(ThreadAttack.IsThreadSpawn(253));
        Assert.False(ThreadAttack.IsThreadSpawn(254));  // FlungThrows'
        Assert.False(ThreadAttack.IsThreadSpawn(0));
    }
}
