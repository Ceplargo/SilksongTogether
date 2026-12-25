using BepInEx;
using BepInEx.Bootstrap;
using SSMP.Hooks;
using SSMP.Logging;
using SSMP.Ui;
using SSMP.Util;

namespace SSMP;

/// <summary>
/// BepInEx Plugin class for SSMP.
/// </summary>
// (coop) our own id: under the original's, BepInEx ran whichever of the two had the higher version
[BepInAutoPlugin(id: "silksongtogether")]
public partial class SSMPPlugin : BaseUnityPlugin {
    /// <summary>
    /// The game manager instance for the mod.
    /// </summary>
    private Game.GameManager? _gameManager;

    /// <summary>
    /// Plugin constructor that initializes the static classes with hooks.
    /// </summary>
    public SSMPPlugin() {
        Logging.Logger.AddLogger(new BepInExLogger());

        EventHooks.Initialize();
        CustomHooks.Initialize();
    }

    private void Awake() {
        Logging.Logger.Info($"Plugin {Name} ({Id}) has loaded!");

        // Register the event to initialize SSMP once we enter the main menu.
        EventHooks.UIManagerUIGoToMainMenu += Initialize;
    }

    /// <summary>
    /// Initializes the mod by initializing the <see cref="GameManager"/>.
    /// </summary>
    private void Initialize() {
        Logging.Logger.Info("Initializing SSMP");

        EventHooks.UIManagerUIGoToMainMenu -= Initialize;

        // (coop) two copies would hook the same game and share one save folder: ours stays off, and says so
        if (Chainloader.PluginInfos.TryGetValue(OriginalSsmpNotice.Id, out var original)) {
            Logging.Logger.Error($"The original SSMP is installed too ({original.Location}): Silksong Together stays off");
            gameObject.AddComponent<OriginalSsmpNotice>().Location = original.Location;
            return;
        }

        // Add the MonoBehaviourUtil to the game object associated with this plugin
        gameObject.AddComponent<MonoBehaviourUtil>();

        _gameManager = new Game.GameManager();
        _gameManager.Initialize();
    }

    private void OnApplicationQuit() {
        _gameManager?.Shutdown();
    }
}
