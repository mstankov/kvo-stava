using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static DateTime lastSample;

    static void Sample()
    {
        if ((DateTime.UtcNow - lastSample).TotalMilliseconds < 350)
            return;
        lastSample = DateTime.UtcNow;
        Workload.Queue((tracked ?? running)?.Exe ?? []);
        var current = Meter.Sample();
        review.Record(lastSample, current);
        samples.Enqueue(current);
        if (!testing)
            DiagnosticsLog.Queue(current, (running ?? tracked)?.Name);
        while (samples.Count > 4)
            samples.Dequeue();
        data = Meter.Average(samples);
    }

    static void Detect()
    {
        var names = RunningTitles.Read();
        var current = Title.All.FirstOrDefault(t =>
            t.Exe.Any(n => n.Length > 0 && names.Contains(n))
        );
        if (current != running)
        {
            if (current != null && tracked == null)
            {
                Log(current.Name + " · external launch, observed only");
                if (alerts && vramPressure.Active)
                    tray.ShowBalloonTip(
                        4500,
                        "WHAT NOW · Low free VRAM",
                        "External launch. No settings changed.",
                        Forms.ToolTipIcon.Info
                    );
            }
            running = current;
        }
        if (tracked != null && recoveryError == null)
        {
            if (tracked.Exe.Any(names.Contains))
            {
                if (!seen)
                    ResetTrack();
                Track();
                seen = true;
                missingSince = DateTime.MinValue;
            }
            else if (seen && missingSince == DateTime.MinValue)
                missingSince = DateTime.UtcNow;
            else if (
                (seen && DateTime.UtcNow > missingSince.AddSeconds(20))
                || (!seen && DateTime.UtcNow > deadline)
            )
                EndSession();
        }
    }

    static void LaunchUnchanged(Title title)
    {
        if (!ResolveEdits())
            return;
        Detect();
        if (CurrentState != PlayState.Ready)
            return;
        Sample();
        if (!ReadyForLoad(title))
            return;
        RememberGame(title);
        title.Start();
        Log(title.Name + " · launched unchanged");
        overrideMode = -1;
        Hide();
    }

    static void EndSession()
    {
        string name,
            msg;
        try
        {
            name = Session.Current.Name;
            msg = Session.Undo();
        }
        catch (Exception error)
        {
            RecoveryFailed(error);
            return;
        }
        recoveryError = null;
        missingSince = DateTime.MinValue;
        if (countSamples > 0)
            msg += $" · GPU {sumGpu / countSamples}% avg";
        if (powerSamples > 0)
            msg += $" · {sumPower / powerSamples} W avg";
        if (double.IsFinite(lowestFree))
            msg += $" · {lowestFree:0.0} GiB min VRAM free";
        Log(name + " · " + msg);
        if (seen)
            Safe(() => report.Finish(name, msg));
        ResetTrack();
        tracked = null;
        seen = false;
        samples.Clear();
        ClearMetrics();
        Notify(msg);
        if (page == 2 || page == 3 || page == 4)
            Tab(page);
    }

    // Re-sample immediately before applying temporary changes. Recovery owns the journal until exit.
    static void Launch()
    {
        if (Session.Active || tracked != null || busy || !selected.Installed)
            return;
        if (!ResolveEdits())
            return;
        busy = true;
        try
        {
            Detect();
            if (running != null)
                throw new IOException("Close the current game first.");
            Sample();
            if (samples.Count < 2 && overrideMode < 0)
            {
                Thread.Sleep(400);
                Sample();
            }
            if (!ReadyForLoad(selected))
                return;
            var launcherOnly = LauncherOnly(selected);
            var pref = settings[selected.ID];
            sessionAuto = overrideMode < 0;
            sessionTier = sessionAuto ? pref.Tier(data, selected) : overrideMode;
            if (!launcherOnly)
                PrepareFrameContext(selected, pref);
            sessionCap = Limit(selected, sessionTier);
            if (!launcherOnly)
            {
                var game = selected;
                var source = FrameSource;
                if (BuildLaunchConfirmation(game, pref, sessionCap).ShowDialog() != true)
                    return;
                // A modal dialog pumps dispatcher events. Do not apply a different plan.
                Detect();
                if (
                    running != null
                    || selected != game
                    || Session.Active
                    || LauncherOnly(game)
                    || pref != settings[game.ID]
                    || (pref.Measure && source != FrameSource)
                )
                {
                    Notify(
                        L(
                            "Launch conditions changed. Review the game again.",
                            "Условията за стартиране се промениха. Проверете играта отново."
                        )
                    );
                    return;
                }
                Session.Apply(selected, sessionTier, null, sessionCap, pref.Dynamic, pref.Min);
            }
            if (Session.Active)
            {
                report.Start();
                tracked = selected;
                BeginMetrics();
                seen = false;
                missingSince = DateTime.MinValue;
                deadline = DateTime.UtcNow.AddMinutes(5);
            }
            selected.Start();
            RememberGame(selected);
            Log(
                selected.Name
                    + (
                        LauncherOnly(selected)
                            ? " · launcher only"
                            : " · " + Meter.Names[sessionTier] + " · " + sessionCap + " FPS"
                    )
                    + (data.VramAvailable ? $" · {data.Free:0.0} GiB VRAM free" : "")
                    + (data.Valid ? $" · GPU {data.GPU}%" : " · GPU unavailable")
                    + " · CPU "
                    + data.CPU
                    + "%"
            );
            overrideMode = -1;
            Hide();
        }
        catch
        {
            if (Session.Active && !selected.Running())
                EndSession();
            throw;
        }
        finally
        {
            busy = false;
            Refresh();
        }
    }
}
