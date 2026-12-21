using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SyndicateLauncher.Services;

public static class ModuleStartup
{
    public const string MenuModule = "SyndicateMenu.dll";

    /// <summary>
    /// Returns the modules used by the selected launch path. Season 1 uses Erbium
    /// on the host and Cobalt on the client. The extra console modules belong to
    /// the 10.40 client path; the menu is optional.
    /// </summary>
    public static IReadOnlyList<string> RequiredModulesFor(string version, bool includeMenu = false)
    {
        var required = new List<string> { "Erbium.dll", "cobalt.dll" };
        if (string.Equals(version, "10.40", StringComparison.OrdinalIgnoreCase))
        {
            required.Add("console.dll");
            required.Add("SyndicateConsoleRecovery.dll");
        }
        if (includeMenu) required.Add(MenuModule);
        return required.AsReadOnly();
    }

    // These additional 10.40 player modules still wait for the engine and login.
    public static async Task InitializeClientAsync(bool enableMenu, Func<string, Task> load,
        Func<Task> waitForEngine, Func<Task> waitForLogin)
    {
        await waitForEngine();
        await waitForLogin();
        await load("console.dll");
        await load("SyndicateConsoleRecovery.dll");
        if (enableMenu) await load(MenuModule);
    }
}
