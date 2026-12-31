using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.6 enemies A) A late entry's catch-up (the AlreadyInScene packet) applies each entity on its own: one
/// entity's fault is logged and the rest go on. Before, an exception from one copy (Dock_04's threaded Tar Slug,
/// turned threaded at once: its renderer read failed) ended the packet's handler before the scene host was marked
/// known, so the joining game dropped every entity update of the room for the whole stay (NOTES 1232). Since 0.7.4 each player
/// already in the room too: a copy that threw left both games running the room (NOTES 4259). Unity-free.
/// </summary>
internal static class CatchUp {
    /// <summary>Applies each item; an item that throws goes to onFault, and the next one is applied.</summary>
    public static void Each<T>(IEnumerable<T> items, Action<T> apply, Action<T, Exception> onFault) {
        foreach (var item in items) {
            if (!KeepsPastAFault()) {
                apply(item);
                continue;
            }

            try {
                apply(item);
            } catch (Exception e) {
                onFault(item, e);
            }
        }
    }

    /// <summary>The twin's switch: false applies the items with no catch, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsPastAFault() => true;
}
