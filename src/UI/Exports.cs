using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace KvoStava;

internal static partial class Desktop
{
    enum ExportKind
    {
        Incidents,
        Csv,
        Json,
        Sessions,
        Issues,
        Activity,
    }

    static string Extension(ExportKind kind) =>
        kind switch
        {
            ExportKind.Csv => ".csv",
            ExportKind.Json => ".jsonl",
            _ => ".txt",
        };

    static int SaveExport(
        ExportKind kind,
        string path,
        DateTimeOffset? since,
        bool replace,
        string incidentText
    )
    {
        ValidateExportPath(path);
        if (
            !string.Equals(
                Path.GetExtension(path),
                Extension(kind),
                StringComparison.OrdinalIgnoreCase
            )
            || Path.GetFullPath(path)
                .StartsWith(
                    Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)
                        + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase
                )
        )
            throw new IOException(
                L(
                    "Choose the suggested extension and a folder outside the program.",
                    "Изберете предложеното разширение и папка извън програмата."
                )
            );
        if (kind is ExportKind.Json or ExportKind.Csv)
            return DiagnosticsLog.Export(path, kind == ExportKind.Csv, since, replace);
        if (kind == ExportKind.Incidents)
        {
            if (string.IsNullOrWhiteSpace(incidentText))
                return 0;
            return SafeSave.Write(
                path,
                w =>
                {
                    w.WriteLine(
                        "KVO STAVA · Last seven days · Local time. Restarts are recorded at boot. These readings cannot establish cause."
                    );
                    w.WriteLine();
                    w.WriteLine(incidentText);
                    return 1;
                },
                replace
            );
        }
        string source = kind switch
        {
            ExportKind.Sessions => Path.Combine(LocalData.Root, "sessions.txt"),
            ExportKind.Issues => IssueFile,
            ExportKind.Activity => history,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        string[] rows;
        try
        {
            rows = File.ReadAllLines(source);
        }
        catch (FileNotFoundException)
        {
            return 0;
        }
        return SafeSave.Write(
            path,
            w =>
            {
                foreach (var line in rows)
                    w.WriteLine(line);
                return rows.Length;
            },
            replace
        );
    }

    static Window CreateExportWindow(ExportKind initial)
    {
        var window = NewDiagnosticsWindow(
            L("Export records", "Експорт на записи"),
            550,
            out var panel
        );
        window.Width = Math.Min(window.MaxWidth, 555);
        window.Resources[typeof(Button)] = dashboard.FindResource(typeof(Button));
        window.Background = Theme.Brush("CanvasBrush");
        window.Foreground = Brushes.White;
        panel.Margin = new Thickness(24);
        window.Content = null;
        window.Content = new Border { Background = Theme.Brush("CanvasBrush"), Child = panel };
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        DockDiagnostics(panel, actions, Dock.Bottom);
        var form = new StackPanel();
        panel.Children.Add(
            new ScrollViewer
            {
                Content = form,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            }
        );
        form.Children.Add(
            new TextBlock
            {
                Text = window.Title,
                FontWeight = FontWeights.SemiBold,
                FontSize = 23,
                Margin = new Thickness(0, 0, 0, 12),
            }
        );
        using var stream = typeof(Desktop).Assembly.GetManifestResourceStream("ExportChoices.xaml");
        var styles = (ResourceDictionary)System.Windows.Markup.XamlReader.Load(stream);
        ListBox Pick(string caption, string[] options, int selected, string key)
        {
            var label = DiagnosticsText(caption, 13);
            label.Foreground = Theme.Brush("Secondary");
            form.Children.Add(label);
            var picker = new ListBox
            {
                ItemsSource = options,
                SelectedIndex = selected,
                FontSize = 13,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ItemContainerStyle = (Style)styles[typeof(ListBoxItem)],
                ItemsPanel = (ItemsPanelTemplate)styles[key],
                Margin = new Thickness(0, 0, 0, 12),
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(picker, ScrollBarVisibility.Disabled);
            AutomationProperties.SetName(picker, caption);
            form.Children.Add(picker);
            return picker;
        }
        var format = Pick(
            L("Contents", "Съдържание"),
            [
                L("System incidents · TXT", "Системни събития · TXT"),
                L("Sensors · CSV for Excel", "Сензори · CSV за Excel"),
                L("Sensor readings · JSONL", "Данни от сензори · JSONL"),
                L("Game sessions · TXT", "Игрови сесии · TXT"),
                L("Issue history · TXT", "Проблеми · TXT"),
                L("Activity log · TXT", "Дейност · TXT"),
            ],
            (int)initial,
            "Formats"
        );
        var rangeIndex = form.Children.Count;
        var scope = Pick(
            L("Time range", "Период"),
            [
                L("15 minutes", "15 минути"),
                L("1 hour", "1 час"),
                L("24 hours", "24 часа"),
                L("All saved", "Всички"),
            ],
            3,
            "Ranges"
        );
        var privacy = DiagnosticsText("");
        form.Children.Add(
            new Border
            {
                Background = Theme.Brush("Surface"),
                Padding = new Thickness(12, 10, 12, 0),
                Margin = new Thickness(0, 2, 0, 10),
                CornerRadius = new CornerRadius(8),
                Child = privacy,
            }
        );
        var status = DiagnosticsText("");
        form.Children.Add(status);
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var folder = DiagnosticsButton(L("Show in folder", "Към папката"));
        var cancel = DiagnosticsButton(L("Close", "Затвори"), window.Close);
        var save = DiagnosticsButton(L("Save as…", "Запази като…"));
        save.Background = Theme.Brush("Accent");
        save.Foreground = Brushes.Black;
        save.IsDefault = true;
        actions.Children.Add(folder);
        actions.Children.Add(cancel);
        actions.Children.Add(save);
        bool busySaving = false;
        string saved = null;
        window.Closing += (_, e) => e.Cancel = busySaving;
        ExportKind Kind() => (ExportKind)format.SelectedIndex;
        void Describe()
        {
            var kind = Kind();
            bool sensors = kind is ExportKind.Csv or ExportKind.Json;
            scope.IsEnabled = sensors;
            scope.Visibility = form.Children[rangeIndex].Visibility = sensors
                ? Visibility.Visible
                : Visibility.Collapsed;
            bool personal = kind >= ExportKind.Sessions;
            privacy.Foreground = personal ? Brushes.Khaki : Theme.Brush("Accent");
            privacy.Text =
                personal
                    ? L(
                        "Personal history · May contain game and app names, local paths or errors. Review before sharing.",
                        "Лична история · Може да включва имена на игри, приложения, пътища или грешки. Проверете преди споделяне."
                    )
                : sensors
                    ? L(
                        "UTC timestamps and numbers only. Names, device identifiers and paths are excluded.",
                        "Само време по UTC и числа. Без имена, идентификатори и пътища."
                    )
                : L(
                    "Recent Windows events and nearby readings. Includes local times. No app names or system paths.",
                    "Последни събития в Windows и измервания с местно време. Без имена на приложения и пътища."
                );
            status.Text =
                sensors && !DiagnosticsLog.Enabled
                    ? L(
                        "Logging is off. Only earlier saved readings can be exported. Enable sensor history in Settings to collect new readings.",
                        "Записът е изключен. Достъпни са само стари записи. Включете историята в настройките."
                    )
                    : "";
            folder.Visibility = Visibility.Collapsed;
        }
        format.SelectionChanged += (_, _) => Describe();
        scope.SelectionChanged += (_, _) => Describe();
        Describe();
        folder.Click += (_, _) =>
            Safe(() =>
                Process.Start(
                    new ProcessStartInfo("explorer.exe")
                    {
                        UseShellExecute = false,
                        Arguments = "/select,\"" + saved + "\"",
                    }
                )
            );
        save.Click += async (_, _) =>
        {
            if (busySaving || testing || format.SelectedIndex < 0 || scope.SelectedIndex < 0)
                return;
            var kind = Kind();
            var ext = Extension(kind);
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = $"KvoStava-{kind}-{DateTime.Now:yyyyMMdd-HHmmss}{ext}",
                DefaultExt = ext,
                OverwritePrompt = true,
                Filter = $"KVO STAVA (*{ext})|*{ext}",
            };
            try
            {
                if (dialog.ShowDialog(window) != true)
                    return;
                string path = dialog.FileName;
                bool replace = File.Exists(path);
                int minutes = new[] { 15, 60, 1440, 0 }[scope.SelectedIndex];
                DateTimeOffset? since =
                    minutes == 0 ? null : DateTimeOffset.Now.AddMinutes(-minutes);
                busySaving = true;
                format.IsEnabled = scope.IsEnabled = save.IsEnabled = cancel.IsEnabled = false;
                folder.Visibility = Visibility.Collapsed;
                status.Text = L("Preparing file…", "Подготовка на файла…");
                string incidents =
                    kind == ExportKind.Incidents
                    && page == 6
                    && ButtonNamed("ExportIncidents").IsEnabled
                        ? Control<TextBlock>("IncidentList").Text
                        : null;
                int count = await Task.Run(() =>
                {
                    if (kind == ExportKind.Incidents && string.IsNullOrWhiteSpace(incidents))
                        incidents = IncidentHistory.Scan();
                    return SaveExport(kind, path, since, replace, incidents);
                });
                status.Text =
                    count == 0
                        ? L(
                            "No matching records. No file was changed.",
                            "Няма подходящи записи. Файловете остават без промяна."
                        )
                        : L($"Saved {count} · {path}", $"Запазени записи: {count} · {path}");
                if (count > 0)
                {
                    saved = path;
                    folder.Visibility = Visibility.Visible;
                }
            }
            catch (Exception error)
            {
                status.Text =
                    L(
                        "Could not save. Try another location. ",
                        "Неуспешен запис. Опитайте друга папка. "
                    ) + error.Message;
            }
            finally
            {
                busySaving = false;
                format.IsEnabled = save.IsEnabled = cancel.IsEnabled = true;
                scope.IsEnabled = kind is ExportKind.Csv or ExportKind.Json;
            }
        };
        window.Loaded += (_, _) =>
            (
                format.ItemContainerGenerator.ContainerFromIndex(format.SelectedIndex)
                as ListBoxItem
            )?.Focus();
        return window;
    }

    static void OpenExports(ExportKind kind) => CreateExportWindow(kind).ShowDialog();
}
