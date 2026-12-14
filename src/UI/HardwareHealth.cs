using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static ThermalReference reference;

    static void ValidateExportPath(string path)
    {
        if (
            Path.GetFullPath(path)
                .StartsWith(
                    Path.TrimEndingDirectorySeparator(LocalData.Root) + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase
                )
        )
            throw new IOException("Choose a folder outside the app settings.");
    }

    static async void ScanIncidents()
    {
        var button = ButtonNamed("ScanIncidents");
        if (!button.IsEnabled || testing)
            return;
        button.IsEnabled = false;
        ButtonNamed("ExportIncidents").IsEnabled = false;
        Text(
            "IncidentList",
            L("Checking the last seven days…", "Проверка за последните седем дни…")
        );
        try
        {
            var output = await Task.Run(() => IncidentHistory.Scan());
            Text("IncidentList", output);
            ButtonNamed("ExportIncidents").IsEnabled = true;
        }
        catch (Exception e)
        {
            Text(
                "IncidentList",
                L(
                    "System log unavailable. Refresh to retry.",
                    "Системният дневник е недостъпен. Опреснете за нов опит."
                )
            );
            System.Diagnostics.Trace.WriteLine(e);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    static void SaveReference()
    {
        var view = FreshCooling();
        if (string.IsNullOrEmpty(view?.Current.Adapter))
            return;
        var bands = ThermalReference.Group(view.History);
        if (bands.Length == 0)
            return;
        var next = new ThermalReference(view.Current.Adapter, view.Current.Time, bands);
        void Save()
        {
            var path = ThermalReference.FileName;
            File.WriteAllText(path + ".tmp", System.Text.Json.JsonSerializer.Serialize(next));
            File.Move(path + ".tmp", path, true);
            reference = next;
            PaintCooling();
        }
        if (reference == null)
            Save();
        else
            Confirm("Replace your saved cooling comparison?", Save);
    }

    static void PaintReference(CoolingView view)
    {
        var bands = ThermalReference.Group(view?.History ?? []);
        var adapter = view?.Current.Adapter;
        ButtonNamed("SaveReference").IsEnabled = !string.IsNullOrEmpty(adapter) && bands.Length > 0;
        Text(
            "Reference",
            string.IsNullOrEmpty(adapter)
                ? "Comparison needs a GPU name, power and temperature from NVML."
                : reference?.Compare(adapter, bands)
                    ?? (
                        bands.Length == 0
                            ? "Collect 20 readings in one power range to save a comparison."
                            : $"{adapter} · Save this load for comparison later."
                    )
        );
    }

    static void FanAdvice(string role)
    {
        Highlight("GpuIntake", role == "gpu");
        Highlight("SharedFans", role == "shared");
        Highlight("Radiator", role == "cpu");
        string advice = role switch
        {
            "gpu" =>
                "Dedicated GPU intake · If supported, use GPU temperature. Keep the vendor minimum and maximum. Compare temperatures at similar power before increasing midrange speeds.",
            "cpu" =>
                "Radiator or CPU cooler · Keep the cooler manufacturer's control source. Leave pump settings alone. Verify airflow during CPU workloads.",
            _ =>
                "Shared intake or exhaust · Keep a CPU response for rendering. Use the higher demand from CPU and GPU if the controller supports separate curves.",
        };
        Text("FanAdvice", advice);
    }

    static string LaunchConcern(CoolingView view, bool ram, bool vram)
    {
        if (view?.Warning != null)
            return view.Warning + ". Check GPU cooling before adding load.";
        if (ram || vram)
            return "Very little "
                + (
                    ram && vram ? "RAM and VRAM"
                    : ram ? "RAM"
                    : "VRAM"
                )
                + " remains. Review background apps if the game stutters.";
        return null;
    }

    static bool ReadyForLoad(Title title)
    {
        var reason = LaunchConcern(FreshCooling(), ramPressure.Active, vramPressure.Active);
        if (reason == null || testing)
            return true;
        return MessageBox.Show(
                dashboard.IsVisible ? dashboard : widget,
                reason + "\n\nLaunch " + title.Name + " anyway?",
                "System health",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No
            ) == MessageBoxResult.Yes;
    }
}
