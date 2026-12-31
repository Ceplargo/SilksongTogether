using SSMP.Game.Client.Entity;
using Xunit;

public class NativeStartupTests {
    [Theory]
    [InlineData("ShellwoodHive", true)]
    [InlineData("MossBoneCocoon", false)]
    [InlineData("Brushflit", false)]
    [InlineData("GrassBall", false)]
    public void Only_a_hive_keeps_its_native_startup_running(string type, bool expected) =>
        Assert.Equal(expected, NativeStartup.KeepsHiveRunning(System.Enum.Parse<EntityType>(type)));

    [Theory]
    [InlineData("PilgrimHulk", true, true)]   // Chapel_Wanderer's Wave 2 Pilgrim 02
    [InlineData("PilgrimHulk", false, false)] // a pilgrim outside any arena
    [InlineData("ShellwoodHive", false, true)]
    [InlineData("MossBoneCocoon", false, false)]
    [InlineData("GarmondAndZaza", false, true)] // Library_09's Garmond, whose return his Garmond Scene sets up at once
    [InlineData("LostGarmond", false, false)]   // his black-threaded fight (Coral_33), a bosses.json fight
    // (0.6 enemies A) Wisp_08's lanterns: switched off and on, the rope's hinge joints dropped the lamp about 7 units
    [InlineData("WispFlameLantern", false, true)]
    public void A_hive_and_an_arena_wave_enemy_keep_their_startup_running(string type, bool inBattleWave, bool expected) =>
        Assert.Equal(expected, NativeStartup.KeepsRunning(System.Enum.Parse<EntityType>(type), inBattleWave));

    [Theory]
    [InlineData(true, true)]   // Hang_04_boss's Wave 4 Song Handmaiden, its room part loaded after the role was known
    [InlineData(false, false)] // a late-loaded enemy that is not held running: its own update switches its original off
    public void A_late_loaded_wave_enemy_in_a_scene_client_learns_its_scene_host(bool keepsRunning, bool expected) =>
        Assert.Equal(expected, NativeStartup.LateClientKnowsHost(keepsRunning));

    [Theory]
    [InlineData(8u, 8u)] // Hang_04 after its scene host changed (run 2026-12-11_205000-enemies: scene epoch 8)
    [InlineData(2u, 2u)] // the row's own epoch there when the friend's hits were dropped ("epoch 0 against 2")
    [InlineData(0u, 0u)] // a room whose scene host never changed
    public void A_late_loaded_copy_in_a_scene_client_starts_at_the_rooms_scene_host_epoch(uint scene, uint expected) =>
        Assert.Equal(expected, NativeStartup.LateClientEpoch(scene));

    [Theory]
    [InlineData(true, true, true)]    // Hang_04's Wave 4 Song Handmaiden's copy, hung from its own Rest Pivot by its Init
    [InlineData(false, true, false)]  // Hang_14's Song Handmaiden, in no wave: its Init hangs it in the game too
    [InlineData(true, false, false)]  // a wave enemy whose Init leaves it where it was, or moves it elsewhere
    public void A_wave_copy_is_not_hung_from_its_own_child_by_its_init(bool inBattleWave, bool hungFromOwnChild, bool expected) =>
        Assert.Equal(expected, NativeStartup.UndoesWaveHang(inBattleWave, hungFromOwnChild));

    [Theory]
    [InlineData("Barnak", "Set Colliders", false, true)]  // Aqueduct_07's, 8.95 units of its 24.1 caught
    [InlineData("Barnak", "Set Colliders", true, false)]  // it has measured
    [InlineData("Barnak", "Detect Grab", false, false)]   // the Tendril's other script: it moves nothing
    [InlineData("WispFlameLantern", "Set Colliders", false, false)]
    public void A_barnacles_tendril_is_measured_before_it_is_switched_off(string type, string fsm, bool started, bool expected) =>
        Assert.Equal(expected, NativeStartup.MeasuresFirst(System.Enum.Parse<EntityType>(type), fsm, started));

    // Abyss_05's hatched Gloomfly, Dust_Maze_08's Wraith: its copy at epoch 0, the room above, the other player's hits
    // were dropped
    [Fact]
    public void A_spawns_copy_knows_its_scene_host() => Assert.True(NativeStartup.LateClientKnowsHost(false, true));
}
