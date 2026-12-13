using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KvoStava;

internal static class SafeSave
{
    // Write beside the destination so commit is a single same-volume operation. Only delete
    // the temporary file if this writer successfully acquired it.
    internal static int Write(string path, Func<TextWriter, int> fill, bool replace = true)
    {
        string target = Path.GetFullPath(path);
        string temporary = Path.Combine(
            Path.GetDirectoryName(target),
            $".kvo-{Guid.NewGuid():N}.tmp"
        );
        bool owned = false;
        try
        {
            int count;
            using (
                var file = new FileStream(
                    temporary,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None
                )
            )
            {
                owned = true;
                using var output = new StreamWriter(file, new UTF8Encoding(false));
                count = fill(output);
                output.Flush();
            }
            if (count > 0)
            {
                File.Move(temporary, target, replace);
                owned = false;
            }
            return count;
        }
        finally
        {
            if (owned)
                File.Delete(temporary);
        }
    }

    internal static void Lines(string path, IEnumerable<string> rows) => Write(path, w =>
        {
            foreach (var line in rows)
                w.WriteLine(line);
            return 1;
        });

    internal static void Text(string path, string content) => Write(path, w =>
        {
            w.Write(content);
            return 1;
        });
}
