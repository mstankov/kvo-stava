using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;

namespace KvoStava;

// Only offer a normal window close for known desktop apps with one identifiable UI process.
// A group's workers, services, editors and games are never termination targets.
internal record AppClose(int Pid, string Name, DateTime Start, IntPtr Window)
{
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);

    internal bool WindowClosed() =>
        GetWindowThreadProcessId(Window, out int pid) == 0 || pid != Pid;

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

    internal static string Suggestion(string name, bool gpuLoad = false) =>
        name.ToLowerInvariant() switch
        {
            "chrome" or "firefox" or "msedge" or "brave" or "opera" or "vivaldi" => gpuLoad
                ? "Pause unused video or 3D tabs. Check downloads, forms and meetings first."
                : "Check the browser task manager for busy tabs. Save forms and check downloads.",
            "unity" or "unityshadercompiler" or "unrealeditor" =>
                "Let shaders or asset imports finish. Stop Play mode when your test is done.",
            "blender" or "houdini" or "maya" =>
                "Pause viewport playback or wait for the render to finish.",
            "obs64" =>
                "Finish your recording or stream before changing encoder or preview settings.",
            "resolve" or "adobe premiere pro" or "afterfx" =>
                "Let the export finish, or pause timeline playback and previews.",
            "node"
            or "python"
            or "pythonw"
            or "dotnet"
            or "code"
            or "devenv"
            or "msbuild"
            or "cmake"
            or "ninja"
            or "javac"
            or "electron"
            or "rustc" =>
                "Development process. Check the editor or terminal for builds, tests or a local server.",
            "discord" or "zoom" or "slack" or "telegram" or "whatsapp" or "ms-teams" or "teams" =>
                "Communication app. Check for an active call, screen share or upload before changing it.",
            "vlc" or "spotify" => "Pause playback when you are done listening or watching.",
            _ => "Inspect the busiest process and manage its work in the owning app.",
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
            catch (Exception error)
                when (error
                        is Win32Exception
                            or UnauthorizedAccessException
                            or SecurityException
                            or NotSupportedException
                )
            {
                System.Diagnostics.Trace.WriteLine(error);
                return null;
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
            || WindowClosed()
        )
            return false;
        return process.CloseMainWindow();
    }
}
