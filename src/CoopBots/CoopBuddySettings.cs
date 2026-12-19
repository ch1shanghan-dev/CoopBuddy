using STS2RitsuLib;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace CoopBots;

/// <summary>
/// The single global master switch, surfaced as a page in RitsuLib's mod settings.
/// Default is ON, matching the pre-switch behavior. Persistence is global across
/// profiles: a self-use convenience switch should not silently reset per save.
/// </summary>
internal static class CoopBuddySettings
{
    private const string ModId = "CoopBuddy";
    private const string DataKey = "master-switch";
    private const string FileName = "coopbuddy_master_switch.json";

    private static IModSettingsValueBinding<bool>? _enabledBinding;
    private static volatile bool _enabled = true;

    /// <summary>Fail open: if registration never ran, the mod behaves as before.</summary>
    internal static bool Enabled => _enabled;

    /// <summary>Readable diagnostic for logs and tests.</summary>
    internal static bool Registered => _enabledBinding is not null;

    public static void Register()
    {
        if (_enabledBinding is not null)
            return;

        using (RitsuLibFramework.BeginModDataRegistration(ModId))
        {
            RitsuLibFramework.GetDataStore(ModId).Register<MasterSwitchData>(
                key: DataKey,
                fileName: FileName,
                scope: SaveScope.Global,
                defaultFactory: static () => new MasterSwitchData { Enabled = true },
                autoCreateIfMissing: true);
        }

        var binding = ModSettingsBindings.WithDefault<bool>(
            ModSettingsBindings.Global<MasterSwitchData, bool>(
                ModId, DataKey,
                static data => data.Enabled,
                static (data, value) => data.Enabled = value),
            defaultValueFactory: static () => true);

        _enabled = binding.Read();
        _enabledBinding = binding;

        ModSettingsBindingWriteEvents.ValueWritten += OnValueWritten;
        RitsuLibFramework.RegisterModSettings(ModId, ConfigurePage);
    }

    private static void OnValueWritten(IModSettingsBinding binding)
    {
        // WithDefault wraps the data-store binding, so identity comparison is not
        // reliable. Match the stable owner/key instead and re-read through the
        // wrapper the settings UI actually writes.
        if (binding.ModId != ModId || binding.DataKey != DataKey)
            return;

        if (_enabledBinding is not null)
            _enabled = _enabledBinding.Read();
    }

    private static void ConfigurePage(ModSettingsPageBuilder page)
    {
        page.AddSection("master", section =>
        {
            section.AddToggle(
                id: "enabled",
                label: ModSettingsText.Dynamic(() => BotUiTheme.Chinese()
                    ? "启用 CoopBuddy 队友"
                    : "Enable CoopBuddy teammates"),
                binding: _enabledBinding!,
                description: ModSettingsText.Dynamic(() => BotUiTheme.Chinese()
                    ? "关闭后不再添加 Bot，局内主驱动停止。请在大厅阶段切换；已入座的 Bot 可能仍响应原生选择事件。"
                    : "Off stops adding bots and stops the in-run bot driver. Toggle in the lobby; already-seated bots may still answer native choice events."));
        });
    }

    private sealed class MasterSwitchData
    {
        public bool Enabled { get; set; } = true;
    }
}
