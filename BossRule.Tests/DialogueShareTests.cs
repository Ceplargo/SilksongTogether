using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class DialogueShareTests {
    private static DialoguePage Page(int page, string scene = "Bone_04", float x = 10f, float y = 5f, int talk = 1,
        string talker = "Ann") =>
        new(talker, talk, page, "Titles", "MAPPER", "Mapper", "MAPPER_TALK_1", scene, x, y);

    private static readonly View Near = new(0f, 0f, 20f, 12f);

    [Fact]
    public void Another_players_own_line_in_this_room_plays_the_hero_voice() {
        // (0.7 sounds B) Lace's LACE_MEET_3, the host's Hornet's reply: talk7 in the host's game, nothing in the friend's
        var line = Page(0) with { Clip = "talk7" };
        Assert.True(DialogueShare.HeroVoice(line, true, "Bone_04"));
        Assert.False(DialogueShare.HeroVoice(line, false, "Bone_04"));
        Assert.False(DialogueShare.HeroVoice(line, true, "Bone_05"));
        Assert.False(DialogueShare.HeroVoice(Page(0), true, "Bone_04"));  // (0.7.1) a second line in a row: the game skips it
    }

    [Fact]
    public void The_speakers_voice_of_a_received_line_plays_once_and_in_the_same_room() {
        // (0.7.1 sounds B) both Trobbios' TT_intro_voice: the host's game alone played it (NOTES 2889)
        var line = Page(0) with { Voice = "Trobbio_talk" };
        Assert.True(DialogueShare.NpcVoice(line, "Bone_04", ownTalk: false));
        Assert.False(DialogueShare.NpcVoice(line, "Bone_05", ownTalk: false));  // another room
        Assert.False(DialogueShare.NpcVoice(line, "Bone_04", ownTalk: true));  // this game's own NPC speaks to this player
        Assert.False(DialogueShare.NpcVoice(Page(0), "Bone_04", ownTalk: false));  // the talker's game played none
    }

    [Fact]
    public void A_page_carries_its_voice() {
        var page = Page(2) with { Voice = "Shakra_battle_poshanka", Clip = "Shakra_battle_poshanka_02" };
        Assert.Equal(page, DialogueShare.Decode(DialogueShare.Encode(page)));
    }

    private static readonly View Far = new(100f, 0f, 120f, 12f);

    [Fact]
    public void A_page_round_trips_exactly() {
        var page = new DialoguePage("Ann|x", 7, 3, "Titles", "MAPPER", "Mapper", "MAPPER_TALK_1", "Bone_04", -12.375f, 4.1f);
        Assert.Equal(page, DialogueShare.Decode(DialogueShare.Encode(page)));
    }

    private static FoundNote Found(string scene = "Bone_04", float x = 10f, float y = 5f) =>
        new("Ann", "Rock Roller Item", "Rock Rollers", 3, 3, 3, scene, x, y);

    [Fact]
    public void A_found_note_round_trips_exactly() {
        var note = new FoundNote("Ann|x", "Rock Roller Item", "Rock Rollers", 2, 3, 2, "Bone_04", -12.375f, 4.1f);
        Assert.Equal(note, DialogueShare.Decode(DialogueShare.Encode(note)));
    }

    // 2026-11-10: in view of the find, the game's own message; out of view or in another room, a chat line
    [Fact]
    public void A_find_in_view_in_the_same_room_shows_on_screen() =>
        Assert.Equal(Where.Screen, DialogueShare.Route(Found(), "Bone_04", Near, busy: false));

    [Fact]
    public void A_find_out_of_view_goes_to_the_chat() =>
        Assert.Equal(Where.Chat, DialogueShare.Route(Found(), "Bone_04", Far, busy: false));

    [Fact]
    public void A_find_in_another_room_goes_to_the_chat() =>
        Assert.Equal(Where.Chat, DialogueShare.Route(Found("Bone_01"), "Bone_04", Near, busy: false));

    [Fact]
    public void A_find_while_busy_goes_to_the_chat() =>
        Assert.Equal(Where.Chat, DialogueShare.Route(Found(), "Bone_04", Near, busy: true));

    [Fact]
    public void A_find_line_names_the_finder_the_item_and_the_wish_count() =>
        Assert.Equal("Ann found Rock Roller Item (Rock Rollers 3/3)",
            DialogueShare.FoundLine("Ann", "Rock Roller Item", "Rock Rollers", 3, 3));

    [Fact]
    public void A_quest_note_round_trips_exactly() {
        var note = new QuestNote("Bob|x", "Shiny Bell Goomba", true, "Bone_04", -12.375f, 4.1f);
        Assert.Equal(note, DialogueShare.Decode(DialogueShare.Encode(note)));
    }

    // (0.7.1 S41) a wish moved on by a kill or a story step: neither taken nor finished
    [Fact]
    public void A_progress_note_round_trips_and_reads_plainly() {
        var note = new QuestNote("Bob", "Save the Fleas", false, "Bone_04", 1f, 2f, Progress: true);
        Assert.Equal(note, DialogueShare.Decode(DialogueShare.Encode(note)));
        Assert.Equal("Bob made progress on Save the Fleas", DialogueShare.QuestLine("Bob", "Save the Fleas", false, true));
    }

    // (0.4 World B) a rosary set taken from a saved world pickup, sent to the other games (Ant_04_left, NOTES 575)
    [Fact]
    public void A_taken_note_round_trips_exactly() {
        var note = new TakenNote("Bob|x", "Rosary_Set_Medium", "Ant_04_left");
        Assert.Equal(note, DialogueShare.Decode(DialogueShare.Encode(note)));
    }

    // (0.7.1 sounds B; known-differences row 10) a sound a talk's own script plays at its NPC
    [Fact]
    public void A_talk_sound_round_trips_exactly() {
        var sound = new TalkSound("Room_Witch", "greyroot_retract", 0.8f, 16.78f, -8.5f);
        Assert.Equal(sound, DialogueShare.Decode(DialogueShare.Encode(sound)));
    }

    // (0.7.1 sounds B; known-differences row 107) a player's own splash into or out of the water
    [Fact]
    public void A_hero_splash_round_trips_exactly() {
        var splash = new HeroSplash("Ann", "Slab_03", "Water/Surface Water Region (1)", "big", 0f, -0.5f);
        Assert.Equal(splash, DialogueShare.Decode(DialogueShare.Encode(splash)));
    }

    /// <summary>(0.7.1) Which of a script's sounds go out with its talk: a page's own, one between two pages with the box
    /// open (Lace's reply in the Citadel), a voice table's at the talker's hero (the Flea Games host).</summary>
    [Theory]
    [InlineData(true, true, false, false, false, true)]
    [InlineData(false, true, false, false, false, true)]
    [InlineData(true, false, false, false, true, true)]
    [InlineData(true, true, false, true, true, true)]
    [InlineData(true, true, false, true, false, false)]
    [InlineData(false, false, false, false, true, false)]
    [InlineData(true, true, true, false, true, false)]
    public void ATalkSoundGoes(bool page, bool open, bool enemy, bool atHero, bool table, bool goes) =>
        Assert.Equal(goes, DialogueShare.TalkSoundGoes(page, open, enemy, atHero, table));

    // (0.7.1 sounds B, NOTES 3220) Lace's laughs just before and after her talks
    [Theory]
    [InlineData("Lace_long_laugh_05", true, false, true)]
    [InlineData("Lace_long_laugh_05", true, true, false)] // her fight's
    [InlineData("Lace_long_laugh_05", false, false, false)] // a script with no talk (her corpse, Cradle_03's)
    [InlineData("lace_horizontal_dash", true, false, false)] // a move, not her voice
    public void Laces_voice_beside_a_talk_goes_out(string clip, bool talks, bool enemy, bool goes) =>
        Assert.Equal(goes, DialogueShare.LaceLaughGoes(clip, talks, enemy));

    // (0.7.1 sounds B, NOTES 3220) the hero's retort to Lace in the Citadel is in a table of its own
    [Theory]
    [InlineData("talk3", "usual")]
    [InlineData("Lace_Battle_Vienta_louder", "retort")]
    [InlineData("not loaded", "usual")]
    public void A_player_line_plays_from_the_table_that_holds_it(string clip, string table) {
        var clips = new Dictionary<string, string[]> { ["usual"] = ["talk3"], ["retort"] = ["Lace_Battle_Vienta_louder", "talk3"] };
        Assert.Equal(table, DialogueShare.HeroTable("usual", () => ["retort", "usual"], t => clips[t].Contains(clip)));
    }

    [Fact]
    public void A_talk_sound_plays_only_in_the_talkers_room() {
        var sound = new TalkSound("Room_Witch", "greyroot_retract", 1f, 16.78f, 8.36f);
        Assert.True(DialogueShare.PlaysTalkSound(sound, "Room_Witch"));
        Assert.False(DialogueShare.PlaysTalkSound(sound, "Shellwood_Witch"));
    }

    private static QuestNote Quest(string scene = "Bone_04", float x = 10f, float y = 5f) =>
        new("Ann", "Shiny Bell Goomba", false, scene, x, y);

    // 0.3.22 quest rules Task 6 (rule A4): a quest note shows where a find shows
    [Fact]
    public void A_quest_note_shows_on_screen_in_the_watchers_room_and_view_when_not_busy() =>
        Assert.Equal(Where.Screen, DialogueShare.Route(Quest(), "Bone_04", Near, busy: false));

    [Fact]
    public void A_quest_note_goes_to_the_chat_out_of_view_in_another_room_or_when_busy() {
        Assert.Equal(Where.Chat, DialogueShare.Route(Quest(), "Bone_04", Far, busy: false));
        Assert.Equal(Where.Chat, DialogueShare.Route(Quest(scene: "Bone_05"), "Bone_04", Near, busy: false));
        Assert.Equal(Where.Chat, DialogueShare.Route(Quest(), "Bone_04", Near, busy: true));
    }

    [Fact]
    public void A_delivery_line_names_its_carrier() =>
        Assert.Equal("Ann carries the delivery for Bonebottom Delivery",
            DialogueShare.CarrierLine("Ann", "Bonebottom Delivery"));

    [Fact]
    public void A_quest_book_entry_names_the_carrier_after_its_text() =>
        Assert.Equal("Take the supplies.\n\nCarried by Ann.", DialogueShare.CarriedBy("Take the supplies.", "Ann"));

    [Fact]
    public void A_page_carries_keys_not_looked_up_text() {
        var text = DialogueShare.Encode(Page(0));
        Assert.Contains("MAPPER_TALK_1", text);
        Assert.Contains("Titles", text);
    }

    [Fact]
    public void A_malformed_message_decodes_to_nothing() {
        Assert.Null(DialogueShare.Decode(""));
        Assert.Null(DialogueShare.Decode("P\u001fAnn"));
        Assert.Null(DialogueShare.Decode("P\u001fAnn\u001fx\u001f0\u001fa\u001fb\u001fc\u001fd\u001fe\u001f1\u001f2"));
    }

    [Fact]
    public void Same_scene_with_the_npc_in_view_shows_on_screen() =>
        Assert.Equal(Where.Screen, DialogueShare.Route(Page(0), "Bone_04", Near, busy: false));

    [Fact]
    public void Same_scene_with_the_npc_out_of_view_goes_to_chat() =>
        Assert.Equal(Where.Chat, DialogueShare.Route(Page(0), "Bone_04", Far, busy: false));

    [Fact]
    public void Another_scene_goes_to_chat() =>
        Assert.Equal(Where.Chat, DialogueShare.Route(Page(0), "Bone_05", Near, busy: false));

    [Fact]
    public void A_busy_watcher_gets_chat() =>
        Assert.Equal(Where.Chat, DialogueShare.Route(Page(0), "Bone_04", Near, busy: true));

    [Fact]
    public void After_leaving_the_view_the_rest_of_the_talk_goes_to_chat() {
        var watch = new DialogueWatch();
        Assert.Equal(Where.Screen, watch.Take(Page(0), "Bone_04", Near, false));
        Assert.Equal(Where.Chat, watch.Take(Page(1), "Bone_04", Far, false));
        Assert.Equal(Where.Chat, watch.Take(Page(2), "Bone_04", Near, false));
    }

    [Fact]
    public void A_repeat_of_a_page_is_dropped() {
        var watch = new DialogueWatch();
        Assert.Equal(Where.Chat, watch.Take(Page(0), "Bone_05", Near, false));
        Assert.Null(watch.Take(Page(0), "Bone_05", Near, false));
        Assert.Equal(Where.Chat, watch.Take(Page(1), "Bone_05", Near, false));
    }

    [Fact]
    public void A_talk_opened_again_shows_again_from_its_first_page() {
        var watch = new DialogueWatch();
        watch.Take(Page(0), "Bone_04", Far, false);
        watch.Take(Page(1), "Bone_04", Far, false);
        Assert.Equal(Where.Screen, watch.Take(Page(0, talk: 2), "Bone_04", Near, false));
    }

    [Fact]
    public void Two_talkers_are_routed_apart() {
        var watch = new DialogueWatch();
        Assert.Equal(Where.Chat, watch.Take(Page(0, talker: "Ann"), "Bone_04", Far, false));
        Assert.Equal(Where.Screen, watch.Take(Page(0, talker: "Bob", x: 110f), "Bone_04", Far, false));
    }

    // (0.7.1 sounds B) a received big splash mutes its own pool's shake alone, not a boss slam in the same moment
    [Fact]
    public void Only_the_received_pools_own_shake_is_muted() {
        object pools = new object(), slam = new object();
        Assert.True(DialogueShare.SplashShakeMuted(pools, pools));
        Assert.False(DialogueShare.SplashShakeMuted(slam, pools));
        Assert.False(DialogueShare.SplashShakeMuted(pools, null));
        Assert.False(DialogueShare.SplashShakeMuted(null, null));
    }

    [Fact]
    public void A_chat_line_names_the_speaker() {
        Assert.Equal("Shakra: Hello there.", DialogueShare.ChatLine("Shakra", "Hello <b>there</b>.\n"));
        Assert.Equal("A sign says this.", DialogueShare.ChatLine("", "A sign says this."));
    }

    [Fact]
    public void A_quest_line_names_the_player_and_the_quest() {
        Assert.Equal("Ann took Shiny Bell Goomba", DialogueShare.QuestLine("Ann", "Shiny Bell Goomba", false));
        Assert.Equal("Bob finished Shiny Bell Goomba", DialogueShare.QuestLine("Bob", "Shiny Bell Goomba", true));
    }
}
