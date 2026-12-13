using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static bool PeriodDirty() =>
        Control<TextBox>("StartTime").Text.Trim() != Row(slot)[0]
        || sliders.Any(pair => pair.Value.Value != pair.Key.Levels[slot]);

    static bool ProfileDirty()
    {
        if (editTitle == null)
            return false;
        var p = settings[editTitle.ID];
        return draftIntent != p.Intent
            || Control<Slider>("Ceiling").Value != p.Top
            || Control<Slider>("Floor").Value != p.Min
            || Check("Eco") != p.Eco
            || Check("Protect") != p.Protect
            || Check("Learn") != p.Learn
            || Check("Measure") != p.Measure
            || Check("Dynamic") != p.Dynamic;
    }

    static bool ResolveEdits()
    {
        if (testing || !(page == 1 && PeriodDirty() || page == 3 && ProfileDirty()))
            return true;
        if (!dashboard.IsVisible)
            Show();
        string label = page == 1 ? Row(slot)[1] + " brightness" : editTitle.Name + " preferences";
        var choice = MessageBox.Show(
            dashboard,
            L(
                $"Save changes to {label}?\nChoose No to discard the edits or Cancel to keep editing.",
                $"Запазване на промените за {label}?\nИзберете „Не“ за отхвърляне или „Отказ“ за връщане към редактиране."
            ),
            L("Unsaved changes", "Незапазени промени"),
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question
        );
        if (choice == MessageBoxResult.Cancel)
            return false;
        if (choice == MessageBoxResult.Yes)
        {
            if (page == 1)
                SaveLevels();
            else
            {
                if (editTitle == null || Session.Active)
                {
                    Notify(
                        L(
                            "Your draft is still open. Finish the game before saving.",
                            "Промените не са запазени. Приключете играта преди запис."
                        )
                    );
                    return false;
                }
                SavePreferences();
            }
        }
        else if (page == 1)
            EditPeriod(slot);
        else
            FillPerformance();
        return true;
    }

    static void RememberGame(Title game)
    {
        selected = game;
        overrideMode = -1;
        if (testing)
            return;
        try
        {
            SafeSave.Text(Path.Combine(LocalData.Root, "last-game.txt"), game.ID);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notify("Game selected. Could not remember it for next time.");
        }
    }

    static void RestoreLastGame()
    {
        var file = Path.Combine(LocalData.Root, "last-game.txt");
        if (testing || !File.Exists(file))
            return;
        var id = File.ReadAllText(file).Trim();
        selected = Title.All.FirstOrDefault(t => t.Installed && t.ID == id) ?? selected;
    }
}
