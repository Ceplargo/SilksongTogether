using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7 hits: Moorwing's crossing sickle copies clashed twice in the other games (a copy's Clasher entered again by the
// other copy's Garmond Tinker 0.04 to 0.12 s later); the scene host's pair clashes once and ends
public class ThrownContactsTests {
    [Fact]
    public void A_copys_first_contact_with_another_copy_is_taken() {
        Assert.True(ThrownContacts.Takes(true));
    }

    [Fact]
    public void The_same_pair_meeting_again_is_not() {
        Assert.False(ThrownContacts.Takes(false));
    }
}
