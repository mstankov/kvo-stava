using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static int sessionCap;
    static bool sessionAuto;
    static string sessionKey,
        frameLine = "No frame sample yet",
        advice = "";
    static DateTime nextCapture,
        foregroundSince,
        nextNotice;
    static Task<Timing> capture;
    static int framePid;
    static bool queued;
    static int highCount,
        lowCount;
    static Title owner,
        editTitle;
    static string activeKey;

    static void BeginMetrics()
    {
        owner = tracked;
        sessionKey = Guid.NewGuid().ToString("N");
        nextCapture = DateTime.UtcNow.AddSeconds(40);
        framePid = highCount = lowCount = 0;
        nextNotice = DateTime.MinValue;
        advice = "";
        frameLine = "Waiting for focused gameplay";
        queued = false;
    }

    static void ClearMetrics()
    {
        owner = null;
        queued = false;
        sessionKey = null;
        framePid = 0;
        advice = "";
        frameLine = "No frame sample yet";
        learned.Clear();
    }

    static bool Focused(Title title, int pid)
    {
        try
        {
            using (var p = Process.GetProcessById(pid))
                return title.Exe.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    static void Coach(string msg, bool warning)
    {
        if (advice == msg)
            return;
        advice = msg;
        if (warning && DateTime.UtcNow > nextNotice)
        {
            nextNotice = DateTime.UtcNow.AddMinutes(5);
            Log(owner.Name + " · " + msg);
            if (alerts && !testing)
                tray.ShowBalloonTip(4000, "KVO STAVA · " + owner.Name, msg, FormsIcon());
        }
    }

    static System.Windows.Forms.ToolTipIcon FormsIcon()
    {
        return System.Windows.Forms.ToolTipIcon.Info;
    }

    static void PerformanceTick()
    {
        if (capture != null && capture.IsCompleted)
        {
            var task = capture;
            capture = null;
            if (activeKey == sessionKey && owner != null)
            {
                var m = task.Status == TaskStatus.RanToCompletion ? task.Result : null;
                frameLine =
                    task.IsFaulted ? task.Exception.GetBaseException().Message
                    : m == null ? "No usable frames in this sample"
                    : m.Line();
                Log(owner.Name + " · " + frameLine);
                report.Frame(m);
                if (m != null && m.Reliable)
                {
                    var cfg = settings[owner.ID];
                    if (
                        sessionAuto
                        && !cfg.Eco
                        && cfg.Learn
                        && seen
                        && data.Valid
                        && data.Detail.BackgroundGPU is >= 0 and < 15
                        && data.Detail.BackgroundCPU < 18
                    )
                        History.Record(owner, sessionTier, sessionKey, m, sessionCap, data.GPU);
                    if (m.Low < cfg.Min && data.GPU >= 94)
                        Coach(
                            "Low frame rate under GPU load. Try a lower cap or lighter reflections.",
                            false
                        );
                    else if (m.Low < cfg.Min && data.Detail.Peak >= 92)
                        Coach(
                            "A CPU thread is busy. Check builds before reducing resolution.",
                            false
                        );
                    else if (m.Stutters > 1)
                        Coach(
                            "Uneven frame times. Compare another scene before changing quality.",
                            false
                        );
                    else if (m.Low < cfg.Min)
                        Coach(
                            "1% low below target. Compare another scene before changing settings.",
                            false
                        );
                    else
                        Coach("Sample within the preferred range. Keep current quality.", false);
                }
                nextCapture = DateTime.UtcNow.AddSeconds(90);
            }
            else if (task.IsFaulted)
            {
                var ignored = task.Exception;
            }
        }
        if (
            owner == null
            || tracked != owner
            || CurrentState != PlayState.Playing
            || !Session.Active
        )
            return;
        var policy = settings[owner.ID];
        bool pressure = (
            data.Detail.BackgroundGPU >= 20 || data.Detail.BackgroundCPU >= 20 || data.Temp >= 85
        );
        if (pressure)
        {
            highCount++;
            lowCount = 0;
        }
        else
        {
            highCount = 0;
            lowCount++;
        }
        if (highCount == 5 && policy.Protect)
            Coach(
                data.Temp >= 85
                    ? "GPU temperature elevated. Check cooling or lower the in-game cap."
                    : "Sustained background load. Check frame pacing before lowering quality.",
                true
            );
        if (lowCount == 10 && policy.Protect && advice.Contains("Sustained"))
            Coach("Development load eased. No mid-game driver changes.", false);
        if (!policy.Measure)
        {
            frameLine = "Frame sampling off";
            return;
        }
        if (!PresentMon.Enabled && !File.Exists(Timing.Client))
        {
            frameLine = "Frame sampling unavailable on this PC";
            return;
        }
        int pid = Timing.Foreground();
        if (!Focused(owner, pid))
        {
            framePid = 0;
            return;
        }
        if (pid != framePid)
        {
            framePid = pid;
            foregroundSince = DateTime.UtcNow;
        }

        if (
            capture != null
            || (!queued && DateTime.UtcNow < nextCapture)
            || (DateTime.UtcNow - foregroundSince).TotalSeconds < (queued ? 3 : 20)
        )
            return;
        queued = false;
        activeKey = sessionKey;
        frameLine = "Sampling 10 seconds…";
        capture = Task.Run(() => Timing.Capture(pid, true));
    }
}
