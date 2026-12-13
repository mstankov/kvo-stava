using System;
using System.IO;
using System.Linq;

namespace KvoStava;

internal static class LocalData
{
    public static readonly bool Testing = Environment.GetCommandLineArgs().Contains("/test");
    public static string Root { get; private set; }

    internal static void UseForInstallCheck(string root) => Root = root;

    public static void Initialize()
    {
        string parent = Testing
            ? Path.GetTempPath()
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(parent))
            throw new IOException("Windows did not provide a local profile folder.");
        Root = Path.Combine(
            parent,
            Testing ? "KvoTest-" + Guid.NewGuid().ToString("N") : "KvoStava"
        );
        CheckFolder(Root);
    }

    internal static void CheckFolder(string folder)
    {
        Directory.CreateDirectory(folder);
        using var probe = new FileStream(
            Path.Combine(folder, Path.GetRandomFileName()),
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            1,
            FileOptions.DeleteOnClose
        );
        probe.WriteByte(1);
    }
}

// Initialize storage before any Desktop fields attempt to read profile or recovery data.
internal static class Entry
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "/check-install")
        {
            Environment.ExitCode = InstallationGuard.Check(args[1]);
            return;
        }
        bool ready = false;
        try
        {
            LocalData.Initialize();
            ready = true;
            Desktop.Run(args);
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            var cause = error.GetBaseException();
            try
            {
                var directory = LocalData.Testing ? AppContext.BaseDirectory : LocalData.Root;
                if (directory != null && (ready || LocalData.Testing))
                    File.WriteAllText(Path.Combine(directory, "Error.log"), error.ToString());
            }
            catch (Exception logError)
            {
                System.Diagnostics.Trace.WriteLine(logError);
            }
            if (!LocalData.Testing)
            {
                string message = ready
                    ? "KVO STAVA could not continue."
                    : "Cannot use the settings folder. Check read and write access to "
                        + LocalData.Root
                        + ". Keep Pending.txt for recovery.";
                System.Windows.MessageBox.Show(message + "\n\n" + cause.Message, "KVO STAVA");
            }
        }
    }
}
