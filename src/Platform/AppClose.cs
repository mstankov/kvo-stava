using System;
using System.Diagnostics;
using System.Linq;

namespace KvoStava;

// Only offer a normal window close for known desktop apps with one identifiable UI process.
// A group's workers, services, editors and games are never termination targets.
internal record AppClose(int Pid, string Name, DateTime Start, IntPtr Window)
{
    internal static bool Allowed(string name) =>
        name.ToLowerInvariant()
            is "chrome"
                or "firefox"
                or "msedge"
                or "brave"
                or "opera"
                or "vivaldi"
                or "discord"
                or "spotify"
                or "vlc"
                or "slack"
                or "telegram"
                or "whatsapp"
                or "zoom";

    internal static string Suggestion(string name) =>
        name.ToLowerInvariant() switch
        {
            "chrome" or "firefox" or "msedge" or "brave" or "opera" or "vivaldi" =>
                "Close unused tabs first. Save forms and check downloads.",
            "unity" or "unityshadercompiler" or "blender" or "unrealeditor" =>
                "Save your project. Pause rendering or wait for compilation.",
            "node" or "python" or "dotnet" or "code" =>
                "Review development tasks in their editor or terminal.",
            "discord" or "zoom" or "slack" =>
                "Check calls and screen sharing. Closing may leave the app in the tray.",
            _ when Allowed(name) => "Check playback, transfers and unsaved work before closing.",
            _ => "Review in the owning app. No automatic changes.",
        };

    internal static AppClose Identify(AppGroup app, DateTime measured)
    {
        if (
            !Allowed(app.Name)
            || Title.All.Any(t => t.Exe.Contains(app.Name, StringComparer.OrdinalIgnoreCase))
        )
            return null;
        AppClose found = null;
        using var self = Process.GetCurrentProcess();
        foreach (var member in app.Members)
        {
            try
            {
                using var process = Process.GetProcessById(member.Pid);
                var hwnd = process.MainWindowHandle;
                if (hwnd == IntPtr.Zero)
                    continue;
                if (
                    found != null
                    || process.SessionId != self.SessionId
                    || !process.ProcessName.Equals(app.Name, StringComparison.OrdinalIgnoreCase)
                )
                    return null;
                var start = process.StartTime.ToUniversalTime();
                if (start > measured)
                    return null;
                found = new(member.Pid, app.Name, start, hwnd);
            }
            catch (ArgumentException)
            {
                continue;
            }
            catch (InvalidOperationException)
            {
                continue;
            }
        }
        return found;
    }

    internal string ConfirmAndRequest(bool confirmed, Func<AppClose> resolve, Func<bool> send)
    {
        if (!confirmed)
            return "Cancelled. No request sent.";
        if (!Allowed(Name) || resolve() != this)
            return "The app or load changed. Refresh and review again.";
        return send() ? null : "Windows declined the request. Check for an open dialog.";
    }

    internal bool Request()
    {
        using var process = Process.GetProcessById(Pid);
        if (
            process.StartTime.ToUniversalTime() != Start
            || process.MainWindowHandle != Window
            || !process.ProcessName.Equals(Name, StringComparison.OrdinalIgnoreCase)
            || !Allowed(Name)
        )
            return false;
        return process.CloseMainWindow();
    }
}
