using SSMP.Game.Client.Entity.Action;
using Xunit;

// (0.7 sounds A, NOTES 1420) Sounds the scene host's game played that SSMP never sent: Bonetown's crowd (the Skull
// King's NPC COWER START), a boss's turn sound (Lace's FaceObjectV4 turn table) and a sing (EnemySingControl)
public class CopiedSoundsTests {
    [Theory]
    [InlineData("NPC COWER START", true)] // Bonetown's crowd and residents
    [InlineData("SKULL KING ENTER", true)] // Bonetown's music regions switch themselves off on it (0.7 sounds A)
    [InlineData("THUMP", true)] // an earlier stage event still goes on
    [InlineData("HERO DAMAGED", false)] // about the local hero: the scene host's alone
    [InlineData("SUMMON", false)]
    [InlineData(null, false)]
    public void A_stage_register_event_goes_on_to_the_other_games(string? name, bool passes) =>
        Assert.Equal(passes, CopiedSounds.PassesRegisterEvent(name));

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
