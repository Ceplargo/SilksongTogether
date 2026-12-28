using System.Collections.Generic;
using SSMP.Internals;
using SSMP.Networking;
using SSMP.Networking.Packet.Data;
using Xunit;

namespace SSMP.Tests;

/// <summary>(0.7.3) What goes again for a lost crest or targetable change.</summary>
public class LatestSettingsTests {
    private static readonly HashSet<PlayerSettingUpdateType> Crest = [PlayerSettingUpdateType.Crest];

    private static LatestSettings<ushort>.Change Wears(CrestType crest) => new(null, null, crest, null);

    [Fact]
    public void A_lost_change_goes_again() {
        var latest = new LatestSettings<ushort>();
        latest.Note(1, Wears(CrestType.Reaper));
        Assert.Equal(Wears(CrestType.Reaper), latest.Again(1, Crest));
    }

    // the first change is lost, the second came: the first must not put the old crest back
    [Fact]
    public void The_newest_value_goes_not_the_lost_one() {
        var latest = new LatestSettings<ushort>();
        latest.Note(1, Wears(CrestType.Reaper));
        latest.Note(1, Wears(CrestType.Witch));
        Assert.Equal(Wears(CrestType.Witch), latest.Again(1, Crest));
    }

    [Fact]
    public void Only_the_lost_kinds_go_and_only_that_players() {
        var latest = new LatestSettings<ushort>();
        latest.Note(1, new(null, null, CrestType.Reaper, null));
        latest.Note(1, new(null, null, null, false));
        latest.Note(2, Wears(CrestType.Witch));
        Assert.Equal(Wears(CrestType.Reaper), latest.Again(1, Crest));
        Assert.Equal(new(null, null, null, false),
            latest.Again(1, new HashSet<PlayerSettingUpdateType> { PlayerSettingUpdateType.Targetable }));
    }

    [Fact]
    public void A_new_connection_starts_empty() {
        var latest = new LatestSettings<ushort>();
        latest.Note(1, Wears(CrestType.Reaper));
        latest.Clear();
        Assert.Equal(default, latest.Again(1, Crest));
    }

    [Fact]
    public void The_servers_change_to_the_others_goes_again_when_lost() =>
        Assert.True(new ClientPlayerSettingUpdate() is { IsReliable: true, DropReliableDataIfNewerExists: true });
}
