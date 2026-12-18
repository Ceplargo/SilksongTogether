namespace SSMP.Game.Client.Entity;

/// <summary>(coop, 0.7 hits) One damager box's state in the scene host's damager update.</summary>
internal struct DamageBox {
    public byte Dealt;
    public bool Active, Enabled;

    /// <summary>The box's on count and terrain thunk count (ShortBox.LostOn, ThunkCounts).</summary>
    public byte OnCount, Thunks;

    /// <summary>The last thunk's place, sent when the thunk count rose since the last send.</summary>
    public bool Placed;
    public float ThunkX, ThunkY;

    /// <summary>(NOTES 2156) Sent once, with the update after the box came on: a replayed ActivateGameObject the scene
    /// host sent turned it on, so the copy's switch-on waits for that replay (SwitchOnWait).</summary>
    public bool Carried;
}

/// <summary>(coop, 0.7 hits) The damager update's per-box wire form, a byte at a time: its damage, a flags byte, its on
/// and thunk counts, then the thunk's place when placed.</summary>
internal static class DamageBoxWire {
    private const byte Active = 1, Enabled = 2, Placed = 4, Carried = 8;

    public static void Write(System.Action<byte> write, DamageBox box) {
        write(box.Dealt);
        write((byte) ((box.Active ? Active : 0) | (box.Enabled ? Enabled : 0) | (box.Placed ? Placed : 0) |
                      (box.Carried ? Carried : 0)));
        write(box.OnCount);
        write(box.Thunks);
        if (!box.Placed) return;
        foreach (var b in System.BitConverter.GetBytes(box.ThunkX)) write(b);
        foreach (var b in System.BitConverter.GetBytes(box.ThunkY)) write(b);
    }

    public static DamageBox Read(System.Func<byte> read) {
        var dealt = read();
        var flags = read();
        var box = new DamageBox {
            Dealt = dealt, Active = (flags & Active) != 0, Enabled = (flags & Enabled) != 0, OnCount = read(),
            Thunks = read(), Placed = (flags & Placed) != 0, Carried = (flags & Carried) != 0
        };
        if (!box.Placed) return box;
        box.ThunkX = Float(read);
        box.ThunkY = Float(read);
        return box;
    }

    private static float Float(System.Func<byte> read) =>
        System.BitConverter.ToSingle([read(), read(), read(), read()], 0);
}
