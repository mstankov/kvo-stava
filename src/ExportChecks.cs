using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace KvoStava;

internal static partial class Desktop
{
    static void CheckExports(Action<bool, string> check)
    {
        var folder = Directory.CreateTempSubdirectory("KvoExportTest-").FullName;
        var path = Path.Combine(folder, "sample.csv");
        try
        {
            File.WriteAllText(path, "original");
            try
            {
                SafeSave.Write(path, w =>
                {
                    w.Write("partial");
                    throw new IOException("interrupted");
                });
            }
            catch (IOException) { }
            check(
                File.ReadAllText(path) == "original" && Directory.GetFiles(folder).Length == 1,
                "interrupted save leaves original and no temporary files"
            );
            using (var locked = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                bool blocked = false;
                try
                {
                    SafeSave.Text(path, "changed");
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    blocked = true;
                }
                check(blocked, "locked destination remains unchanged");
            }
            check(
                SaveExport(ExportKind.Csv, path, DateTimeOffset.MaxValue, true, null) == 0
                    && File.ReadAllText(path) == "original",
                "empty filter preserves existing file"
            );
            Directory.CreateDirectory(DiagnosticsLog.Folder);
            var file = Path.Combine(DiagnosticsLog.Folder, "current.jsonl");
            File.WriteAllLines(
                file,
                [
                    "bad row",
                    """{"Time":"2029-12-31T23:59:59Z","CpuPercent":88}""",
                    """{"Time":"2030-01-01T04:00:00+02:00","CpuPercent":4.5,"GpuC":0,"Game":"private","GpuWatts":"=FORMULA","Board":{"Source":"secret"}}""",
                ]
            );
            var since = DateTimeOffset.Parse("2030-01-01T00:00:00Z");
            check(
                SaveExport(ExportKind.Csv, path, since, true, null) == 1
                    && File.ReadLines(path).Last() == "2030-01-01T02:00:00.0000000Z,,4.5,,,0,,",
                "CSV permits only UTC time and numeric readings"
            );
            string json = Path.Combine(folder, "samples.jsonl");
            check(
                SaveExport(ExportKind.Json, json, since, false, null) == 1
                    && !File.ReadAllText(json).Contains("private")
                    && !File.ReadAllText(json).Contains("FORMULA"),
                "JSON export retains redaction"
            );
            bool collision = false;
            try
            {
                SaveExport(ExportKind.Json, json, since, false, null);
            }
            catch (IOException)
            {
                collision = true;
            }
            check(collision, "new file cannot overwrite another writer");
            bool extension = false;
            try
            {
                SaveExport(ExportKind.Issues, path, null, true, null);
            }
            catch (IOException)
            {
                extension = true;
            }
            check(extension, "reject misleading file extension");
            var frozen = PrepareRows(ExportKind.Csv, since, null);
            check(
                frozen.Length == 1 && Coverage(ExportKind.Csv, frozen).Contains("2030-01-01 02:00"),
                "sensor preview count and UTC coverage"
            );
            File.AppendAllText(
                file,
                """{"Time":"2030-01-02T00:00:00Z","CpuPercent":88}""" + Environment.NewLine
            );
            check(
                SaveExport(ExportKind.Csv, path, since, true, null, frozen) == 1
                    && File.ReadAllLines(path).Length == 2,
                "export uses the preview snapshot after a new sample"
            );
            check(
                PrepareRows(ExportKind.Json, since, null).Length == 2,
                "fresh preview reads new samples"
            );
            var window = CreateExportWindow(ExportKind.Csv);
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -9000;
            window.ShowActivated = false;
            window.Show();
            CaptureWindow(window, "Export");
            window.Close();
            var incident = Path.Combine(folder, "events.txt");
            check(
                SaveExport(ExportKind.Incidents, incident, null, false, "Test event") == 1
                    && File.ReadAllText(incident).Contains("Test event"),
                "incident report preserves selected evidence"
            );
            SafeSave.Text(Path.Combine(LocalData.Root, "sessions.txt"), "Test session");
            check(
                SaveExport(ExportKind.Sessions, incident, null, true, null) > 0
                    && File.ReadAllText(incident).Trim() == "Test session",
                "saved session summary available for export"
            );
            SafeSave.Text(history, "Test activity");
            check(
                SaveExport(ExportKind.Activity, incident, null, true, null) == 1
                    && File.ReadAllText(incident).Trim() == "Test activity",
                "activity export preserves recorded entries"
            );
        }
        finally
        {
            foreach (var name in new[] { "sample.csv", "samples.jsonl", "events.txt" })
                File.Delete(Path.Combine(folder, name));
            Directory.Delete(folder);
        }
    }
}
