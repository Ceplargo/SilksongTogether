using System;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.2) The friend's side of a revive: standing beside a downed player, Up held for ReviveRule.ReviveS asks the server
/// to get them up; (0.7.3) swimming beside one who floats too. A hit, letting go or walking away starts it again. The silk goes when the server says yes.
/// </summary>
internal sealed class ReviveHelp(Action<string, ushort> send) {
    private const float AnswerS = 2f;  // no new hold while the server's answer to the last one is on its way
    private readonly HoldTimer _hold = new(ReviveRule.ReviveS);
    private ushort _friend;
    private int _health;
    private float _askedUntil;

    /// <summary>(0.7.4) The player this one is getting up now, null while no hold runs.</summary>
    public ushort? Helped => _hold.Held > 0f ? _friend : null;

    /// <summary>One frame; friend: the downed player beside this hero, if any.</summary>
    public void Tick(IClientPlayer? friend, string scene) {
        var hero = HeroController.SilentInstance;
        var data = PlayerData.instance;
        if (hero == null || data == null) return;
        var health = data.health + data.healthBlue;
        var hit = health < _health;
        _health = health;
        if (friend?.PlayerObject == null || Time.unscaledTime < _askedUntil) {
            _hold.Step(false, 0f);
            return;
        }

        if (friend.Id != _friend) _hold.Step(false, 0f);  // another one now: the hold starts again
        _friend = friend.Id;
        var pays = data.silk >= SilkSpool.BindCost;
        // Up beside them is the revive's: no bench or door under them takes it
        if (pays) InteractManager.SetEnabledDelay(0.1f);
        var up = GameManager.instance.inputHandler.inputActions.Up.IsPressed;
        if (_hold.Step(ReviveRule.GetsUp() && pays && up && !hit && (hero.CanInteract() || hero.cState.swimming), Time.deltaTime)) {
            _askedUntil = Time.unscaledTime + AnswerS;
            send(scene, friend.Id);
        }

        ReviveSign.Show(friend.PlayerObject.transform, !pays ? "Not enough silk to revive"
            : _hold.Held > 0f ? $"Reviving {Mathf.CeilToInt(ReviveRule.ReviveS - _hold.Held)}" : "Hold Up to revive");
    }

    /// <summary>The server got them up for this player: one Bind's silk.</summary>
    public void Pay() {
        _askedUntil = 0f;
        var silk = PlayerData.instance.silk;
        HeroController.instance.TakeSilk((int) Math.Min(silk, SilkSpool.BindCost));
        Debug.Log($"[BossRule] Revived a friend: silk {silk} to {PlayerData.instance.silk}");
    }
}
