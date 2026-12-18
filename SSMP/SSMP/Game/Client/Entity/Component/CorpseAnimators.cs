using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 hits Task 7b, E4) Corpses whose Animators always animate, in every game: a Tar Slug's exploding corpse
/// (Corpse Tar Slug Expl) has a CullCompletely Animator, so off a game's camera its blast held its frame with its damage
/// box on, about 4.2 s, and finished only when a camera came (NOTES 144). Each game's blast now goes off and ends on its
/// own clock from the death, on camera or not; the scene host's death starts every game's. A change from the game alone
/// (the owner's eight, E4). Unity-free, so it is tested without the game.
/// </summary>
internal static class CorpseAnimators {
    /// <summary>The corpses that always animate, by name.</summary>
    private static readonly HashSet<string> Kinds = ["Corpse Tar Slug Expl"];

    /// <summary>Whether a corpse of this name always animates.</summary>
    public static bool Runs(string name) => Kinds.Contains(name.Replace("(Clone)", "").Trim()) && KeepsRunning();

    /// <summary>The switch tar_blast's twin turns off (a skipped bool method returns false): culled as in the game
    /// alone.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsRunning() => true;
}
