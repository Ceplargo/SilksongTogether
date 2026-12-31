using System;
using System.Collections;
using SSMP.Game;
using SSMP.Game.Command.Client;
using SSMP.Game.Server;
using SSMP.Game.Settings;
using SSMP.Networking;
using SSMP.Networking.Client;
using SSMP.Ui.Component;
using Steamworks;
using SSMP.Networking.Transport.Common;
using SSMP.Ui.Util;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

// ReSharper disable ObjectCreationAsStatement

namespace SSMP.Ui;

/// <summary>
/// Manages the multiplayer connection interface with tabbed navigation for invite code, Steam, and Direct IP connections.
/// </summary>
internal class ConnectInterface {
    #region Layout Constants

    /// <summary>
    /// Horizontal indentation for text labels relative to the panel edge.
    /// </summary>
    private const float TextIndentWidth = 5f;

    /// <summary>
    /// Default width for content elements like input fields and buttons.
    /// </summary>
    private const float ContentWidth = 360f;

    /// <summary>
    /// Standard height for input fields and buttons.
    /// </summary>
    private const float UniformHeight = 50f;

    /// <summary>
    /// Initial X position for the UI panel (centered at 1920x1080).
    /// </summary>
    private const float InitialX = 960f;

    /// <summary>
    /// Initial Y position for the UI panel.
    /// </summary>
    private const float InitialY = 850f;

    // Header dimensions

    /// <summary>
    /// Width of the "MULTIPLAYER" header text.
    /// </summary>
    private const float HeaderWidth = 400f;

    /// <summary>
    /// Height of the "MULTIPLAYER" header text.
    /// </summary>
    private const float HeaderHeight = 40f;

    /// <summary>
    /// Spacing between the header and the glowing notch.
    /// </summary>
    private const float HeaderToNotchSpacing = 45f;

    /// <summary>
    /// Spacing between the glowing notch and the main panel.
    /// </summary>
    private const float NotchToPanelSpacing = 35f;

    // Panel and element spacing

    /// <summary>
    /// Padding at the top of the background panel.
    /// </summary>
    private const float PanelPaddingTop = 35f;

    /// <summary>
    /// Standard height for text labels.
    /// </summary>
    private const float LabelHeight = 20f;

    /// <summary>
    /// Spacing between a label and its associated input field.
    /// </summary>
    private const float LabelToInputSpacing = 38f;

    /// <summary>
    /// Spacing between consecutive input fields.
    /// </summary>
    private const float InputSpacing = 30f;

    // Tab configuration

    /// <summary>
    /// Width of each tab button.
    /// </summary>
    private const float TabButtonWidth = 150f;

    /// <summary>
    /// Vertical spacing reserved for the tab row.
    /// </summary>
    private const float TabSpacing = 60f;

    // Content-specific spacing

    /// <summary>
    /// Height allocated for description text blocks.
    /// </summary>
    private const float DescriptionHeight = 40f;

    /// <summary>
    /// Spacing for the "JOIN SESSION" header.
    /// </summary>
    private const float JoinHeaderSpacing = 45f;

    /// <summary>
    /// Spacing for the join session description text.
    /// </summary>
    private const float JoinDescSpacing = 55f;

    /// <summary>
    /// Spacing for the Lobby ID label.
    /// </summary>
    private const float LobbyIdLabelSpacing = 42f;

    /// <summary>
    /// Spacing for simple text messages in the Steam tab.
    /// </summary>
    private const float SteamTextSpacing = 40f;

    /// <summary>
    /// Spacing between buttons in the Steam tab.
    /// </summary>
    private const float SteamButtonSpacing = 10f;

    /// <summary>
    /// Spacing for the Server Address label.
    /// </summary>
    private const float ServerAddressLabelSpacing = 44f;

    /// <summary>
    /// Spacing between Server Address input and the next element.
    /// </summary>
    private const float ServerAddressInputSpacing = 12f;

    /// <summary>
    /// Spacing for the Port label.
    /// </summary>
    private const float PortLabelSpacing = 38f;

    /// <summary>
    /// Y-offset for the feedback/error text relative to the content area.
    /// </summary>
    private const float FeedbackTextOffset = 310f;

    /// <summary>
    /// Height of the bottom feedback area so longer messages can wrap cleanly.
    /// </summary>
    private const float FeedbackTextHeight = 72f;

    /// <summary>
    /// (coop, 0.7.4) From the panel's bottom edge down to the middle of the BACK button: outside the panel, clear of the
    /// feedback text and the lobby settings.
    /// </summary>
    private const float BackButtonSpacing = 40f;

    #endregion

    #region UI Text Constants

    /// <summary>
    /// Text displayed on buttons while a connection is being attempted.
    /// </summary>
    private const string ConnectingText = "Connecting...";

    /// <summary>
    /// Main title text for the multiplayer interface.
    /// </summary>
    private const string HeaderText = "M U L T I P L A Y E R";

    /// <summary>
    /// Label text for the player identification section.
    /// </summary>
    private const string IdentityLabelText = "Identity";

    /// <summary>
    /// Placeholder text for the username input field.
    /// </summary>
    private const string UsernamePlaceholder = "Enter Username";

    // Tab names

    /// <summary>
    /// Label for the Invite code tab.
    /// </summary>
    private const string CodeTabText = "Invite code";

    /// <summary>
    /// Label for the Steam tab.
    /// </summary>
    private const string SteamTabText = "Steam";

    /// <summary>
    /// Label for the Direct IP tab.
    /// </summary>
    private const string DirectIpTabText = "Direct IP";

    // Invite code tab

    /// <summary>
    /// Header text for the Invite code tab.
    /// </summary>
    private const string CodeHeaderText = "PLAY WITH AN INVITE CODE";

    /// <summary>
    /// Description/instructions for the Invite code tab.
    /// </summary>
    private const string CodeDescText = "Type or paste the host's code to join,\nor host a game and get a code to give away.";

    /// <summary>
    /// Label for the code input field.
    /// </summary>
    private const string CodeLabelText = "Invite code";

    /// <summary>
    /// Placeholder text for the code input.
    /// </summary>
    private const string CodePlaceholder = "XXXX-XXXX-XXXXX";

    // Steam tab

    /// <summary>
    /// Status text when connected to Steam.
    /// </summary>
    private const string SteamConnectedText = "Connected to Steam Workshop";

    /// <summary>
    /// Text for the Create Lobby button.
    /// </summary>
    private const string CreateLobbyButtonText = "+ CREATE LOBBY";

    /// <summary>
    /// Text for the Join Friend button.
    /// </summary>
    private const string JoinFriendButtonText = "→ JOIN FRIEND (INVITE)";

    // Direct IP tab

    /// <summary>
    /// Label for the Server Address input.
    /// </summary>
    private const string ServerAddressLabelText = "Server Address";

    /// <summary>
    /// Placeholder for the Server Address input.
    /// </summary>
    private const string ServerAddressPlaceholder = "127.0.0.1";

    /// <summary>
    /// Label for the Port input.
    /// </summary>
    private const string PortLabelText = "Port";

    /// <summary>
    /// Placeholder for the Port input.
    /// </summary>
    private const string PortPlaceholder = "26960";

    /// <summary>
    /// Text for the Connect button in Direct IP tab. Public for access by helpers if needed.
    /// </summary>
    public const string DirectConnectButtonText = "CONNECT";

    /// <summary>
    /// Text for the Host button in Direct IP tab.
    /// </summary>
    private const string HostButtonText = "HOST";

    /// <summary>
    /// (coop, 0.7.4) Text for the button under the panel that does what Escape does.
    /// </summary>
    private const string BackButtonText = "BACK";

    #endregion

    #region Error & Status Messages

    /// <summary>
    /// Error message when address input is missing.
    /// </summary>
    private const string ErrorEnterAddress = "Failed to connect:\nYou must enter an address";

    /// <summary>
    /// Error message when port input is invalid or missing.
    /// </summary>
    private const string ErrorEnterValidPort = "Failed to connect:\nYou must enter a valid port";

    /// <summary>
    /// Error message when hosting port is invalid.
    /// </summary>
    private const string ErrorEnterValidPortHost = "Failed to host:\nYou must enter a valid port";

    /// <summary>
    /// Status message for successful connection.
    /// </summary>
    private const string MsgConnected = "Successfully connected";

    /// <summary>
    /// Error message for addon mismatch.
    /// </summary>
    private const string ErrorInvalidAddons = "Failed to connect:\nInvalid addons";

    /// <summary>
    /// Error message for internal exceptions (Socket/IO).
    /// </summary>
    private const string ErrorInternal = "Failed to connect:\nInternal error";

    /// <summary>
    /// Error message for connection timeout.
    /// </summary>
    private const string ErrorTimeout = "Failed to connect:\nConnection timed out";

    /// <summary>
    /// Fallback error message for unknown failures.
    /// </summary>
    private const string ErrorUnknown = "Failed to connect:\nUnknown reason";

    /// <summary>
    /// Error message for a code that can't be one.
    /// </summary>
    private const string ErrorWrongCode = "That isn't a code. Check it, or copy and paste it.";

    /// <summary>
    /// Error message when Steam refuses the lobby of a code or an invite, or doesn't answer.
    /// </summary>
    private const string ErrorSteamRefused =
        "Steam didn't let you in. Add the host as a Steam friend and ask for a Steam invite.";

    /// <summary>
    /// How long Steam has to answer a code, in seconds.
    /// </summary>
    private const float SteamAnswerSeconds = 20f;

    #endregion

    #region Fields

    /// <summary>
    /// Persistent mod settings for storing connection preferences.
    /// </summary>
    private readonly ModSettings _modSettings;

    // Core UI components
    /// <summary>
    /// Input field for the username.
    /// </summary>
    private readonly IInputComponent _usernameInput;

    /// <summary>
    /// Text component used to display status messages and errors.
    /// </summary>
    private readonly ITextComponent _feedbackText;

    /// <summary>
    /// Main background panel of the interface.
    /// </summary>
    private readonly GameObject _backgroundPanel;

    /// <summary>
    /// Decorative glowing notch at the top of the interface.
    /// </summary>
    private readonly GameObject _glowingNotch;

    /// <summary>
    /// Component group containing the background elements.
    /// </summary>
    private readonly ComponentGroup _backgroundGroup;

    // Tab system
    /// <summary>
    /// Tab button for the Invite code section.
    /// </summary>
    private readonly TabButtonComponent _codeTab;

    /// <summary>
    /// Tab button for the Steam section (nullable if Steam is not active).
    /// </summary>
    private readonly TabButtonComponent? _steamTab;

    /// <summary>
    /// Tab button for the Direct IP section.
    /// </summary>
    private readonly TabButtonComponent _directIpTab;

    // Tab content groups
    /// <summary>
    /// Component group holding Invite code tab content.
    /// </summary>
    private readonly ComponentGroup _codeGroup;

    /// <summary>
    /// Component group holding Steam tab content.
    /// </summary>
    private readonly ComponentGroup? _steamGroup;

    /// <summary>
    /// Component group holding Direct IP tab content.
    /// </summary>
    private readonly ComponentGroup _directIpGroup;

    // Invite code tab components
    /// <summary>
    /// Input field for entering an invite code.
    /// </summary>
    private readonly IInputComponent _codeInput;

    /// <summary>
    /// Button to connect with a code.
    /// </summary>
    private readonly IButtonComponent _codeConnectButton;

    // Steam tab components
    /// <summary>
    /// Button to create a new Steam lobby.
    /// </summary>
    // ReSharper disable once NotAccessedField.Local
    private IButtonComponent? _createLobbyButton;

    /// <summary>
    /// Configuration panel for hosting a Steam lobby.
    /// </summary>
    private readonly LobbyConfigPanel? _steamLobbyConfigPanel;

    /// <summary>
    /// Button to join a friend via invite.
    /// </summary>
    // ReSharper disable once NotAccessedField.Local
    private IButtonComponent? _joinFriendButton;

    /// <summary>
    /// Whether a lobby made for hosting still has to be opened for joins, once the host is in its own game.
    /// </summary>
    private bool _hostedLobbyPending;

    /// <summary>
    /// Whether the lobby Steam is making is for a game with an invite code.
    /// </summary>
    private bool _hostWithCode;

    /// <summary>
    /// The lobby and secret of the last code connected with; the lobby of an invite is another one.
    /// </summary>
    private (ulong Lobby, string Secret)? _joinedCode;

    /// <summary>
    /// Waits for Steam's answer to a code.
    /// </summary>
    private Coroutine? _steamAnswerCoroutine;

    // Direct IP tab components
    /// <summary>
    /// Input field for the server IP address.
    /// </summary>
    private readonly IInputComponent _addressInput;

    /// <summary>
    /// Input field for the server port.
    /// </summary>
    private readonly IInputComponent _portInput;

    /// <summary>
    /// Button to connect via Direct IP.
    /// </summary>
    private readonly IButtonComponent _directConnectButton;

    /// <summary>
    /// Button to start hosting a server.
    /// </summary>
    private readonly IButtonComponent _serverButton;

    /// <summary>
    /// Coroutine handle for hiding feedback text after a delay.
    /// </summary>
    private Coroutine? _feedbackHideCoroutine;

    #endregion

    #region Events

    /// <summary>
    /// Fired when the user attempts to connect to a server.
    /// Parameters: address, port, username, transportType, the invite code's secret or null
    /// </summary>
    public event Action<string, int, string, TransportType, string?>? ConnectButtonPressed;

    /// <summary>
    /// Fired when the user attempts to start hosting a server.
    /// Parameters: address, port, username, transportType, the invite code's secret or null
    /// </summary>
    public event Action<string, int, string, TransportType, string?>? StartHostButtonPressed;

    /// <summary>
    /// (coop, 0.7.4) The BACK button was pressed.
    /// </summary>
    public event Action? BackButtonPressed;

    #endregion

    #region Tab Enum

    /// <summary>
    /// Available tabs in the connection interface.
    /// </summary>
    private enum Tab {
        Code,
        Steam,
        DirectIp
    }

    #endregion

    #region Initialization

    /// <summary>
    /// Initializes the multiplayer connection interface with all tabs and UI elements.
    /// </summary>
    /// <param name="modSettings">Persistent mod settings for storing connection preferences.</param>
    /// <param name="connectGroup">Parent component group for the interface.</param>
    public ConnectInterface(ModSettings modSettings, ComponentGroup connectGroup) {
        _modSettings = modSettings;

        SubscribeToSteamEvents();

        var currentY = InitialY;

        _backgroundGroup = new ComponentGroup(parent: connectGroup);

        // Build UI from top to bottom
        CreateHeader(connectGroup, ref currentY);
        _glowingNotch = CreateNotch(ref currentY);
        _backgroundPanel = CreateBackgroundPanel(ref currentY);

        _usernameInput = CreateUsernameSection(ref currentY);
        var tabElements = CreateTabButtons(ref currentY);
        _codeTab = tabElements.code;
        _steamTab = tabElements.steam;
        _directIpTab = tabElements.directIp;

        // Create tab-specific content
        var codeComponents = CreateCodeTab(currentY);
        _codeGroup = codeComponents.group;
        _codeInput = codeComponents.codeInput;
        _codeConnectButton = codeComponents.connectButton;

        var steamComponents = CreateSteamTab(currentY);
        _steamGroup = steamComponents.group;
        _createLobbyButton = steamComponents.createButton;
        _joinFriendButton = steamComponents.joinButton;

        // Create Steam lobby config panel
        if (_steamGroup != null) {
            // (coop, 0.7.4) it is no Component, so the panel doesn't take it in (FinalizeLayout) and its distance from the
            // panel's top stayed screen pixels: on the Steam tab at 1440p, over the panel's lower edge at 720p
            var panelTop = InitialY - (HeaderToNotchSpacing + NotchToPanelSpacing) / UiManager.ScreenHeightRatio;
            _steamLobbyConfigPanel = new LobbyConfigPanel(
                _backgroundGroup,
                new Vector2(InitialX, panelTop - (panelTop - currentY) * UiManager.ScreenHeightRatio),
                new Vector2(ContentWidth, 280f)
            );
            _steamLobbyConfigPanel.SetOnCreate(visibility => {
                    _steamLobbyConfigPanel.Hide();
                    _steamGroup?.SetActive(true);
                    HostSteamLobby(
                        visibility == LobbyVisibility.Private
                            ? ELobbyType.k_ELobbyTypePrivate
                            : ELobbyType.k_ELobbyTypeFriendsOnly
                    );
                }
            );
            _steamLobbyConfigPanel.SetOnCancel(() => {
                    _steamLobbyConfigPanel.Hide();
                    _steamGroup?.SetActive(true);
                }
            );
        }

        var directIpComponents = CreateDirectIpTab(currentY);
        _directIpGroup = directIpComponents.group;
        _addressInput = directIpComponents.addressInput;
        _portInput = directIpComponents.portInput;
        _directConnectButton = directIpComponents.connectButton;
        _serverButton = directIpComponents.hostButton;

        currentY -= FeedbackTextOffset / UiManager.ScreenHeightRatio;

        _feedbackText = CreateFeedbackText(currentY);
        CreateBackButton();

        FinalizeLayout();

        SwitchTab(Tab.Code);
    }

    /// <summary>
    /// Subscribes to Steam lobby-related events if Steam is available. Steam's answers come on a timer's thread.
    /// </summary>
    private void SubscribeToSteamEvents() {
        SteamManager.LobbyCreatedEvent += (lobbyId, username) =>
            ThreadUtil.RunActionOnMainThread(() => OnLobbyCreated(lobbyId, username));
        SteamManager.LobbyJoinedEvent += lobbyId => ThreadUtil.RunActionOnMainThread(() => OnLobbyJoined(lobbyId));
        SteamManager.LobbyFailedEvent += hosting => ThreadUtil.RunActionOnMainThread(() => OnLobbyFailed(hosting));
    }

    /// <summary>
    /// Creates the main header text at the top of the interface.
    /// </summary>
    private void CreateHeader(ComponentGroup parent, ref float currentY) {
        new TextComponent(
            parent,
            new Vector2(InitialX, currentY),
            new Vector2(HeaderWidth, HeaderHeight),
            HeaderText,
            fontSize: 32,
            alignment: TextAnchor.MiddleCenter
        );

        currentY -= HeaderToNotchSpacing / UiManager.ScreenHeightRatio;
    }

    /// <summary>
    /// Creates the glowing decorative notch below the header.
    /// </summary>
    private GameObject CreateNotch(ref float currentY) {
        var notch = ConnectInterfaceHelpers.CreateGlowingNotch(InitialX, currentY);
        return notch;
    }

    /// <summary>
    /// Creates the main background panel with resolution-aware height scaling.
    /// </summary>
    private GameObject CreateBackgroundPanel(ref float currentY) {
        return ConnectInterfaceHelpers.CreateBackgroundPanel(
            InitialX,
            currentY - NotchToPanelSpacing / UiManager.ScreenHeightRatio
        );
    }

    /// <summary>
    /// Creates the username input section at the top of the panel.
    /// </summary>
    private IInputComponent CreateUsernameSection(ref float currentY) {
        currentY -= (NotchToPanelSpacing + PanelPaddingTop) / UiManager.ScreenHeightRatio;

        new TextComponent(
            _backgroundGroup,
            new Vector2(InitialX + TextIndentWidth, currentY),
            new Vector2(ContentWidth, LabelHeight),
            IdentityLabelText,
            UiManager.NormalFontSize,
            alignment: TextAnchor.MiddleLeft
        );

        currentY -= LabelToInputSpacing / UiManager.ScreenHeightRatio;

        var usernameInput = new InputComponent(
            _backgroundGroup,
            new Vector2(InitialX, currentY),
            new Vector2(ContentWidth, UniformHeight),
            _modSettings.Username,
            UsernamePlaceholder,
            characterLimit: 32,
            onValidateInput: (_, _, addedChar) => char.IsLetterOrDigit(addedChar) ? addedChar : '\0'
        );

        currentY -= (UniformHeight + InputSpacing) / UiManager.ScreenHeightRatio;

        return usernameInput;
    }

    /// <summary>
    /// Creates the tab navigation buttons (Invite code, Steam, Direct IP).
    /// </summary>
    private (TabButtonComponent code, TabButtonComponent? steam, TabButtonComponent directIp)
        CreateTabButtons(ref float currentY) {
        var code = ConnectInterfaceHelpers.CreateTabButton(
            _backgroundGroup,
            InitialX - TabButtonWidth,
            currentY,
            TabButtonWidth,
            CodeTabText,
            () => SwitchTab(Tab.Code)
        );

        TabButtonComponent? steam = null;
        if (SteamManager.IsInitialized) {
            steam = ConnectInterfaceHelpers.CreateTabButton(
                _backgroundGroup,
                InitialX,
                currentY,
                TabButtonWidth,
                SteamTabText,
                () => SwitchTab(Tab.Steam)
            );
        }

        // Position DirectIp tab next to Steam, or in center if Steam not available
        var directIpX = SteamManager.IsInitialized ? InitialX + TabButtonWidth : InitialX;
        var directIp = ConnectInterfaceHelpers.CreateTabButton(
            _backgroundGroup,
            directIpX,
            currentY,
            TabButtonWidth,
            DirectIpTabText,
            () => SwitchTab(Tab.DirectIp)
        );

        currentY -= TabSpacing / UiManager.ScreenHeightRatio;

        return (code, steam, directIp);
    }

    #endregion

    #region Tab Content Creation

    /// <summary>
    /// (coop, 0.7.4) A step to the side of so many units, as a place on the 1920 wide layout. The places are taken while
    /// the canvas is still as wide as the screen's pixels, so the step shrinks with the width: by the height squared,
    /// CONNECT and HOST lay on each other above 1080p.
    /// </summary>
    internal static float SideOffset(float units, int screenWidth) => units * 1920f / screenWidth;

    /// <summary>
    /// Creates the Invite code tab content with the code input and connect/host buttons.
    /// </summary>
    private (ComponentGroup group, IInputComponent codeInput, IButtonComponent connectButton)
        CreateCodeTab(float startY) {
        var group = new ComponentGroup(parent: _backgroundGroup);
        var y = startY;

        // Header
        new TextComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, LabelHeight),
            CodeHeaderText,
            fontSize: 18,
            alignment: TextAnchor.MiddleCenter
        );
        y -= JoinHeaderSpacing / UiManager.ScreenHeightRatio;

        // Description
        new TextComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, DescriptionHeight),
            CodeDescText,
            UiManager.SubTextFontSize,
            alignment: TextAnchor.MiddleCenter
        );
        y -= JoinDescSpacing / UiManager.ScreenHeightRatio;

        // Code label
        new TextComponent(
            group,
            new Vector2(InitialX + TextIndentWidth, y),
            new Vector2(ContentWidth, LabelHeight),
            CodeLabelText,
            UiManager.NormalFontSize,
            alignment: TextAnchor.MiddleLeft
        );
        y -= LobbyIdLabelSpacing / UiManager.ScreenHeightRatio;

        // Code input: room for a paste with spaces around it
        var codeInput = new InputComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            "",
            CodePlaceholder,
            characterLimit: 40
        );
        y -= (UniformHeight + 20f) / UiManager.ScreenHeightRatio;

        // Two buttons side-by-side (same layout as Direct IP tab)
        var buttonGap = 10f;
        var buttonWidth = (ContentWidth - buttonGap) / 2f;
        var buttonOffset = SideOffset((buttonWidth + buttonGap) / 2f, Screen.width);

        // Connect button (left)
        var connectButton = new ButtonComponent(
            group,
            new Vector2(InitialX - buttonOffset, y),
            new Vector2(buttonWidth, UniformHeight),
            DirectConnectButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        connectButton.SetOnPress(OnCodeConnectButtonPressed);

        // Host button (right)
        var hostButton = new ButtonComponent(
            group,
            new Vector2(InitialX + buttonOffset, y),
            new Vector2(buttonWidth, UniformHeight),
            HostButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        hostButton.SetOnPress(OnCodeHostButtonPressed);

        return (group, codeInput, connectButton);
    }

    /// <summary>
    /// Creates the Steam tab content with lobby management buttons.
    /// </summary>
    private (ComponentGroup? group, IButtonComponent? createButton, IButtonComponent? joinButton)
        CreateSteamTab(float startY) {
        if (!SteamManager.IsInitialized) {
            return (null, null, null);
        }

        var group = new ComponentGroup(activeSelf: false, parent: _backgroundGroup);
        var y = startY;

        // Status text
        new TextComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, LabelHeight),
            SteamConnectedText,
            UiManager.SubTextFontSize,
            alignment: TextAnchor.MiddleCenter
        );
        y -= SteamTextSpacing / UiManager.ScreenHeightRatio;

        // Create lobby button
        var createButton = new ButtonComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            CreateLobbyButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        createButton.SetOnPress(OnCreateLobbyButtonPressed);
        y -= (UniformHeight + SteamButtonSpacing) / UiManager.ScreenHeightRatio;

        // Join friend button
        var joinButton = new ButtonComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            JoinFriendButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        joinButton.SetOnPress(OnJoinFriendButtonPressed);

        return (group, createButton, joinButton);
    }

    /// <summary>
    /// Creates the Direct IP tab content with address/port inputs and connect/host buttons.
    /// </summary>
    private (ComponentGroup group, IInputComponent addressInput, IInputComponent portInput,
        IButtonComponent connectButton, IButtonComponent hostButton)
        CreateDirectIpTab(float startY) {
        var group = new ComponentGroup(activeSelf: false, parent: _backgroundGroup);
        var y = startY;

        // Server address section
        new TextComponent(
            group,
            new Vector2(InitialX + TextIndentWidth, y),
            new Vector2(ContentWidth, LabelHeight),
            ServerAddressLabelText,
            UiManager.NormalFontSize,
            alignment: TextAnchor.MiddleLeft
        );
        y -= ServerAddressLabelSpacing / UiManager.ScreenHeightRatio;

        var addressInput = new IpInputComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            _modSettings.ConnectAddress,
            ServerAddressPlaceholder
        );
        y -= (UniformHeight + ServerAddressInputSpacing) / UiManager.ScreenHeightRatio;

        // Port section
        new TextComponent(
            group,
            new Vector2(InitialX + TextIndentWidth, y),
            new Vector2(ContentWidth, LabelHeight),
            PortLabelText,
            UiManager.NormalFontSize,
            alignment: TextAnchor.MiddleLeft
        );
        y -= PortLabelSpacing / UiManager.ScreenHeightRatio;

        var joinPort = _modSettings.ConnectPort;
        var portInput = new PortInputComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            joinPort == -1 ? "" : joinPort.ToString(),
            PortPlaceholder
        );
        y -= (UniformHeight + 20f) / UiManager.ScreenHeightRatio;

        // Direct IP button values
        var buttonGap = 10f;
        var buttonWidth = (ContentWidth - buttonGap) / 2f;
        var buttonOffset = SideOffset((buttonWidth + buttonGap) / 2f, Screen.width);

        // Connect button (left)
        var connectButton = new ButtonComponent(
            group,
            new Vector2(InitialX - buttonOffset, y),
            new Vector2(buttonWidth, UniformHeight),
            DirectConnectButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        connectButton.SetOnPress(OnDirectConnectButtonPressed);

        // Host button (right)
        var hostButton = new ButtonComponent(
            group,
            new Vector2(InitialX + buttonOffset, y),
            new Vector2(buttonWidth, UniformHeight),
            HostButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        hostButton.SetOnPress(OnStartButtonPressed);

        return (group, addressInput, portInput, connectButton, hostButton);
    }

    /// <summary>
    /// Creates the feedback text component that displays connection status and errors.
    /// </summary>
    private ITextComponent CreateFeedbackText(float contentY) {
        var feedback = new TextComponent(
            _backgroundGroup,
            new Vector2(InitialX, contentY),
            new Vector2(ContentWidth, FeedbackTextHeight),
            new Vector2(0.5f, 1f),
            "",
            UiManager.SubTextFontSize,
            alignment: TextAnchor.UpperCenter,
            wrap: true
        );

        feedback.SetActive(false);

        return feedback;
    }

    /// <summary>
    /// (coop, 0.7.4) Creates the BACK button under the panel, for every tab.
    /// </summary>
    private void CreateBackButton() {
        var down = HeaderToNotchSpacing + NotchToPanelSpacing + ConnectInterfaceHelpers.PanelHeight + BackButtonSpacing;
        var backButton = new ButtonComponent(
            _backgroundGroup,
            new Vector2(InitialX, InitialY - down / UiManager.ScreenHeightRatio),
            new Vector2((ContentWidth - 10f) / 2f, UniformHeight),
            BackButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        backButton.SetOnPress(() => BackButtonPressed?.Invoke());
    }

    /// <summary>
    /// Finalizes the UI layout by reparenting components and positioning tabs correctly.
    /// </summary>
    private void FinalizeLayout() {
        ConnectInterfaceHelpers.ReparentComponentGroup(_backgroundGroup, _backgroundPanel);
        ConnectInterfaceHelpers.PositionTabButtonsFixed(
            _backgroundPanel,
            _codeTab,
            _steamTab,
            _directIpTab
        );

        LogFinalPositions();
    }

    /// <summary>
    /// Logs the final Unity RectTransform positions after reparenting for debugging.
    /// </summary>
    private void LogFinalPositions() {
        if (_portInput is Component.Component portComp &&
            _directConnectButton is Component.Component connectComp &&
            _serverButton is Component.Component hostComp) {
            var portRect = portComp.GameObject.GetComponent<RectTransform>();
            var connectRect = connectComp.GameObject.GetComponent<RectTransform>();
            var hostRect = hostComp.GameObject.GetComponent<RectTransform>();

            Logger.Info($"[ConnectInterface] Final Unity positions:");
            Logger.Info($"  Port: pos={portRect.anchoredPosition}, size={portRect.sizeDelta}");
            Logger.Info($"  Connect: pos={connectRect.anchoredPosition}, size={connectRect.sizeDelta}");
            Logger.Info($"  Host: pos={hostRect.anchoredPosition}, size={hostRect.sizeDelta}");
        }
    }

    #endregion

    #region Tab Management

    /// <summary>
    /// Switches the active tab and updates button states and content visibility.
    /// </summary>
    /// <param name="tab">The tab to activate.</param>
    private void SwitchTab(Tab tab) {
        // Hide the config panel if visible
        _steamLobbyConfigPanel?.Hide();
        // Update tab button visual states
        _codeTab.SetTabActive(tab == Tab.Code);
        _steamTab?.SetTabActive(tab == Tab.Steam);
        _directIpTab.SetTabActive(tab == Tab.DirectIp);

        // Show only the active tab's content
        _codeGroup.SetActive(tab == Tab.Code);
        _steamGroup?.SetActive(tab == Tab.Steam);
        _directIpGroup.SetActive(tab == Tab.DirectIp);
    }

    /// <summary>
    /// Shows or hides the entire multiplayer menu interface.
    /// </summary>
    /// <param name="active">True to show the menu, false to hide it.</param>
    public void SetMenuActive(bool active) {
        _backgroundPanel.SetActive(active);
        _glowingNotch.SetActive(active);
    }

    #endregion

    #region Button Callbacks - Invite Code Tab

    /// <summary>
    /// Handles the Invite code tab's "Connect" button press: enters the code's lobby, and through it its host's game.
    /// </summary>
    private void OnCodeConnectButtonPressed() {
        if (!InviteCode.TryRead(_codeInput.GetInput(), out var lobby, out var secret)) {
            ShowFeedback(Color.red, ErrorWrongCode);
            return;
        }

        if (!CheckSteam() || !ValidateUsername(out _)) {
            return;
        }

        _joinedCode = (lobby, secret);
        _codeConnectButton.SetText(ConnectingText);
        _codeConnectButton.SetInteractable(false);
        ShowFeedback(Color.yellow, "Asking Steam for the host's lobby...");

        _steamAnswerCoroutine = MonoBehaviourUtil.Instance.StartCoroutine(GiveUpOnSteam());
        SteamManager.JoinLobby(new CSteamID(lobby));
    }

    /// <summary>
    /// Tells the player that Steam gave no answer. One that still comes later connects all the same.
    /// </summary>
    private IEnumerator GiveUpOnSteam() {
        yield return new WaitForSecondsRealtime(SteamAnswerSeconds);
        Logger.Warn($"ConnectInterface: no answer from Steam in {SteamAnswerSeconds} s");
        SteamManager.GiveUp(); // (coop, 0.7.4) an answer later than this joined after all
        OnLobbyFailed(false);
    }

    /// <summary>
    /// Handles the Invite code tab's "Host" button press. The lobby is Invisible: Steam's page has a search return it,
    /// with no word of a condition, where Private needs an invite and Friends only a friend or an invite. Whether
    /// someone who is no friend gets in by its number is not proven.
    /// </summary>
    private void OnCodeHostButtonPressed() {
        if (CheckSteam()) {
            HostSteamLobby(ELobbyType.k_ELobbyTypeInvisible);
        }
    }

    #endregion

    #region Button Callbacks - Steam Tab

    /// <summary>
    /// Handles the Steam tab's "Create Lobby" button press.
    /// Shows the Steam lobby configuration panel.
    /// </summary>
    private void OnCreateLobbyButtonPressed() {
        if (!CheckSteam() || !ValidateUsername(out _)) {
            return;
        }

        if (_steamLobbyConfigPanel == null || _steamGroup == null) return;

        // Show config panel with default name
        _steamGroup.SetActive(false);
        _steamLobbyConfigPanel.Show();
    }

    /// <summary>
    /// Has Steam make a lobby to host in; <see cref="OnLobbyCreated"/> goes on from there.
    /// </summary>
    private void HostSteamLobby(ELobbyType lobbyType) {
        if (!ValidateUsername(out var username)) {
            return;
        }

        ShowFeedback(Color.yellow, "Creating Steam lobby...");
        Logger.Info($"Steam lobby requested: ({lobbyType})");

        _hostWithCode = lobbyType == ELobbyType.k_ELobbyTypeInvisible;

        // Create native Steam lobby (uses Steam's default max = 250)
        SteamManager.CreateLobby(username, lobbyType: lobbyType);
    }

    /// <summary>
    /// Whether Steam is there; says so on the screen if not.
    /// </summary>
    private bool CheckSteam() {
        if (SteamManager.IsInitialized) {
            return true;
        }

        ShowFeedback(Color.red, "Steam is not available. Please ensure Steam is running.");
        return false;
    }

    /// <summary>
    /// Handles the Steam tab's "Join Friend" button press.
    /// Opens the Steam Friends overlay to allow joining via friend invite.
    /// </summary>
    private void OnJoinFriendButtonPressed() {
        if (!SteamManager.IsInitialized) {
            ShowFeedback(Color.red, "Steam is not available.");
            return;
        }

        SteamFriends.ActivateGameOverlay("Friends");
        ShowFeedback(Color.yellow, "Opened Steam Friends. Right-click friend to Join Game.");
    }

    #endregion

    #region Button Callbacks - Direct IP Tab

    /// <summary>
    /// Handles the Direct IP tab's "Connect" button press.
    /// Validates inputs and initiates a direct IP connection to a server.
    /// </summary>
    private void OnDirectConnectButtonPressed() {
        var address = _addressInput.GetInput();
        if (string.IsNullOrEmpty(address)) {
            ShowFeedback(Color.red, ErrorEnterAddress);
            return;
        }

        if (!TryParsePort(_portInput.GetInput(), out var port)) {
            ShowFeedback(Color.red, ErrorEnterValidPort);
            return;
        }

        if (!ValidateUsername(out var username)) {
            return;
        }

        SaveConnectionSettings(address, port, username);

        _directConnectButton.SetText(ConnectingText);
        _directConnectButton.SetInteractable(false);

        Logger.Debug($"Connecting to {address}:{port} as {username}");
        ConnectButtonPressed?.Invoke(address, port, username, TransportType.Udp, null);
    }

    /// <summary>
    /// Handles the Direct IP tab's "Host" button press.
    /// Validates inputs and starts hosting a server on the specified port.
    /// </summary>
    private void OnStartButtonPressed() {
        if (!TryParsePort(_portInput.GetInput(), out var port)) {
            ShowFeedback(Color.red, ErrorEnterValidPortHost);
            return;
        }

        if (!ValidateUsername(out var username)) {
            return;
        }

        SaveConnectionSettings(null, port, username);

        // (coop) a lobby made before, whose save selection was left, isn't this game's
        _hostedLobbyPending = false;
        if (SteamManager.IsHostingLobby) {
            SteamManager.LeaveLobby();
        }

        StartHostButtonPressed?.Invoke("", port, username, TransportType.Udp, null);
    }

    #endregion

    #region Steam Event Callbacks

    /// <summary>
    /// Called when Steam made the lobby to host in: picks the hosting's secret, and starts the host.
    /// </summary>
    private void OnLobbyCreated(CSteamID lobbyId, string username) {
        if (!SteamManager.IsIn(lobbyId)) return; // (coop, 0.7.4) left again by Back in the same moment

        string? secret = null;
        if (_hostWithCode) {
            secret = InviteCode.NewSecret();
            SteamManager.HostedCode = InviteCode.Make(lobbyId.m_SteamID, secret);
            if (SteamManager.HostedCode == null) {
                // the secret stays: a stranger who finds the lobby is refused, Steam friends can still be invited
                Logger.Error($"No invite code for a lobby of the number {lobbyId}");
            }
        }

        _hostedLobbyPending = true;
        ShowFeedback(Color.yellow, "Steam lobby created. Starting host...");
        StartHostButtonPressed?.Invoke("0.0.0.0", 0, username, TransportType.Steam, secret);
    }

    /// <summary>
    /// Called when Steam made no lobby, or didn't let us into one, or didn't answer.
    /// </summary>
    /// <param name="hosting">Whether the lobby was one to host in.</param>
    private void OnLobbyFailed(bool hosting) {
        StopWaitingForSteam();
        ResetConnectionButtons();
        ShowFeedback(Color.red, hosting ? "Steam didn't make a lobby. Try again." : ErrorSteamRefused);
    }

    /// <summary>
    /// Ends the wait for Steam's answer to a code.
    /// </summary>
    private void StopWaitingForSteam() {
        if (_steamAnswerCoroutine != null) {
            MonoBehaviourUtil.Instance.StopCoroutine(_steamAnswerCoroutine);
            _steamAnswerCoroutine = null;
        }
    }

    /// <summary>
    /// Called when successfully joined a Steam lobby.
    /// Initiates connection to the lobby host via Steam P2P.
    /// </summary>
    /// <param name="lobbyId">The Steam ID of the joined lobby.</param>
    private void OnLobbyJoined(CSteamID lobbyId) {
        if (!SteamManager.IsIn(lobbyId)) return; // (coop, 0.7.4) left again by Back in the same moment

        StopWaitingForSteam();
        Logger.Info($"Joined lobby: {lobbyId}");
        ShowFeedback(Color.green, "Joined lobby! Connecting to host...");

        var hostId = SteamManager.GetLobbyOwner(lobbyId);

        if (!ValidateUsername(out var username)) {
            return;
        }

        // Connect using Steam ID as address with Steam transport
        var secret = _joinedCode is var (lobby, codeSecret) && lobby == lobbyId.m_SteamID ? codeSecret : null;
        ConnectButtonPressed?.Invoke(hostId.ToString(), 0, username, TransportType.Steam, secret);
    }

    #endregion

    #region Connection Event Callbacks

    /// <summary>
    /// Called when the client successfully establishes a connection to the server.
    /// Resets UI state and displays success message.
    /// </summary>
    public void OnSuccessfulConnect() {
        if (SteamManager.IsHostingLobby && _hostedLobbyPending) {
            _hostedLobbyPending = false;
            SteamManager.SetLobbyReady(true);
            if (_hostWithCode) {
                CodeCommand.Show();
            }
        }

        ShowFeedback(Color.green, MsgConnected);
        ResetConnectionButtons();
    }

    /// <summary>
    /// Called when the client disconnects from the server.
    /// Resets the connection UI to allow reconnection.
    /// </summary>
    public void OnClientDisconnect() {
        ResetConnectionButtons();
    }

    /// <summary>
    /// Called when a connection attempt fails.
    /// Displays an appropriate error message based on the failure reason.
    /// </summary>
    /// <param name="result">Details about why the connection failed.</param>
    public void OnFailedConnect(ConnectionFailedResult result) {
        ResetConnectionButtons();

        var message = GetFailureMessage(result);
        ShowFeedback(Color.red, message);
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Validates the username input field.
    /// </summary>
    /// <param name="username">Output parameter containing the validated username.</param>
    /// <returns>True if username is valid, false otherwise.</returns>
    private bool ValidateUsername(out string username) {
        // co-op: an empty box takes the Steam name, so a friend who accepts an invite before typing a name still
        // connects; the box shows it
        if (_usernameInput.GetInput().Length == 0 && SteamManager.IsInitialized) {
            _usernameInput.SetInput(UsernameRules.Choose("", SteamFriends.GetPersonaName()));
        }

        if (ConnectInterfaceHelpers.ValidateUsername(
                _usernameInput,
                _feedbackText,
                out username,
                _feedbackHideCoroutine,
                out var newCoroutine
            )) {
            return true;
        }

        _feedbackHideCoroutine = newCoroutine;
        return false;
    }

    /// <summary>
    /// Attempts to parse a port number string into a valid integer port.
    /// </summary>
    /// <param name="portString">The string to parse.</param>
    /// <param name="port">Output parameter containing the parsed port number.</param>
    /// <returns>True if parsing succeeded and port is valid (non-zero), false otherwise.</returns>
    private static bool TryParsePort(string portString, out int port) {
        return int.TryParse(portString, out port) && port != 0;
    }

    /// <summary>
    /// Saves connection settings (address if non-null, port, username) to persistent storage.
    /// </summary>
    private void SaveConnectionSettings(string? address, int port, string username) {
        if (address != null) {
            _modSettings.ConnectAddress = address;
        }

        _modSettings.ConnectPort = port;
        _modSettings.Username = username;
        _modSettings.Save();
    }

    /// <summary>
    /// Displays a feedback message to the user with the specified color.
    /// Automatically hides the message after a delay.
    /// </summary>
    /// <param name="color">The color of the feedback text.</param>
    /// <param name="message">The message to display.</param>
    private void ShowFeedback(Color color, string message) {
        _feedbackHideCoroutine = ConnectInterfaceHelpers.SetFeedbackText(
            _feedbackText,
            color,
            message,
            _feedbackHideCoroutine
        );
    }

    /// <summary>
    /// (coop, 0.7.4) Back or Escape: a lobby being made or entered is given up, and what the menu said of it goes.
    /// </summary>
    public void GiveUp() {
        StopWaitingForSteam();
        _hostedLobbyPending = false;
        SteamManager.GiveUp();
        ResetConnectionButtons();
        _feedbackText.SetActive(false);
    }

    /// <summary>
    /// Resets the connection buttons to their default state after a connection attempt.
    /// </summary>
    private void ResetConnectionButtons() {
        ConnectInterfaceHelpers.ResetConnectButtons(_directConnectButton, _codeConnectButton);
    }

    /// <summary>
    /// Converts a connection failure result into a user-friendly error message.
    /// </summary>
    /// <param name="result">The connection failure details.</param>
    /// <returns>A formatted error message string.</returns>
    internal static string GetFailureMessage(ConnectionFailedResult result) {
        return result.Reason switch {
            ConnectionFailedReason.InvalidAddons => ErrorInvalidAddons,
            ConnectionFailedReason.SocketException or
                ConnectionFailedReason.IOException => ErrorInternal,
            ConnectionFailedReason.TimedOut => ErrorTimeout,
            ConnectionFailedReason.Other =>
                $"Failed to connect:\n{((ConnectionFailedMessageResult) result).Message}",
            _ => ErrorUnknown
        };
    }
    #endregion
}
