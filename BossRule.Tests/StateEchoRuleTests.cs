using Xunit;

namespace BossRule.Tests;

// (0.7 sounds B, Tasks 5b, 5c, 5d) probe_green_prince, probe_flea_sleeping and Coral_11's Boss Scene state log
// (2026-12-06 runs on pairs 2 and 5): each state ran in one game only
public class StateEchoRuleTests {
    [Fact]
    public void The_flower_queens_opening_runs_in_every_game() {
        // (0.7.1 sounds B, NOTES 3221) Shellwood_11b_Memory's Boss Scene waits in Enter 2 for its own game's hero to try
        // the way out: the friend stood 40 s on the whole floor over the fight (2026-12-22_043627-pair4)
        var opening = StateEchoRule.Of("Boss Scene", "Control", "Scream");
        Assert.Equal(StateEchoRule.Kind.State, opening?.Kind);
        Assert.True(StateEchoRule.Sends(opening, false, false, sceneHost: false, lastEvent: "TRY EXIT"));  // whoever is first
        Assert.True(StateEchoRule.Plays(opening!, "Enter 1"));
        Assert.True(StateEchoRule.Plays(opening!, "Enter 2"));
        // up at the door: not yet, but kept for when she comes in; in it, past it or won: never again
        foreach (var state in new[] { "Unencountered", "Taunt Pause", "Scream", "Floor Break", "Roof Up", "Boss Down", "Defeated State" }) {
            Assert.False(StateEchoRule.Plays(opening!, state));
        }

        Assert.True(StateEchoRule.Keeps(opening!));
        Assert.True(StateEchoRule.Waits("Boss Scene", "Control", "Enter 1"));
        Assert.False(StateEchoRule.LeavesOff("StartRoarEmitter"));  // the roar, and START to her, run on
        Assert.False(StateEchoRule.LeavesOff("SendEventByName"));
        // no other echo is kept for later
        Assert.Single(StateEchoRule.Echoes, StateEchoRule.Keeps);
    }

    [Fact]
    public void The_green_princes_gate_close_is_echoed() {
        // (0.7.1 sounds B, NOTES 3111) his talk's Dialogue End (Encountered Start, met before) sends BG CLOSE to the Boss
        // Scene; the other game's prince waited in Wait for Enter and its Battle Gate Clover stayed Opened all fight
        // (probe_green_prince, pair 4, 2026-12-21: the host's Close 2, the friend's Opened, 2 to 20 s after the talk)
        foreach (var state in new[] { "Dialogue End", "Encountered Start" }) {
            var echo = StateEchoRule.Of("Green Prince Boss NPC", "Dialogue", state);
            Assert.Equal(StateEchoRule.Kind.State, echo?.Kind);
            Assert.True(StateEchoRule.Plays(echo!, "Wait for Enter"));
            Assert.False(StateEchoRule.Plays(echo!, "Convo 2"));  // his talk runs in that game too: its own close comes
        }

        Assert.False(StateEchoRule.LeavesOff("SendEventByName"));  // the close
        Assert.True(StateEchoRule.LeavesOff("EndDialogue"));
        Assert.True(StateEchoRule.LeavesOff("SendEventToRegister"));  // TENSION END, and Battle Start's BATTLE START
    }

    [Fact]
    public void The_clover_arenas_dive_flash_and_shake_are_the_scene_hosts() {
        // (0.7.1 sounds B, NOTES 3111) Clover_10's Dancer Control plays weaver_servitor_rune_flash and a Small Shake as each
        // Dive Pattern state starts, and again on its RETRY: each game's own arena did at its own picks (run
        // 2026-12-21_004053-sweep-pair3: missing 1 of 1, extra 2 host first)
        foreach (var state in new[] { "Dive Pattern", "Dive Pattern 2", "Dive Pattern 3" }) {
            var echo = StateEchoRule.Of("Dancer Control", "Control", state);
            Assert.Equal(StateEchoRule.Kind.Lead, echo?.Kind);
            Assert.True(StateEchoRule.PlaysLead(echo!, false));
            Assert.True(StateEchoRule.Mutes(echo!, false, "BEAT"));
            Assert.False(StateEchoRule.Mutes(echo!, true, "RETRY"));
        }

        Assert.Null(StateEchoRule.Of("Dancer Control", "Control", "Diving 1"));
        // a RETRY leaves the state at its compare: the flash and the shake ran before it
        Assert.Equal([0, 1], StateEchoRule.LeadPlayed(
            ["PlayAudioEvent", "DoCameraShake", "GetRandomChild", "GameObjectCompare", "GetRandomChild", "SendEventByName"],
            StateEchoRule.Ran(true, 3, 6)));
    }

    [Fact]
    public void The_green_princes_tele_out_the_fleas_wake_and_the_directors_dives_are_echoed() {
        Assert.Equal(StateEchoRule.Kind.State, StateEchoRule.Of("Green Prince Boss NPC", "Dialogue", "Tele Out")?.Kind);
        Assert.Equal(StateEchoRule.Kind.State, StateEchoRule.Of("Flea Rescue Sleeping", "Call Out", "Rescue 1")?.Kind);
        foreach (var dive in new[] { "Double V", "Double H", "H Then V", "V Then H" }) {
            Assert.Equal(StateEchoRule.Kind.Sounds, StateEchoRule.Of("Boss Scene", "Boss AI", dive)?.Kind);
        }
    }

    [Fact]
    public void Other_states_and_objects_are_not() {
        Assert.Null(StateEchoRule.Of("Green Prince Boss NPC", "Dialogue", "Convo 1"));  // his lines are the talker's
        Assert.Null(StateEchoRule.Of("Green Prince Boss NPC", "Dialogue", "Battle Start"));  // BossRule starts the fight
        Assert.Null(StateEchoRule.Of("Flea Rescue Sleeping", "Call Out", "Rescue 2"));  // the echoed FSM runs on itself
        Assert.Null(StateEchoRule.Of("Boss Scene", "Boss AI", "Shoot"));  // commands only, no sound
        Assert.Null(StateEchoRule.Of("Boss Scene", "Control", "Battle Start"));
        Assert.Null(StateEchoRule.Of("Mapper NPC", "Dialogue", "Tele Out"));
    }

    [Fact]
    public void A_game_sends_its_own_state_but_not_an_echo_it_played() {
        var echo = StateEchoRule.Of("Flea Rescue Sleeping", "Call Out", "Rescue 1");
        Assert.True(StateEchoRule.Sends(echo, false, false));
        Assert.False(StateEchoRule.Sends(echo, true, false));
        Assert.False(StateEchoRule.Sends(null, false, false));
    }

    [Fact]
    public void A_game_whose_fsm_an_echo_started_sends_none_of_its_later_states() {
        // flea-games-host-hf (run 2026-12-06_203259-world-pair2): the friend's echoed flea sent its own Leave Antic back,
        // and the freeing game turned to it, so the two flew off 20.0 apart (Coral_35, Bone_East_10_Church)
        var leave = StateEchoRule.Of("Flea Rescue Sleeping", "Call Out", "Leave Antic");
        Assert.False(StateEchoRule.Sends(leave, false, true));
        Assert.True(StateEchoRule.Sends(leave, false, false));
    }

    [Fact]
    public void A_game_plays_an_echo_only_while_its_own_fsm_still_waits() {
        var prince = StateEchoRule.Of("Green Prince Boss NPC", "Dialogue", "Tele Out")!;
        Assert.True(StateEchoRule.Plays(prince, "Wait for Enter"));
        Assert.False(StateEchoRule.Plays(prince, "Convo 1"));  // its own talk runs: no second tele out
        var flea = StateEchoRule.Of("Flea Rescue Sleeping", "Call Out", "Rescue 1")!;
        Assert.True(StateEchoRule.Plays(flea, "Sleeping"));
        Assert.False(StateEchoRule.Plays(flea, "Panting"));  // both woke it
        var dive = StateEchoRule.Of("Boss Scene", "Boss AI", "Double V")!;
        Assert.True(StateEchoRule.Plays(dive, "Dormant"));
        Assert.False(StateEchoRule.Plays(dive, "Idle Pause"));  // its own director runs (the scene host's)
    }

    [Fact]
    public void A_spas_healing_sound_plays_in_the_other_game_unless_its_own_hero_heals() {
        // (0.7.1, NOTES 2881) Heal HP runs its loop all the while its hero is in the water; Do Effect is true from a
        // tick that healed until the next loop starts, and stays as it was once the hero is out (Idle)
        var spa = StateEchoRule.Of("Spa Region (1)", "Heal HP", "Do Effect?")!;
        Assert.Equal(StateEchoRule.Kind.Sounds, spa.Kind);
        Assert.Equal("Do Effect", spa.Plays);
        Assert.True(StateEchoRule.Sends(spa, false, false, true, "FINISHED", true));
        Assert.False(StateEchoRule.Sends(spa, false, false, true, "FINISHED", false));  // at full health: no sound here
        Assert.True(StateEchoRule.Plays(spa, "Idle", true));  // out of the water, its last tick healed
        Assert.True(StateEchoRule.Plays(spa, "Pause 1", false));  // in the water at full health
        Assert.False(StateEchoRule.Plays(spa, "Pause 1", true));  // heals itself: each screen plays it once
    }

    [Fact]
    public void A_melody_scene_plays_its_sounds_and_shakes_in_the_other_game_and_ends_there() {
        // (0.7.1, NOTES 2881) the Architect's and the Conductor's melodies ran in the doer's game alone
        var architect = StateEchoRule.Of("puzzle cylinders", "Cylinder States", "Start Lock")!;
        Assert.Equal(StateEchoRule.Kind.Scene, architect.Kind);
        foreach (var step in new[] { "Singing", "Needolin Play", "Needolin End", "Singing 2", "BG Choir On", "BG Choir Off" }) {
            Assert.Same(architect, StateEchoRule.Of("puzzle cylinders", "Cylinder States", step));
        }

        var conductor = StateEchoRule.Of("Last Conductor NPC", "Dialogue", "Run Melody Play Prompted")!;
        Assert.Equal(StateEchoRule.Kind.Scene, conductor.Kind);
        Assert.Null(StateEchoRule.Of("Last Conductor NPC", "Dialogue", "Cough"));
        // his song ends, and its last phrase plays, in the template his melody state runs (its name is Dialogue too)
        Assert.Same(conductor, StateEchoRule.Of("Last Conductor NPC", "Dialogue", "Start Playing End"));
        Assert.True(StateEchoRule.Ends(conductor, "Idle"));  // its song fades there
        Assert.False(StateEchoRule.Ends(architect, "Singing End"));  // the background choir still sings
        Assert.True(StateEchoRule.Ends(architect, "BG Choir Off"));
        // the Conductor's Idle comes after each cough: told only when this game's melody ends in it
        // Needolin End starts the choir after its wait and finishes into Singing 2, whose word can come just before this
        // game's own wait ends: the choir never started in 1 of 2 runs (2026-12-19_035725-pair2)
        Assert.True(StateEchoRule.Finished([("FINISHED", "Singing 2")], "Singing 2"));
        Assert.False(StateEchoRule.Finished([("CANCEL", "Needolin Cancel"), ("NEEDOLIN TIME END", "Needolin End")], "Needolin Cancel"));
        Assert.False(StateEchoRule.Finished([("FINISHED", "Give Dlg")], "Idle"));  // cut short
        Assert.False(StateEchoRule.SceneSends(conductor, "Idle", false));
        Assert.True(StateEchoRule.SceneSends(conductor, "Idle", true));
        Assert.True(StateEchoRule.SceneSends(conductor, "Run Melody Play Prompted", false));
        // a game doing the melody itself hears its own; one that has the melody already, or waits, hears the doer's
        Assert.True(StateEchoRule.Plays(architect, "Wait For Notify"));
        Assert.True(StateEchoRule.Plays(architect, "Pressure Plate Raise"));
        Assert.True(StateEchoRule.Plays(architect, "Has Melody Idle"));  // the value came before the scene's end
        Assert.False(StateEchoRule.Plays(architect, "Singing"));
        Assert.False(StateEchoRule.Plays(conductor, "Meet Dlg"));
    }

    [Fact]
    public void The_other_games_conductor_does_not_cough_through_anothers_talk_and_song() {
        // (0.7.1 looks) 7 coughs on the other screen through the doer's talk and song, none on the doer's
        var conductor = StateEchoRule.Of("Last Conductor NPC", "Dialogue", "Run Melody Play Prompted")!;
        foreach (var talk in new[] { "Meet Dlg", "Repeat Dlg", "Weaver Dlg", "Give Dlg" }) {
            Assert.Same(conductor, StateEchoRule.Of("Last Conductor NPC", "Dialogue", talk));
            Assert.True(StateEchoRule.SceneSends(conductor, talk, false));
        }

        Assert.True(StateEchoRule.Hushes(conductor, "WaitRandom", "COUGH"));
        Assert.False(StateEchoRule.Hushes(conductor, "WaitRandom", "SING"));
        Assert.False(StateEchoRule.Hushes(conductor, "Wait", "COUGH"));
        var architect = StateEchoRule.Of("puzzle cylinders", "Cylinder States", "Start Lock")!;
        Assert.False(StateEchoRule.Hushes(architect, "WaitRandom", "COUGH"));
    }

    [Fact]
    public void A_melody_scene_holds_no_hero_and_gives_nothing_in_the_other_game() {
        foreach (var plays in new[] { "AudioPlaySimple", "AudioStop", "AudioStopV2", "SetAudioVolume", "StartFadeOutAudioSource",
                     "DoCameraShakeV2", "CancelCameraShake", "PlayParticleEmitter", "StopParticleEmitter", "FadeNestedFadeGroup" }) {
            Assert.True(StateEchoRule.SceneActs(plays, null), plays);
        }

        Assert.True(StateEchoRule.SceneActs("CallMethodProper", "CogCylinderPuzzle"));  // the statues' singing shake
        Assert.True(StateEchoRule.SceneActs("SendEventToRegister", "BG CHOIR 1 ON"));
        Assert.True(StateEchoRule.SceneActs("PlayAudioEvent", null));  // the Conductor's last phrase
        Assert.False(StateEchoRule.SceneActs("FindChild", null));  // finds this game's hero's Needolin, which the next would stop
        Assert.False(StateEchoRule.SceneActs("CallMethodProper", "HeroController"));  // the roar lock, control
        Assert.False(StateEchoRule.SceneActs("SendEventToRegister", "MELODY SEQUENCE START"));
        foreach (var not in new[] { "SetPlayerDataBool", "SetPlayerDataVariable", "SendEventByNameV2", "SendEventByName", "RunFSM",
                     "ActivateGameObject", "HeroControllerMethods", "CheckHeroPerformanceRegion", "TransitionToAudioSnapshot" }) {
            Assert.False(StateEchoRule.SceneActs(not, null), not);
        }
    }

    [Fact]
    public void A_woken_flea_leaves_the_way_the_wakers_faces() {
        // probe_flea_sleeping on 0371a5b6 (run 2026-12-06_201421-pair2): each game's flea turned to its own hero in
        // Rescue 1 and flew off that way, the host's to (35.5, 160.2) and the friend's to (15.5, 160.2)
        var leave = StateEchoRule.Of("Flea Rescue Sleeping", "Call Out", "Leave Antic");
        Assert.Equal(StateEchoRule.Kind.Face, leave?.Kind);
        Assert.True(StateEchoRule.Plays(leave!, "Rescue 2"));
        Assert.True(StateEchoRule.Plays(leave!, "Leave Antic"));
        Assert.False(StateEchoRule.Plays(leave!, "Sleeping"));  // no echo woke it here: its own wake turns it
        Assert.False(StateEchoRule.Plays(leave!, "Leave"));  // too late: it already flies
    }

    [Fact]
    public void The_fourth_chorus_floor_bobs_for_the_other_players_landing() {
        // probe_fsm_actions on Bone_East_08 (2026-12-07 00:57 and 00:58, pair 5): each Song Golem Floor's Control FSM waits
        // in Idle on a layer 9 (hero) collision and goes to Bob or Step, which play lavaplatform_land: its own hero only
        foreach (var state in new[] { "Bob", "Step" }) {
            Assert.Equal(StateEchoRule.Kind.State, StateEchoRule.Of("Song Golem Floor (3)", "Control", state)?.Kind);
            Assert.Equal(StateEchoRule.Kind.State, StateEchoRule.Of("Song Golem Floor", "Control", state)?.Kind);
        }

        var bob = StateEchoRule.Of("Song Golem Floor (1)", "Control", "Bob")!;
        Assert.True(StateEchoRule.Plays(bob, "Idle"));
        Assert.True(StateEchoRule.Plays(bob, "Step"));
        Assert.False(StateEchoRule.Plays(bob, "Break"));  // broken by the golem: no bob
        Assert.Null(StateEchoRule.Of("Song Golem Floor (1)", "Control", "Break"));  // the golem's, in both games
        Assert.Null(StateEchoRule.Of("Song Golem Floor (1)", "Control", "Idle"));
    }

    [Fact]
    public void An_fsm_back_where_its_echo_waits_sends_again() {
        // a floor an echo bobbed goes back to Idle; its own hero's next landing is sent again
        Assert.True(StateEchoRule.Waits("Song Golem Floor (2)", "Control", "Idle"));
        Assert.True(StateEchoRule.Waits("Flea Rescue Sleeping", "Call Out", "Sleeping"));
        Assert.False(StateEchoRule.Waits("Song Golem Floor (2)", "Control", "Break Away"));  // gone for the fight
        Assert.False(StateEchoRule.Waits("Flea Rescue Sleeping", "Call Out", "Leave"));
        Assert.False(StateEchoRule.Waits("Mapper NPC", "Control", "Idle"));
    }

    [Fact]
    public void A_conch_projectiles_impacts_are_the_scene_hosts() {
        // probe_fsm_actions on Coral_11 (2026-12-07 01:21, pair 5): each game's Conch Projectile bounces on its own physics
        // and plays its ricochet in Floor, Wall and Roof Impact and its break in Break SFX, so the two games heard
        // different counts (NOTES 1449's trace: the host 2 ricochets and 4 hits, the friend 4 and 2)
        foreach (var state in new[] { "Floor Impact", "Wall Impact L", "Wall Impact R", "Roof Impact", "Break SFX" }) {
            Assert.Equal(StateEchoRule.Kind.Lead, StateEchoRule.Of("Conch Projectile(Clone)", "Control", state)?.Kind);
        }

        Assert.Null(StateEchoRule.Of("Conch Projectile(Clone)", "Control", "DL"));  // its flight: each game's own
        var wall = StateEchoRule.Of("Conch Projectile(Clone)", "Control", "Wall Impact L")!;
        Assert.True(StateEchoRule.Sends(wall, false, false, true));  // the scene host's game sends
        Assert.False(StateEchoRule.Sends(wall, false, false, false));  // the others' copies do not
        Assert.True(StateEchoRule.PlaysLead(wall, false));
        Assert.False(StateEchoRule.PlaysLead(wall, true));
        Assert.True(StateEchoRule.Mutes(wall, false, "WALL L"));  // the other game's own impact is silent
        Assert.False(StateEchoRule.Mutes(wall, true, "WALL L"));
        var hit = StateEchoRule.Of("Conch Projectile(Clone)", "Control", "Break SFX")!;
        Assert.False(StateEchoRule.Mutes(hit, false, "DEALT DAMAGE"));  // its own hero hit: no other game saw it
        Assert.True(StateEchoRule.Mutes(hit, false, "BOUNCE BREAK"));
    }

    [Fact]
    public void The_scene_hosts_break_away_and_quick_reform_play_on_the_other_games_floor() {
        // probe rows 71 and 72 (runs 2026-12-11_030744 and _030937-sweep-pair4): her Summon 3 sends BREAK AWAY and her
        // Summon 4 BREAK to her outer floors (Song Golem Floor and (5)) through her Floor 1 and Floor 6, which are empty
        // in the friend's game (her original's Init never ran there, the copy's neither): the host's two went Break Away
        // Antic, then Break Away (gone for the fight), the friend's stayed in Idle. Her Stun Start's GOLEM STUN (a register
        // event SSMP does not pass) sends a broken floor to Quick Reform in the host's game alone: the friend's stayed
        // broken 5 s longer (run 2026-12-11_025153-sweep-pair4)
        var antic = StateEchoRule.Of("Song Golem Floor", "Control", "Break Away Antic");
        Assert.Equal(StateEchoRule.Kind.HostState, antic?.Kind);
        foreach (var any in new[] { "Idle", "Bob", "Step", "Swipe Dust", "Break", "Reform Antic", "Reform", "Invincible",
                     "Quick Reform" }) {
            Assert.True(StateEchoRule.Plays(antic!, any), any);  // a global transition: from every state
        }

        Assert.False(StateEchoRule.Plays(antic!, "Break Away"));  // gone already
        var away = StateEchoRule.Of("Song Golem Floor (5)", "Control", "Break Away");
        Assert.Equal(StateEchoRule.Kind.HostState, away?.Kind);
        Assert.True(StateEchoRule.Plays(away!, "Break Away Antic"));  // BREAK takes it from its antic alone
        Assert.False(StateEchoRule.Plays(away!, "Idle"));
        var quick = StateEchoRule.Of("Song Golem Floor (2)", "Control", "Quick Reform");
        Assert.Equal(StateEchoRule.Kind.HostState, quick?.Kind);
        foreach (var broken in new[] { "Break", "Reform Antic", "Reform" }) {
            Assert.True(StateEchoRule.Plays(quick!, broken), broken);
        }

        Assert.False(StateEchoRule.Plays(quick!, "Idle"));  // a whole floor takes no GOLEM STUN
        Assert.False(StateEchoRule.Sends(quick, false, false, false));  // the scene host's alone
    }

    [Fact]
    public void The_scene_hosts_updraft_force_exit_ends_the_other_games_updraft() {
        // probe_chorus_updrafts (runs 2026-12-11_053128 and _053309-pair4): her Death Start's UPDRAFTS END, a global
        // transition, took the lead game's Boss Scene/Updrafts/Updraft Region and (1) through Force Exit to Deactivate
        // and Inactive; the other game's stayed Active, in both orders, its wind on and its updraft still lifting
        var exit = StateEchoRule.Of("Updraft Region (1)", "Control", "Force Exit");
        Assert.Equal(StateEchoRule.Kind.HostState, exit?.Kind);
        foreach (var on in new[] { "Init", "Active", "Enter", "Wait For Enter", "Exit", "Activate" }) {
            Assert.True(StateEchoRule.Plays(exit!, on), on);
        }

        foreach (var off in new[] { "Force Exit", "Deactivate", "Inactive" }) {
            Assert.False(StateEchoRule.Plays(exit!, off), off);  // off already
        }

        Assert.False(StateEchoRule.Sends(exit, false, false, false));  // the scene host's alone
    }

    [Fact]
    public void A_state_entered_because_the_room_went_away_is_not_sent() {
        // run 2026-12-12_193523-pair3: the host left rooms with updrafts 25 times; each time its regions' DISABLE (a
        // global transition to Force Exit) was echoed, and the friend still in the room lost its updrafts (NOTES 2710)
        var exit = StateEchoRule.Of("Updraft Region (1)", "Control", "Force Exit");
        Assert.False(StateEchoRule.Sends(exit, false, false, true, "DISABLE"));
        Assert.True(StateEchoRule.Sends(exit, false, false, true, "UPDRAFTS END"));  // the Fourth Chorus's death
        Assert.True(StateEchoRule.Sends(exit, false, false, true, "DEACTIVATE"));
        foreach (var echo in StateEchoRule.Echoes) Assert.False(StateEchoRule.Sends(echo, false, false, true, "DISABLE"));
    }

    [Fact]
    public void The_scene_hosts_platform_break_breaks_the_other_games_platform() {
        // floor-states-lag (run 2026-12-07_015448-sweep-pair2): the golem's first slam sent PLAT BREAK to platforms (2)
        // and (3) in the host's game only; the friend's game kept them whole until the next slam 11 s later (the round's
        // baseline under lag too: "missing: lavaplatform_reform 1 of 2")
        var unset = StateEchoRule.Of("Song Golem Floor (2)", "Control", "Beastfly Target Unset");
        Assert.Equal(StateEchoRule.Kind.HostState, unset?.Kind);
        Assert.True(StateEchoRule.Sends(unset, false, false, true));
        Assert.False(StateEchoRule.Sends(unset, false, false, false));  // a copy's slam is not the room's
        foreach (var whole in new[] { "Idle", "Bob", "Step", "Swipe Dust", "Reform Antic", "Reform" }) {
            Assert.True(StateEchoRule.Plays(unset!, whole), whole);
        }

        Assert.False(StateEchoRule.Plays(unset!, "Break"));  // its own break came first
        Assert.False(StateEchoRule.PlaysLead(unset!, false));  // played as a state, not a lead's sounds
    }

    [Fact]
    public void A_lead_echo_plays_the_impacts_sound_spark_and_shake() {
        // Coral_11 on ad095ea1 (run 2026-12-07_015309-sweep-pair5): the echoed impacts' sounds played, but the spark's
        // sword_terrain_temp (SpawnObjectFromGlobalPool) still followed each game's own bounces
        foreach (var type in new[] { "PlayAudioEventRandom", "SpawnObjectFromGlobalPool", "DoCameraShake" }) {
            Assert.True(StateEchoRule.LeadPlays(type), type);
        }

        foreach (var type in new[] { "IntAdd", "BoolTest", "FloatTestToBool", "SetVelocityAsAngle" }) {
            Assert.False(StateEchoRule.LeadPlays(type), type);  // its bounce count and flight stay its own
        }
    }

    [Fact]
    public void A_lead_echo_plays_only_what_the_scene_hosts_state_ran() {
        // Coral_11 friend first on 194973c6 (run 2026-12-07_021209-sweep-pair5): a projectile's last bounce leaves its
        // impact state at BoolAllTrue, before its DoCameraShake and spark, so the host's game played the sound alone; the
        // other game played all three, one extra sword_terrain_temp and Tiny Shake per projectile
        var impact = new[] { "PlayAudioEventRandom", "IntAdd", "FloatTestToBool", "IntTestToBool", "BoolAllTrue",
            "DoCameraShake", "SpawnObjectFromGlobalPool", "BoolTest" };
        Assert.Equal(5, StateEchoRule.Ran(true, 4, impact.Length));
        Assert.Equal(new[] { 0 }, StateEchoRule.LeadPlayed(impact, 5));
        Assert.Equal(8, StateEchoRule.Ran(false, 7, impact.Length));  // a bounce: every action ran
        Assert.Equal(new[] { 0, 5, 6 }, StateEchoRule.LeadPlayed(impact, 8));
    }

    [Fact]
    public void A_heavy_conchs_impacts_and_break_are_the_scene_hosts() {
        // Coral_24's Coral Conch Shooter Heavy, host first (runs 2026-12-17_033417, _034752 and _040129-enemies-pair4): the
        // friend's copy turned at 9 of 30 impacts without touching the wall: no sound, spark or shake (NOTES 2782)
        foreach (var state in new[] { "Floor Impact", "Wall Impact L", "Wall Impact R", "Roof Impact", "Break SFX", "Break" }) {
            Assert.Equal(StateEchoRule.Kind.Lead, StateEchoRule.Of("Conch Projectile Heavy(Clone)", "Control", state)?.Kind);
        }

        // its own copy plays them, not the smaller conch's
        Assert.Equal("Conch Projectile Heavy", StateEchoRule.LeadOf("Conch Projectile Heavy(Clone)", "Control")?.Object);
        Assert.Equal("Conch Projectile", StateEchoRule.LeadOf("Conch Projectile(Clone)", "Control")?.Object);
        Assert.Null(StateEchoRule.Of("Conch Projectile Heavy(Clone)", "Control", "DL"));
    }

    [Fact]
    public void A_conch_projectiles_break_is_the_scene_hosts() {
        // Coral_11 on 5e317c34 (run 2026-12-07_023101-sweep-pair5, host first): each game's own copy broke on its own
        // flight, and its Break's DoCameraShake (Enemy Kill) came once more in the friend's game
        Assert.Equal(StateEchoRule.Kind.Lead, StateEchoRule.Of("Conch Projectile(Clone)", "Control", "Break")?.Kind);
        Assert.Null(StateEchoRule.Of("Conch Projectile(Clone)", "Control", "Recycle"));  // its return to the pool is its own
    }

    [Fact]
    public void The_golems_floor_break_is_sent_by_the_scene_hosts_golem_alone() {
        // Bone_East_08 (runs 2026-12-07_021625-sweep-pair2 and _032707-sweep-pair5): his Control's Break Floor sends PLAT
        // BREAK to his two chosen platforms and BOB to Lava Plats; the following game's own golem bobbed (2) and (3) in
        // the frame the scene host's break of them arrived, one extra lavaplatform_land (2 of 11 runs)
        var echo = StateEchoRule.Of("song_golem(Clone)", "Control", "Break Floor");
        Assert.Equal(StateEchoRule.Kind.HostOnly, echo?.Kind);
        Assert.True(StateEchoRule.Silences(echo!, sceneHost: false));
        Assert.False(StateEchoRule.Silences(echo!, sceneHost: true));
        Assert.False(StateEchoRule.Sends(echo, false, false, sceneHost: true));  // the platforms' own echoes carry it
        Assert.True(StateEchoRule.HostOnlyActs("SendEventByName"));
        Assert.False(StateEchoRule.HostOnlyActs("PlayAudioEvent"));  // his slam's own sound and shake stay each game's
        var lead = StateEchoRule.Of("Conch Projectile(Clone)", "Control", "Floor Impact")!;
        Assert.False(StateEchoRule.Silences(lead, sceneHost: false));  // a Lead echo mutes its sounds instead
    }

    [Fact]
    public void The_golems_swipe_dust_is_the_scene_hosts_golems_alone() {
        // Bone_East_08 (Sounds A's retest and the census run 2026-12-07_203746-sweep-pair3): his Swipe L and R send SWIPE BOB
        // to the six platforms 1.2 to 1.8 s later, and each goes Swipe Dust (Swipe Fx) then Bob. The other game's copy
        // replays the sends with the same delays, but the scene host's Bob echo comes in the same frames (+1.22, 1.31,
        // 1.50, 1.50 after the replay) and a platform in Bob takes no SWIPE BOB: Swipe Fx 10 to 13 never shown there
        foreach (var state in new[] { "Swipe L", "Swipe R" }) {
            var echo = StateEchoRule.Of("song_golem(Clone)", "Control", state);
            Assert.Equal(StateEchoRule.Kind.HostOnly, echo?.Kind);
            Assert.True(StateEchoRule.Silences(echo!, sceneHost: false));
        }

        var dust = StateEchoRule.Of("Song Golem Floor (4)", "Control", "Swipe Dust");
        Assert.Equal(StateEchoRule.Kind.State, dust?.Kind);
        Assert.True(StateEchoRule.Plays(dust!, "Idle"));
        Assert.True(StateEchoRule.Plays(dust!, "Step"));
        Assert.False(StateEchoRule.Plays(dust!, "Bob"));  // the scene host's Bob after it finds the dust's own
        Assert.Null(StateEchoRule.Of("song_golem(Clone)", "Control", "Any Swipe"));  // his own antic stays each game's
    }

    [Fact]
    public void The_skull_kings_boulder_drops_are_sent_by_the_scene_hosts_king_alone() {
        // Bonetown (Task 6's count, runs 2026-12-07_090645-sweep and _091242-sweep): his Behaviour's Double and Boulder
        // Stomp send DROP to Boulders Battle, whose Drop FSM picks a boulder near its own game's hero; the following game's
        // own Drop shook a boulder of its own pick at his first drop (host first (7), friend first (9)) before the scene
        // host's two came by the follow, an extra bone_boulder_shake_n_break in all four Bonetown rows
        foreach (var state in new[] { "Double", "Boulder Stomp" }) {
            var echo = StateEchoRule.Of("Skull King(Clone)", "Behaviour", state);
            Assert.Equal(StateEchoRule.Kind.HostOnly, echo?.Kind);
            Assert.True(StateEchoRule.Silences(echo!, sceneHost: false));
            Assert.False(StateEchoRule.Silences(echo!, sceneHost: true));
            Assert.False(StateEchoRule.Sends(echo, false, false, sceneHost: true));  // the follow carries his picks
        }
        Assert.Null(StateEchoRule.Of("Skull King(Clone)", "Behaviour", "Stomp Antic"));  // his own stomp stays each game's
        Assert.Null(StateEchoRule.Of("Skull King(Clone)", "Behaviour", "Single"));  // DROP SINGLE: its target unread
    }

    [Fact]
    public void A_lead_echos_object_is_known_from_any_state_of_its_fsm() {
        // Coral_11 rematch on 5e317c34 (run 2026-12-07_024147-sweep-pair5): the host's first projectile in the room bounced
        // at 0.33 and 0.78 s and the other game played neither: its own copy had entered no impact state yet, so it had
        // no copy to play them with; every later projectile matched
        Assert.Equal("Conch Projectile", StateEchoRule.LeadOf("Conch Projectile(Clone)", "Control")?.Object);
        Assert.Null(StateEchoRule.LeadOf("Conch Projectile(Clone)", "Audio"));
        Assert.Null(StateEchoRule.LeadOf("Song Golem Floor (2)", "Control"));  // a State echo, not a Lead
    }

    [Fact]
    public void A_lead_echo_names_the_room_not_its_pooled_objects_scene() {
        // Coral_11 on 743740e7 (run 2026-12-07_013517-sweep-pair5): the Conch Projectile lives in GlobalPool's
        // DontDestroyOnLoad scene, so its echo named that scene and every other game left it unplayed (4 of 4
        // ricochets missing there)
        var wall = StateEchoRule.Of("Conch Projectile(Clone)", "Control", "Wall Impact L")!;
        Assert.Equal("Coral_11", StateEchoRule.SentScene(wall, "DontDestroyOnLoad", "Coral_11"));
        var flea = StateEchoRule.Of("Flea Rescue Sleeping", "Call Out", "Rescue 1")!;
        Assert.Equal("Greymoor_06", StateEchoRule.SentScene(flea, "Greymoor_06", "Greymoor_06"));
        Assert.Equal("Coral_11", StateEchoRule.SentScene(wall, "Coral_11", null));  // no room known: the object's
    }

    [Fact]
    public void A_state_echo_leaves_off_what_gives_saves_holds_or_starts() {
        foreach (var type in new[] {
                     "SavedItemGetV2", "SetPlayerDataBool", "SetPlayerDataInt", "SendEventToRegister", "RunDialogue",
                     "EndDialogue", "RunFSM", "HeroTurnToFace", "CheckQuestPdSceneBool", "FaceObjectV2"
                 }) {
            Assert.True(StateEchoRule.LeavesOff(type), type);
        }

        foreach (var type in new[] {
                     "Tk2dPlayAnimation", "Tk2dPlayAnimationWithEvents", "PlayAudioEvent", "AudioPlaySimple", "FlipScale",
                     "AnimatePositionBy", "EaseFloat", "SetPosition", "PlayParticleEmitter", "SendEventByName", "Wait"
                 }) {
            Assert.False(StateEchoRule.LeavesOff(type), type);
        }
    }

    [Fact]
    public void The_crafting_tables_gone_is_echoed_to_a_table_still_out() {
        // probe_craft_pickup (0.5 World B, NOTES 718): the crafter's Craft Pickup went End to Gone, the other game's
        // stayed in Idle until the room loaded again (Hang_09)
        var gone = StateEchoRule.Of("Craft Pickup", "FSM", "Gone");
        Assert.Equal(StateEchoRule.Kind.State, gone?.Kind);
        Assert.True(StateEchoRule.Plays(gone!, "Idle"));
        Assert.False(StateEchoRule.Plays(gone!, "Prompt"));  // a player at its prompt keeps their own answer
        Assert.Null(StateEchoRule.Of("Craft Pickup", "FSM", "Craft"));  // the crafter's cutscene is its own
        Assert.True(StateEchoRule.Watches("FSM"));  // its game's state entries are looked at (was four names only)
        Assert.True(StateEchoRule.Watches("Control"));
        Assert.False(StateEchoRule.Watches("Vine Cut"));
        Assert.True(StateEchoRule.Watches("FSM", "Craft Pickup"));
        Assert.True(StateEchoRule.Watches("Control", "Song Golem Floor (3)"));  // a copy's " (n)"
        Assert.True(StateEchoRule.Watches("Control", "Conch Projectile(Clone)"));  // a pool's "(Clone)"
        // the other FSMs named FSM, Control or Dialogue in a room (Aqueduct_05 holds 70 FSMs named FSM or Behaviour, 95
        // named Control, Dialogue, Call Out or Boss AI): a second hash lookup, no scan of the rows
        Assert.False(StateEchoRule.Watches("FSM", "Breakable Wall"));
        Assert.False(StateEchoRule.Watches("Control", "Craft Pickup"));
    }

    [Fact]
    public void A_sounds_echo_plays_the_sound_actions_only() {
        Assert.True(StateEchoRule.IsSound("AudioPlayerOneShot"));
        Assert.True(StateEchoRule.IsSound("PlayAudioEvent"));
        Assert.False(StateEchoRule.IsSound("SendEventByName"));  // the director's commands to the copied Drillers
        Assert.False(StateEchoRule.IsSound("Wait"));
    }

    [Fact]
    public void Only_the_spas_show_a_burst_at_the_senders_hero() {
        // (0.7.1 sounds A, NOTES 3120) the spa's Do Effect? burst and flash: the other player saw neither
        var spa = StateEchoRule.Of("Spa Region", "Heal HP", "Do Effect?")!;
        Assert.Equal("Spa Heal HP Burst", spa.Burst);
        Assert.True(StateEchoRule.ShowsBurst(spa));
        Assert.True(StateEchoRule.ShowsBurst(StateEchoRule.Of("Spa Region (1)", "Heal HP", "Do Effect?")!));  // Song_10's second
        // the Conchflies' director's screams have no burst; a State echo never shows one
        Assert.False(StateEchoRule.ShowsBurst(StateEchoRule.Of("Boss Scene", "Boss AI", "Double V")!));
        Assert.False(StateEchoRule.ShowsBurst(spa with { Kind = StateEchoRule.Kind.State }));
    }
    [Fact]
    public void The_moss_druids_talk_and_brew_play_her_own_clips_in_the_other_game() {
        // (0.7.1 World) her Conversation Control ran in the talker's game alone: the other game's Druid stood in Idle
        var druid = StateEchoRule.Of("Moss Creep NPC", "Conversation Control", "Turn")!;
        Assert.Equal(StateEchoRule.Kind.Scene, druid.Kind);
        Assert.Same(druid, StateEchoRule.Of("Moss Creep NPC", "Conversation Control", "Reward 3"));
        Assert.Null(StateEchoRule.Of("Moss Creep NPC", "Conversation Control", "Meet"));
        Assert.True(StateEchoRule.Ends(druid, "Activate"));
        Assert.True(StateEchoRule.Plays(druid, "Idle"));
        Assert.False(StateEchoRule.Plays(druid, "Choice"));
        // her clips, voices, particles, flash and her mix and shake events; none of them for another Scene
        Assert.True(StateEchoRule.SceneActs("Tk2dPlayAnimationWithEvents", null, druid));
        Assert.True(StateEchoRule.SceneActs("SendEventByName", "BigShake", druid));
        Assert.True(StateEchoRule.SceneActs("SendEventByName", "MIX STOP", druid));
        Assert.False(StateEchoRule.SceneActs("SendEventByName", "RESET", druid));
        // the clips she plays on the talker's hero are never hers to play
        Assert.False(StateEchoRule.SceneActs("Tk2dPlayAnimation", null, druid));
        Assert.False(StateEchoRule.SceneActs("Tk2dPlayAnimationWait", null, druid));
        Assert.True(StateEchoRule.SceneActs("PlayAudioEvent", null, druid));
        var conductor = StateEchoRule.Of("Last Conductor NPC", "Dialogue", "Run Melody Play Prompted")!;
        Assert.False(StateEchoRule.SceneActs("Tk2dPlayAnimationWithEvents", null, conductor));
    }
}
