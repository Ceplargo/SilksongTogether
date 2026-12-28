using System;
using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class ActionEntryTests {
    private abstract class Base { public virtual void OnEnter() { } }
    private abstract class OfComponent<T> : Base {
        public override void OnEnter() => DoAction(default!);
        protected abstract void DoAction(T component);
    }
    private class Config : OfComponent<string> { protected override void DoAction(string component) { } }
    private class ConfigChild : Config;
    private class OwnEnter : OfComponent<string> {
        public override void OnEnter() { }
        protected override void DoAction(string component) { }
    }
    private class Plain : Base { public override void OnEnter() { } }

    [Theory]
    [InlineData(typeof(Config), typeof(Config), "DoAction")]       // the game's SetBoxColliderConfig
    [InlineData(typeof(ConfigChild), typeof(Config), "DoAction")]
    [InlineData(typeof(OwnEnter), typeof(OwnEnter), "OnEnter")]
    [InlineData(typeof(Plain), typeof(Plain), "OnEnter")]
    public void An_action_is_heard_where_no_other_type_shares_the_code(Type action, Type declaring, string name) {
        var entry = ActionEntry.Of(action);
        Assert.Equal((declaring, name), (entry.DeclaringType, entry.Name));
        Assert.False(entry.DeclaringType!.IsGenericType);
    }
}
