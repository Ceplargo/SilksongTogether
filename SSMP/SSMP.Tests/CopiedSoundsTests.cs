using SSMP.Game.Client.Entity.Action;
using Xunit;

// (0.7 sounds A, NOTES 1420) Sounds the scene host's game played that SSMP never sent: Bonetown's crowd (the Skull
// King's NPC COWER START), a boss's turn sound (Lace's FaceObjectV4 turn table) and a sing (EnemySingControl)
public class CopiedSoundsTests {
    [Theory]
    [InlineData("NPC COWER START", true)] // Bonetown's crowd and residents
    [InlineData("SKULL KING ENTER", true)] // Bonetown's music regions switch themselves off on it (0.7 sounds A)
    [InlineData("THUMP", true)] // an earlier stage event still goes on
    [InlineData("FLOOR BREAKER", true)] // Under_10's Understore Heavy lands: the arena's floor breaks (0.7.1 world)
    [InlineData("ANT SMASH WALL", true)] // Ant_08's Bone Hunter Throw comes through the wall,
    [InlineData("ANT SMASH PLAT", true)] // and smashes the platform
    [InlineData("HEAVY SENTRY LAND", true)] // Hang_04's Song Heavy Sentry lands: the hanging lamp drops a step
    [InlineData("HERO DAMAGED", false)] // about the local hero: the scene host's alone
    [InlineData("SUMMON", false)]
    [InlineData("START CRUMBLE", true)] // (0.7.3) the Blue Angel's third phase: her cave's rumble and falling rocks
    [InlineData("END CRUMBLE", true)]
    [InlineData("FLOOR SMASH", true)] // (0.7.2) the Roachkeeper Chef's slams bounce his arena's floor (NOTES 3450)
    [InlineData(null, false)]
    public void A_stage_register_event_goes_on_to_the_other_games(string? name, bool passes) =>
        Assert.Equal(passes, CopiedSounds.PassesRegisterEvent(name));

    // 0.7.1 sounds B: the Father of the Flame, the Unravelled and the Fourth Chorus send it from their own FSM, not a corpse's
    // (2026-12-21_163924-sweep-pair4: his Final Hit, the friend's game had no H179 Boss Defeat)
    [Fact]
    public void A_bosss_own_defeat_fanfare_goes_on() => Assert.True(CopiedSounds.PassesRegisterEvent("FANFARE BOSS DEFEAT"));

    [Theory]
    [InlineData(1, true, true)] // Lace's turn played small_movement_cloak
    [InlineData(2, true, true)] // a FaceObjectV5's two turn tables
    [InlineData(0, true, false)] // a turn with no table: nothing to send
    [InlineData(1, false, false)] // its OnEnter's own hook: the turn in it was sent from the turn
    public void A_turn_is_sent_once_from_the_turn_that_played_its_tables(int picks, bool fromTurn, bool sends) =>
        Assert.Equal(sends, CopiedSounds.SendsTurn(picks, fromTurn));

    [Theory]
    [InlineData(true, true)] // a Bone Worm's nest with "z Do Sounds" on: its fall and ground thud go to the copy
    [InlineData(false, false)] // a nest with it off played nothing in the scene host's game: nothing to send
    public void A_random_bool_sound_is_sent_when_the_hosts_played_it(bool doPlay, bool sends) =>
        Assert.Equal(sends, CopiedSounds.SendsRandomBool(doPlay));

    [Theory]
    [InlineData(1.25f, 4f, 1.25f)] // the scene host's start time
    [InlineData(4f, 4f, 0f)] // at the clip's end it would not play: from the start
    [InlineData(-0.5f, 4f, 0f)]
    [InlineData(null, 4f, 0f)] // not known
    public void A_copied_sing_starts_where_the_hosts_did(float? hostTime, float clipLength, float start) =>
        Assert.Equal(start, CopiedSounds.SingStart(hostTime, clipLength));
}
