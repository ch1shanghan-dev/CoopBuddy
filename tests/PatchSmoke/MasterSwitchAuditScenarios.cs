using System.Reflection;
using CoopBots;

/// <summary>
/// Static gate for the RitsuLib master switch. The test host has no Godot
/// runtime, so it cannot execute the RitsuLib settings page. What it CAN do is
/// prove the compiled IL still wires the switch into all three places that
/// matter: registration, lobby bot insertion, and the in-run bot driver.
/// Losing any one of those calls would leave a settings toggle that lies.
/// </summary>
internal static class MasterSwitchAuditScenarios
{
    public static void Run()
    {
        var settings = typeof(CoopBuddySettings);
        var enabled = settings.GetProperty("Enabled", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("CoopBuddySettings.Enabled is missing.");
        var register = settings.GetMethod("Register", BindingFlags.Static | BindingFlags.Public)
            ?? throw new InvalidOperationException("CoopBuddySettings.Register is missing.");

        var init = typeof(ModEntry).GetMethod("Initialize", BindingFlags.Static | BindingFlags.Public)
            ?? throw new InvalidOperationException("ModEntry.Initialize is missing.");
        RequireCall(init, register, "ModEntry.Initialize must register the RitsuLib settings page.");

        // The call above is not enough: Register could be a no-op. Prove it
        // actually reaches RitsuLib's registration API, otherwise the page
        // silently fails to appear - the exact bug that motivated this fork.
        RequireCallByName(register, "RegisterModSettings",
            "CoopBuddySettings.Register must call RitsuLibFramework.RegisterModSettings.");

        // AddToggle lives in the builder callback, which C# compiles into a
        // separate lambda method. Scan all methods on the settings type.
        // The builder lambda is compiled into a nested display class (<>c), not
        // into ConfigurePage's own IL, so scan nested types as well.
        var anyToggle = AllMethods(settings).Any(method => HasCall(method, "AddToggle"));
        if (!anyToggle)
            throw new InvalidOperationException("CoopBuddySettings must add a toggle to the settings page.");

        // The getter is a compiler-generated method, not the PropertyInfo itself.
        var getter = enabled.GetMethod ?? throw new InvalidOperationException("Enabled has no getter.");
        var add = typeof(LobbyBotService).GetMethod("Add", BindingFlags.Static | BindingFlags.Public)
            ?? throw new InvalidOperationException("LobbyBotService.Add is missing.");
        RequireCall(add, getter, "LobbyBotService.Add must respect the master switch.");

        var tick = typeof(BotRuntime).GetMethod("Tick", BindingFlags.Static | BindingFlags.Public)
            ?? throw new InvalidOperationException("BotRuntime.Tick is missing.");
        RequireCall(tick, getter, "BotRuntime.Tick must respect the master switch.");

        Console.WriteLine("[master-switch-audit] PASS: settings page registered; lobby add and in-run driver both gated.");
    }

    private static void RequireCall(MethodInfo caller, MethodInfo target, string message)
    {
        var expected = caller.Module.ResolveMethod(target.MetadataToken);
        RequireCallCore(caller, resolved => resolved == expected, message);
    }

    private static void RequireCallByName(MethodInfo caller, string methodName, string message)
        => RequireCallCore(caller, resolved => resolved.Name == methodName, message);

    private static void RequireCallCore(MethodInfo caller, Func<MethodBase, bool> matches, string message)
    {
        if (HasCall(caller, matches))
            return;
        throw new InvalidOperationException(message);
    }

    private static bool HasCall(MethodInfo caller, Func<MethodBase, bool> matches)
    {
        var body = caller.GetMethodBody()?.GetILAsByteArray();
        if (body is null)
            return false;
        var module = caller.Module;

        for (var offset = 0; offset + 4 < body.Length; offset++)
        {
            // call / callvirt opcodes carry a 4-byte metadata token.
            if (body[offset] != 0x28 && body[offset] != 0x6F)
                continue;
            var token = BitConverter.ToInt32(body, offset + 1);
            MethodBase resolved;
            try { resolved = module.ResolveMethod(token); }
            catch (ArgumentException) { continue; }
            catch (BadImageFormatException) { continue; }
            catch (TypeLoadException) { continue; }

            if (matches(resolved))
                return true;
        }
        return false;
    }

    private static bool HasCall(MethodInfo caller, string methodName)
        => HasCall(caller, resolved => resolved.Name == methodName);

    private static IEnumerable<MethodInfo> AllMethods(Type type)
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Instance
                                   | BindingFlags.Public | BindingFlags.NonPublic
                                   | BindingFlags.DeclaredOnly;
        foreach (var method in type.GetMethods(flags))
            yield return method;
        foreach (var nested in type.GetNestedTypes(flags))
            foreach (var method in AllMethods(nested))
                yield return method;
    }
}
