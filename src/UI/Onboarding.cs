using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Image = System.Windows.Controls.Image;

namespace KvoStava;

internal static partial class Desktop
{
    static string WelcomeFlag => Path.Combine(LocalData.Root, "welcome.done");

    static void SetupWelcome()
    {
        var count = Title.All.Count(t => t.Installed);
        var screens = DisplayInventory.Connected().Count;
        Text(
            "Intro",
            L(
                $"Found {count} games and {screens} displays. Personalize your setup in four steps.",
                $"Игри: {count} · Екрани: {screens}. Персонализирайте настройките в четири стъпки."
            )
        );
        if (File.Exists(WelcomeFlag))
            Control<Border>("Welcome").Visibility = Visibility.Collapsed;
    }

    static void DismissWelcome()
    {
        Control<Border>("Welcome").Visibility = Visibility.Collapsed;
        if (!testing)
            SafeSave.Text(WelcomeFlag, "1");
    }

    static void ScanGames(string path)
    {
        if (Session.Active || tracked != null)
        {
            Notify("Finish your current game before scanning.");
            return;
        }
        if (path != null)
            Catalog.Add(path);
        Title.All = Catalog.Scan();
        selected = Title.All.FirstOrDefault(t => t.Installed && t.ID == selected.ID)
            ?? Title.All[0];
        settings = Title.All.ToDictionary(t => t.ID, t => Policy.Load(t));
        starOnly = recentOnly = false;
        Control<TextBox>("Search").Clear();
        DismissWelcome();
        Library();
        Refresh();
        PaintWidget();
    }

    static void AddGame()
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Local game executable|*.exe",
            Title = "Choose a trusted game",
        };
        if (picker.ShowDialog(dashboard) == true)
            ScanGames(picker.FileName);
    }

    static bool ApproveChanges()
    {
        var kind = selected.FileMode
            ? "its local configuration file"
            : "its NVIDIA application profile";
        string sampling = settings[selected.ID].Measure
            ? "Frame sampling is enabled. KVO STAVA may run PresentMon or NVIDIA FrameView."
            : "External frame sampling is off.";
        var ownerWindow = dashboard.IsVisible ? dashboard : widget;
        return MessageBox.Show(
                ownerWindow,
                $"Apply a temporary FPS limit to {selected.Name} through {kind}? KVO STAVA will restore it after the game closes. {sampling}\n\nFor monitoring only, choose Launch unchanged or use the game launcher.",
                "Smart Launch",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No
            ) == MessageBoxResult.Yes;
    }
}
