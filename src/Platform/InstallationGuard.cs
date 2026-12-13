using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace KvoStava;

internal static class InstallationGuard
{
    internal static int Check(string root)
    {
        try
        {
            if (!Path.IsPathFullyQualified(root))
                return 4;
            LocalData.UseForInstallCheck(root);
            if (File.Exists(Session.Pending))
                return 3;
            using var self = Process.GetCurrentProcess();
            var games = Title
                .All.SelectMany(g => g.Exe)
                .Where(name => name.Length > 0)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Dispose every Process handle even when a game is found early.
            int status = 0;
            foreach (var process in Process.GetProcesses())
                using (process)
                {
                    if (status != 0)
                        continue;
                    try
                    {
                        if (
                            process.SessionId == self.SessionId
                            && games.Contains(process.ProcessName)
                        )
                            status = 2;
                    }
                    catch (InvalidOperationException)
                    {
                        // Process exited while checking.
                    }
                }
            return status;
        }
        catch (Exception error)
        {
            Trace.WriteLine(error);
            return 4;
        }
    }
}
