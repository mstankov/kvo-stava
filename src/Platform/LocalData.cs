using System;
using System.IO;
using System.Linq;

namespace KvoStava;

internal static class LocalData
{
    public static readonly bool Testing = Environment.GetCommandLineArgs().Contains("/test");
    public static readonly string Root = Directory
        .CreateDirectory(
            Testing
                ? Path.Combine(Path.GetTempPath(), "KvoTest-" + Guid.NewGuid().ToString("N"))
                : Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "KvoStava"
                )
        )
        .FullName;
}
