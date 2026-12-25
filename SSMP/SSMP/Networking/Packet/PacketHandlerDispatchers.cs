using System;
using System.Diagnostics;
using SSMP.Game.Client.Entity.Action;
using SSMP.Util;

namespace SSMP.Networking.Packet;

/// <summary>
/// Implementation of packet handler dispatcher to immediately invoke the handler directly for the server-side.
/// </summary>
internal class ServerPacketHandlerRegistryDispatcher : IPacketHandlerRegistryDispatcher {
    /// <inheritdoc/>
    public bool LogsMissing => true;

    /// <summary>
    /// Publicly accessible static instance, since instances can not vary.
    /// </summary>
    public static readonly ServerPacketHandlerRegistryDispatcher Instance = new();

    /// <summary>
    /// Private constructor to prevent access outside of static instance.
    /// </summary>
    private ServerPacketHandlerRegistryDispatcher() {
    }

    /// <inheritdoc/>
    public void Dispatch(Action action) {
        action.Invoke();
    }
}

/// <summary>
/// Implementation of packet handler dispatcher to invoke the handler on Unity's main thread.
/// </summary>
internal class ClientPacketHandlerRegistryDispatcher : IPacketHandlerRegistryDispatcher {
    /// <summary>
    /// (coop, 0.7.2) Whether the game's client is in a server now (set by its NetClient).
    /// </summary>
    public Func<bool> Connected { private get; set; } = () => true;

    /// <inheritdoc/>
    public bool LogsMissing => Connected();

    /// <summary>
    /// Publicly accessible static instance, since instances can not vary.
    /// </summary>
    public static readonly ClientPacketHandlerRegistryDispatcher Instance = new();

    /// <summary>
    /// Private constructor to prevent access outside of static instance.
    /// </summary>
    private ClientPacketHandlerRegistryDispatcher() {
    }
    
    /// <inheritdoc/>
    public void Dispatch(Action action) {
        // (coop, 0.7 hits) when it came, read here on the network thread: a freeze's backlog knows its wait (StaleSwitches)
        var came = Stopwatch.GetTimestamp();
        ThreadUtil.RunActionOnMainThread(() => {
            StaleSwitches.Applying(came);
            try {
                action.Invoke();
            } finally {
                StaleSwitches.Applying(0);
            }
        });
    }
}
