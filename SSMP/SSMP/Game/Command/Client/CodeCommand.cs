using SSMP.Api.Command;
using SSMP.Api.Command.Client;
using SSMP.Ui;
using UnityEngine;

namespace SSMP.Game.Command.Client;

/// <summary>
/// (coop) Command that shows the invite code of the game we host again, and copies it.
/// </summary>
internal class CodeCommand : IClientCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/code";

    /// <inheritdoc />
    public string[] Aliases => [];

    /// <inheritdoc />
    public string Description => "Show and copy the invite code of the game you host.";

    /// <inheritdoc />
    public void Execute(string[] arguments) => Show();

    /// <summary>
    /// Shows the hosted game's code in the chat and copies it, so it can be pasted to a friend.
    /// </summary>
    internal static void Show() {
        if (SteamManager.HostedCode is not { } code) {
            UiManager.InternalChatBox.AddMessage(
                "This game has no invite code. The host gets one from the Invite code tab."
            );
            return;
        }

        GUIUtility.systemCopyBuffer = code;
        UiManager.InternalChatBox.AddMessage(
            $"Invite code: <color=lime>{code}</color> (copied). Only give it to people you trust. /code shows it again."
        );
    }
}
