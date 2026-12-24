using System;
using SSMP.Util;
using Xunit;

namespace SSMP.Tests;

public class FrameStepTests {
    private event Action? Update;

    [Fact]
    public void It_runs_each_frame_while_its_object_is_there() {
        var ran = 0;
        Update += FrameStep.Until(() => false, () => ran++, s => Update -= s);
        for (var frame = 0; frame < 3; frame++) Update?.Invoke();
        Assert.Equal(3, ran);
        Assert.NotNull(Update);
    }

    [Fact]
    public void It_takes_itself_off_once_its_object_is_gone_and_never_touches_it() {
        var (gone, ran) = (false, 0);
        Update += FrameStep.Until(() => gone, () => ran++, s => Update -= s);
        Update?.Invoke();
        gone = true;
        Update?.Invoke();
        Assert.Equal(1, ran);
        Assert.Null(Update);
    }

    [Fact]
    public void Its_state_s_end_takes_it_off_too() {
        var step = FrameStep.Until(() => false, () => { }, s => Update -= s);
        Update += step;
        Update -= step;
        Assert.Null(Update);
    }
}
