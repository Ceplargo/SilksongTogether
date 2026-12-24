using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.5.1 World A Task 5; the project's ruling (a), NOTES 905) Slab_16's cloakless fight gives the crest and
/// rosaries back in every game. A Slab capture (Bone_East_04c's Jailer: HeroSlabCapture.ApplyCaptured) equips the
/// Cloakless crest, keeps the player's own as PreviousCrestID and stores their rosaries and shards. The fight's intro
/// (Battle Cloakless Start Scene/Start Inspect's Attack End) gives them back in the game that runs it: its presser's.
/// In co-op both players are captured (probe_jailer_capture), and the other player kept the Cloakless crest, with no
/// tools, until its next save (GameManager.FixUpSaveState), and its stored rosaries for good (local/t5_slab_crest_red_p3_01.log).
/// Once the win is shared (slab_cloak_battle_completed) a game whose hero still wears the Cloakless crest runs that
/// Attack End's own steps. Its live check: slab_crest.
/// </summary>
internal static class SlabCrests {
    private static float _nextLook;

    /// <summary>Every 0.5 s while in a session (the client add-on): the give-back, once it is due.</summary>
    public static void Tick() {
        if (Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 0.5f;
        var pd = PlayerData.instance;
        var hero = HeroController.SilentInstance;
        if (pd == null || hero == null || !SlabCrest.Repairs(pd.slab_cloak_battle_completed, pd.CurrentCrestID) ||
            !Repairs()) return;
        // Attack End's steps: ResetPreviousCrest, PreviousCrestID "", AutoEquipCrestV2 (the player's own crest; with
        // none, the game's own fallback), RestoreTempStoredCurrency
        var own = pd.PreviousCrestID;
        var crest = ToolItemManager.GetCrestByName(own);
        ToolItemManager.ResetPreviousCrest();
        pd.PreviousCrestID = string.Empty;
        ToolItemManager.AutoEquip(crest, markTemp: false, removeTools: true);
        hero.RestoreTempStoredCurrency();
        Debug.Log($"[BossRule] The Slab's cloakless fight was won in the room: the crest {own} and the stored " +
                  $"rosaries given back here (now {pd.CurrentCrestID}, {pd.geo} rosaries)");
    }

    /// <summary>The room whose Event Control picks the fight by the crest worn (Init's CheckIfCrestEquipped).</summary>
    private const string Room = "Slab_16";

    /// <summary>Whether this game is in a session (the scene host's or not); set from ArenaWins'.</summary>
    private static bool InSession() => ArenaWins.SceneHost?.Invoke() == true || ArenaWins.NotSceneHost?.Invoke() == true;

    /// <summary>
    /// (ruling (b)) Prefix on <c>CheckIfCrestEquipped.IsTrue</c>: in Slab_16's Event Control's Init (the room's load,
    /// before it picks the fight), a game in a session whose hero came back mid cloakless fight puts the Cloakless crest
    /// back first, as the game's own save would have (PlayerData.OnBeforeSave's swap), so it meets the cloakless fight
    /// again, as the other player fights on. Never throws, which would skip the check.
    /// </summary>
    public static void EntryPrefix(HutongGames.PlayMaker.FsmStateAction __instance) {
        try {
            var pd = PlayerData.instance;
            if (pd == null || __instance.Fsm?.ActiveStateName != "Init" || __instance.Owner?.name != "Event Control" ||
                GameManager.SilentInstance?.sceneName != Room || !InSession() ||
                !SlabCrest.SwapsAtEntry(pd.slab_cloak_battle_completed, pd.CurrentCrestID, pd.PreviousCrestID) ||
                !SwapsAtEntry()) return;
            (pd.CurrentCrestID, pd.PreviousCrestID) = (pd.PreviousCrestID, pd.CurrentCrestID);
            ToolItemManager.SendEquippedChangedEvent(force: true);
            Debug.Log($"[BossRule] Back in {Room} mid cloakless fight: the Cloakless crest put back, as the game's own " +
                      $"save does (the player's own {pd.PreviousCrestID} kept)");
        } catch (System.Exception e) {
            Debug.Log($"[BossRule] The Slab's entry crest was not put back: {e.Message}");
        }
    }

    /// <summary>The switch slab_rejoin's twin turns off (a skipped bool method returns false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SwapsAtEntry() => true;

    /// <summary>The switch slab_crest's twin turns off (a skipped bool method returns false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Repairs() => true;
}
