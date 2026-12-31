using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.4) What a scene followed by a game that keeps its hero (cutscenes.json's <c>room_part</c>: the broken Second
/// Sentinel given her heart) leaves out there, as it is the other player's alone: the talk's box and title, the
/// animations on the hero and the talk's camera. The rest plays: she wakes, bows and leaves on this screen too.
/// </summary>
internal static class RoomPart {
    /// <summary>Not inlined: heart_given+own's twin skips it (it then reads false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool LeavesOut() => true;

    /// <summary>This game's script is about to follow: the other player's own steps go, and a talk this player has open
    /// with it ends, a question answered no (closing the box alone gives its last answer again, a yes too: OpenScreens).
    /// The talk gives the hero back here: the script's own end of a talk that would has been left behind, and the player
    /// stood held until she had bowed and talked (17.7 s).</summary>
    public static void Take(PlayMakerFSM fsm) {
        if (InteractManager.BlockingInteractable is { } talk && talk != null && talk.transform.IsChildOf(fsm.transform)) {
            OpenScreens.AnswerNo();
            (talk as PlayMakerNPC)?.CloseDialogueBox(returnControl: true, returnHud: true, null);
        }

        if (!LeavesOut()) return;
        foreach (var action in fsm.FsmStates.SelectMany(s => s.Actions)) {
            var owner = action.GetType().GetField("gameObject")?.GetValue(action) as FsmOwnerDefault;
            var target = owner?.OwnerOption == OwnerDefaultOption.SpecifyGameObject ? owner.GameObject?.Name : null;
            if (CutsceneCatalog.IsGivers(action.GetType().Name, target)) action.Enabled = false;
        }
    }
}
