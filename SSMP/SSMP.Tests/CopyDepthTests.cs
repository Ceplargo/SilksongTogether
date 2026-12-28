using System;
using System.Collections.Generic;
using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class CopyDepthTests {
    [Fact]
    public void A_copy_told_its_depth_takes_the_word_not_the_originals() {
        // the Fourth Chorus: her original left at z 20 by Remeet Roar, the host's word 1.55
        Assert.Equal(1.55f, CopyDepth.Of(told: 1.55f, hasParent: false, originals: 20f));
    }

    [Fact]
    public void A_depth_that_holds_still_is_sent_again_each_second() {
        Assert.True(CopyDepth.Sends(changed: true, sinceSent: 0f));
        Assert.True(CopyDepth.Sends(changed: false, sinceSent: CopyDepth.ResendS));  // a lost or overtaken word put right
        Assert.False(CopyDepth.Sends(changed: false, sinceSent: CopyDepth.ResendS / 2));
    }

    // an enemy the game's SetZ moves half a second after it wakes, its host's game at 60 frames a second
    private static List<float> Sent(Func<float, float> depthAt, float seconds) {
        var sent = new List<float>();
        var (last, at, settled) = (depthAt(0f), float.NegativeInfinity, false);
        for (var frame = 0; frame < seconds * 60; frame++) {
            var now = frame / 60f;
            if (!CopyDepth.SendsSettling(!depthAt(now).Equals(last), now - at, ref settled)) continue;
            (last, at) = (depthAt(now), now);
            sent.Add(now);
        }
        return sent;
    }

    [Fact]
    public void An_enemy_SetZ_moves_once_sends_its_depth_three_times_and_then_nothing() {
        var sent = Sent(t => t < 0.5f ? 0f : 0.0065f, 60f);
        Assert.Equal(3, sent.Count);  // as it wakes, at the change, and that word once more
        Assert.Equal(0f, sent[0]);
        Assert.Equal(0.5f, sent[1], 2);
        Assert.Equal(0.5f + CopyDepth.ResendS, sent[2], 1);
    }

    [Fact]
    public void An_enemy_coming_in_from_the_background_sends_every_step_of_the_way() {
        var sent = Sent(t => t < 1f ? 10f - 10f * t : 0f, 10f);
        Assert.Equal(60 + 2, sent.Count);  // the first frame and 60 changes, so the copy never jumps, then the last once more
    }

    [Fact]
    public void A_copy_never_told_or_parented_takes_the_originals_as_before() {
        Assert.Equal(20f, CopyDepth.Of(told: null, hasParent: false, originals: 20f));
        Assert.Equal(0.5f, CopyDepth.Of(told: 1.55f, hasParent: true, originals: 0.5f));  // a local depth: not the word's
    }

    [Fact]
    public void An_enemy_without_a_SetZ_sends_nothing_until_its_depth_moves_then_each_step_and_the_last_once_more() {
        Assert.False(CopyDepth.StartsSettled(true));  // one with a SetZ sends its first depth
        var settled = CopyDepth.StartsSettled(false);
        var (last, sentAt, words) = (12f, -100f, 0);
        for (var i = 0; i < 60 * 10; i++) {
            var t = i / 60f;
            // still for 5 s but for a parent's rounding, then 12 to 0 in 0.4 s (24 frames), then still
            var z = t < 5f ? 12f + (i % 2) * 0.000002f : System.Math.Max(0f, 12f * (1f - (t - 5f) / 0.4f));
            if (!CopyDepth.SendsSettling(CopyDepth.Moved(last, z), t - sentAt, ref settled)) continue;
            Assert.True(t > 5f, $"a word at {t} s, before it moved");
            (last, sentAt, words) = (z, t, words + 1);
        }

        Assert.InRange(words, 24, 26);
        Assert.Equal(0f, last);
    }
}
