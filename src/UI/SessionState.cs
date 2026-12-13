using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal enum PlayState
{
    Empty,
    Ready,
    Preparing,
    Waiting,
    Playing,
    Closing,
    External,
    Recovery,
}

internal static partial class Desktop
{
    static string recoveryError;
    static PlayState CurrentState
    {
        get
        {
            if (recoveryError != null || (tracked == null && Session.Active))
                return PlayState.Recovery;
            if (tracked != null)
            {
                if (!seen)
                    return PlayState.Waiting;
                return missingSince == DateTime.MinValue ? PlayState.Playing : PlayState.Closing;
            }
            if (busy)
                return PlayState.Preparing;
            if (running != null)
                return PlayState.External;
            return selected.Installed ? PlayState.Ready : PlayState.Empty;
        }
    }

    static string StateAction(PlayState state, Title title) =>
        state switch
        {
            PlayState.Empty => "Add game",
            PlayState.Ready => LauncherOnly(title) ? "Open launcher" : "Smart Launch",
            PlayState.Preparing => "Preparing…",
            PlayState.Waiting => "Waiting…",
            PlayState.Playing => "Playing",
            PlayState.Closing => "Restoring soon",
            PlayState.External => "Already open",
            _ => "Review recovery",
        };

    static string SessionMessage(PlayState state) =>
        state switch
        {
            PlayState.Recovery => recoveryError ?? "Open History to restore temporary settings.",
            PlayState.Waiting =>
                $"Waiting for {tracked.Name} · {Math.Max(0, (int)Math.Ceiling((deadline - DateTime.UtcNow).TotalSeconds))}s left · Cancel in History",
            PlayState.Closing =>
                $"Game closed · restoring in {Math.Clamp((int)Math.Ceiling((missingSince.AddSeconds(20) - DateTime.UtcNow).TotalSeconds), 0, 20)}s unless it reopens.",
            PlayState.Playing => $"{tracked.Name} · {sessionCap} FPS cap · Restores after exit",
            PlayState.External =>
                $"{running.Name} · Launched outside Smart Launch. No settings changed.",
            _ => "",
        };

    static void PrimaryAction()
    {
        switch (CurrentState)
        {
            case PlayState.Empty:
                Show();
                DismissWelcome();
                Tab(4);
                break;
            case PlayState.Recovery:
                Show();
                Tab(2);
                break;
            case PlayState.Ready:
                Launch();
                break;
        }
    }

    static void RecoveryFailed(Exception error)
    {
        recoveryError = "Restore pending · " + error.Message;
        Notify(recoveryError);
        Log(recoveryError);
        if (!testing && alerts)
            tray.ShowBalloonTip(
                5000,
                "KVO STAVA · Restore pending",
                "Review History before starting another game.",
                System.Windows.Forms.ToolTipIcon.Warning
            );
    }

    static void ResumeSession()
    {
        if (!Session.Active)
            return;
        try
        {
            var pending = Session.ReadHeader();
            selected = tracked = pending.Title;
            sessionTier = pending.Tier;
            sessionCap = pending.Cap;
            seen = tracked.Running();
            missingSince = DateTime.MinValue;
            ResetTrack();
            recoveryError = null;
            if (seen)
            {
                report.Start();
                BeginMetrics();
            }
            else
                EndSession();
        }
        catch (Exception error)
        {
            RecoveryFailed(error);
        }
    }

    static void RequestExit()
    {
        if (!ResolveEdits())
            return;
        if (Session.Active)
        {
            Show();
            Tab(2);
            if (CurrentState != PlayState.Recovery)
            {
                Notify("Finish your game or restore the session before exiting.");
                return;
            }
            Confirm(
                "Exit with recovery pending? The recovery file will be kept. Reopen KVO STAVA to retry.",
                Restore
            );
            return;
        }
        Restore();
    }

    static string GpuDetails(Meter value)
    {
        if (!value.Valid && value.GpuTemperature == null && value.GpuPower == null)
            return "GPU sensors unavailable";
        string temperature = value.Temp > 0 ? value.Temp + " °C" : "";
        string power = value.GpuPower is int watts ? watts + " W" : "";
        if (temperature == "" && power == "")
            return "GPU " + value.GPU + "%";
        return temperature != "" && power != "" ? temperature + " · " + power : temperature + power;
    }
}
