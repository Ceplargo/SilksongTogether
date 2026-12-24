using System.Collections;
using System.Collections.Generic;
using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class HitBurstTests {
    [Fact]
    public void A_single_hit_comes_back_as_sent() {
        var kinds = HitBurst.Of(1, 0, 0, 0, 0, true, false, true, false);
        Assert.Equal(HitBurst.Kinds.Single | HitBurst.Kinds.Wound | HitBurst.Kinds.TakeHit, HitBurst.Read(HitBurst.Info(kinds)));
    }

    [Fact]
    public void A_double_flame_hit_keeps_its_own_kinds() {
        var kinds = HitBurst.Of(0, 1, 0, 1, 1, false, true, true, false);
        Assert.Equal(HitBurst.Kinds.Double | HitBurst.Kinds.DoubleFlame | HitBurst.Kinds.AfterFlame | HitBurst.Kinds.WoundHeavy |
                     HitBurst.Kinds.TakeHit,
            HitBurst.Read(HitBurst.Info(kinds)));
    }

    [Fact]
    public void Frost_damage_is_its_own_kind() =>
        Assert.Equal(HitBurst.Kinds.Frost | HitBurst.Kinds.TakeHit,
            HitBurst.Read(HitBurst.Info(HitBurst.Of(0, 0, 0, 0, 0, false, false, true, true))));

    [Fact]
    public void A_hit_that_did_not_land_sends_nothing() =>
        Assert.Null(HitBurst.Info(HitBurst.Of(0, 0, 0, 0, 0, false, false, false, false)));

    /// <summary>The pool's list, which counts its walks.</summary>
    private sealed class Pool(params object[] of) : IEnumerable<object> {
        public int Walks;

        public IEnumerator<object> GetEnumerator() {
            Walks++;
            return ((IEnumerable<object>) of).GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public void All_prefabs_are_counted_in_one_walk_of_the_pool() {
        object single = new(), flame = new(), lava = new();
        var pool = new Pool(single, new object(), lava, single);
        Assert.Equal([2, 0, 0, 1, 2], HitBurst.Counts(pool, [single, flame, null, lava, single]));
        Assert.Equal(1, pool.Walks);
    }

    [Theory]
    [InlineData(false, true, true)] // a hero already hit, still in the enemy's box
    [InlineData(true, true, false)]
    [InlineData(false, false, false)] // a hazard can land on an invulnerable hero
    public void Only_an_enemys_hit_on_a_hero_who_cannot_take_it_is_refused(bool can, bool enemy, bool refused) =>
        Assert.Equal(refused, HitBurst.Refused(can, enemy));

    [Fact]
    public void A_hazard_death_comes_back_as_sent() {
        var info = HitBurst.Info(HitBurst.Kinds.Wound, 4, -0.7071f, true);
        Assert.Equal(HitBurst.Kinds.Wound, HitBurst.Read(info));
        var death = HitBurst.ReadDeath(info);
        Assert.NotNull(death);
        Assert.Equal(4, death!.Value.death);
        Assert.Equal(-0.7071f, death.Value.angle, 3);
        Assert.True(death.Value.flipped);
    }

    [Fact]
    public void A_hazard_death_alone_is_sent() =>
        Assert.Equal(4, HitBurst.ReadDeath(HitBurst.Info(HitBurst.Kinds.None, 4, 0f, false))!.Value.death);

    [Fact]
    public void A_hit_without_a_death_reads_none() =>
        Assert.Null(HitBurst.ReadDeath(HitBurst.Info(HitBurst.Kinds.Single, 0, 0f, false)));

    [Fact]
    public void A_copys_prefab_shakes_nothing_in_its_first_frames() {
        Assert.True(HitBurst.CopysShake(100, 100));
        Assert.True(HitBurst.CopysShake(100, 100 + HitBurst.ShakeFrames));
    }

    [Fact]
    public void A_pooled_prefab_used_again_later_shakes_as_its_own() {
        Assert.False(HitBurst.CopysShake(100, 101 + HitBurst.ShakeFrames));
        Assert.False(HitBurst.CopysShake(100, 99));
    }

    [Theory]
    [InlineData("SendEventToRegister")]  // LAVA DEATH, KNIGHT SPIKE HIT: the room's lava platform, the rising lava
    [InlineData("SendEventByName")]      // HAZARD DAMAGE to this game's own hero
    [InlineData("DamageHeroDirectly")]   // zap: a health point from this game's own hero
    [InlineData("SendMessage")]          // GameManager's freeze
    [InlineData("CallMethodProper")]     // GameManager.SaveLevelState
    [InlineData("DoCameraShake")]
    [InlineData("ScreenFlash")]
    [InlineData("SetScale")]             // turned by this game's own hero
    [InlineData("SomeActionAddedLater")]
    public void A_copys_death_object_acts_on_nothing_but_itself(string action) =>
        Assert.False(HitBurst.KeepsDeathPart(action));

    [Theory]
    [InlineData("Tk2dPlayAnimation")]
    [InlineData("PlayParticleEmitterChildren")]
    [InlineData("SetVelocityAsAngle")]
    [InlineData("PlayAudioEvent")]
    [InlineData("NextFrameEvent")]
    [InlineData("RecycleSelf")]
    public void A_copys_death_object_keeps_its_picture_and_sound(string action) =>
        Assert.True(HitBurst.KeepsDeathPart(action));

    [Fact]
    public void Another_effects_info_is_not_read() => Assert.Equal(HitBurst.Kinds.None, HitBurst.Read([1, 2, 3]));
}
