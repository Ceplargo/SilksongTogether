using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (0.7.1 hits, NOTES 3144) What a friend wears, kept in the host's mod save as one value of the friend's own: every
/// crest's slots (the tool in each, and whether it is opened: a Memory Locket is spent on that) and the floating slots.
/// Only a crest's IsUnlocked was kept, so a friend came back with empty slots, and with a slot a locket had opened shut.
/// It travels and is stored under ExtraToolEquips' index. Free of Unity types; the game's side is Loadout.Hook.cs.
/// </summary>
internal static partial class Loadout {
    /// <summary>The PlayerData field whose save index carries the loadout.</summary>
    public const string FieldName = "ExtraToolEquips";

    private const byte Version = 1;

    /// <summary>A slot: the tool in it ("" for none) and whether it is opened.</summary>
    public readonly record struct Slot(string Tool, bool Open);

    /// <summary>The loadout as bytes: the crests' slots, then the floating ones, each by name.</summary>
    public static byte[] Encode(IReadOnlyDictionary<string, List<Slot>> crests, IReadOnlyDictionary<string, Slot> floating) {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Version);
        WriteCrests(crests);
        WriteCrests(floating.ToDictionary(p => p.Key, p => new List<Slot> { p.Value }));
        writer.Flush();
        return stream.ToArray();

        void WriteCrests(IEnumerable<KeyValuePair<string, List<Slot>>> entries) {
            var sorted = entries.OrderBy(p => p.Key, StringComparer.Ordinal).ToList();
            writer.Write((ushort) sorted.Count);
            foreach (var (name, slots) in sorted) {
                writer.Write(name);
                writer.Write((byte) slots.Count);
                foreach (var slot in slots) {
                    writer.Write(slot.Tool);
                    writer.Write(slot.Open);
                }
            }
        }
    }

    /// <summary>Reads <see cref="Encode"/>; throws on bytes it did not write.</summary>
    public static (Dictionary<string, List<Slot>> Crests, Dictionary<string, Slot> Floating) Decode(byte[] data) {
        using var reader = new BinaryReader(new MemoryStream(data));
        if (reader.ReadByte() is var version && version != Version) {
            throw new InvalidDataException($"A loadout of version {version}");
        }

        return (ReadCrests(), ReadCrests().ToDictionary(p => p.Key, p => p.Value.Single()));

        Dictionary<string, List<Slot>> ReadCrests() {
            var entries = new Dictionary<string, List<Slot>>();
            for (var left = reader.ReadUInt16(); left > 0; left--) {
                var name = reader.ReadString();
                var slots = new List<Slot>();
                for (var count = reader.ReadByte(); count > 0; count--) {
                    slots.Add(new Slot(reader.ReadString(), reader.ReadBoolean()));
                }

                entries[name] = slots;
            }

            return entries;
        }
    }

    /// <summary>
    /// A crest's kept slots on the crest as this game has it: as many slots as it has (one the kept list lacks stays as
    /// it is), a tool only where it fits, once.
    /// </summary>
    public static List<Slot> Fit(IReadOnlyList<Slot> kept, IReadOnlyList<Slot> now, Func<string, int, bool> fits) {
        var used = new HashSet<string>();
        return now.Select((own, i) => {
            var slot = i < kept.Count ? kept[i] : own;
            return slot.Tool.Length == 0 || fits(slot.Tool, i) && used.Add(slot.Tool) ? slot : slot with { Tool = "" };
        }).ToList();
    }

    /// <summary>
    /// Whether a worn-crest value stays unsent: while the crest is one the game lends (the Red Memory's), its own save
    /// keeps the crest worn before.
    /// </summary>
    public static bool StaysHome(string field, bool crestIsLent) =>
        crestIsLent && (field is "CurrentCrestID" or "PreviousCrestID");
}

/// <summary>
/// (0.7.1 hits) When a friend's game sends its loadout: only after the join's was put on, only from the PlayerData that
/// got it (the menu's new one is empty), and only when it changed. An emptied loadout is a change like any other.
/// </summary>
internal class LoadoutWatch {
    private object? _of;
    private byte[]? _last;

    /// <summary>The join's loadout is on, or the save has none: later changes of this PlayerData go out.</summary>
    public void Joined(object playerData, byte[] now) => (_of, _last) = (playerData, now);

    /// <summary>The session ended: nothing goes out until the next join.</summary>
    public void Left() => (_of, _last) = (null, null);

    /// <summary>The loadout to send, or null.</summary>
    public byte[]? Change(object playerData, Func<byte[]> read) {
        if (_last == null || !ReferenceEquals(_of, playerData) || read() is var now && now.SequenceEqual(_last)) {
            return null;
        }

        return _last = now;
    }
}

/// <summary>
/// (0.7.1 hits) A friend's new loadout is written to disk only once the host's own game has the changes sent before it.
/// A spent Memory Locket is counted in the host's save, the slot it opened in the friends' file; a save between the
/// two arrivals would keep the slot and give the locket back. Until then the file gets the loadout from before.
/// </summary>
internal class LoadoutHolds {
    private readonly Dictionary<string, (byte[]? Before, int Number)> _held = new();
    private int _number;

    /// <summary>A friend's loadout is about to be replaced.</summary>
    /// <returns>The number the host's game answers with (<see cref="Settle"/>).</returns>
    public int Hold(string authKey, byte[]? before) {
        _held[authKey] = (_held.TryGetValue(authKey, out var held) ? held.Before : before, ++_number);
        return _number;
    }

    /// <summary>The host's game has everything sent before this number.</summary>
    public void Settle(int number) {
        foreach (var authKey in _held.Where(p => p.Value.Number <= number).Select(p => p.Key).ToList()) {
            _held.Remove(authKey);
        }
    }

    /// <summary>The players' stores as they go to disk; the given ones are not changed.</summary>
    public Dictionary<string, Dictionary<ushort, byte[]>> ForDisk(Dictionary<string, Dictionary<ushort, byte[]>> stores, ushort index) =>
        stores.ToDictionary(p => p.Key, p => {
            if (!_held.TryGetValue(p.Key, out var held)) return p.Value;
            var store = new Dictionary<ushort, byte[]>(p.Value);
            if (held.Before == null) store.Remove(index);
            else store[index] = held.Before;
            return store;
        });
}
