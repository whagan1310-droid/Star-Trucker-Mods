using System;
using Il2Cpp;

namespace DeveloperMode;

internal static class SettingsController
{
    public static NewGameSettings Config => GameAccess.ActiveConfig;

    public static void ApplyFinanceRefresh()
    {
        GameAccess.NotifySettingsChanged();
        GameAccess.RefreshDebtState();
    }

    public static void SetAndNotify(Action<NewGameSettings> writer, bool finance = false)
    {
        var config = Config;
        if (config == null)
            return;

        writer(config);
        config.m_configId = NewGameSettings.ConfigID.Custom;
        if (finance)
            ApplyFinanceRefresh();
        else
            GameAccess.NotifySettingsChanged();
    }
}
