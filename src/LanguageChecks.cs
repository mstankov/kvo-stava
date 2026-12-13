using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static void CheckLanguage(Action<bool, string> check)
    {
        bool old = bulgarian;
        int oldStep = setupStep;
        var oldTitle = setupTitle;
        string oldGoal = setupGoal;
        string oldSave = ButtonNamed("SavePerf").Content as string;
        try
        {
            bulgarian = true;
            LocalizeChrome();
            check(
                AutomationProperties.GetItemStatus(
                    Control<System.Windows.Controls.Primitives.UniformGrid>("Characters").Children[
                        Mascot.Selected
                    ]
                ) == "✓ Избран",
                "localized mascot selection"
            );
            check(
                (string)ButtonNamed("ReadDisplays").Content == "Опресни",
                "Bulgarian display controls"
            );
            check(
                (string)ButtonNamed("ExportHistory").Content == "Експорт…",
                "Bulgarian history controls"
            );
            check(
                (string)Control<Expander>("AdvancedProfile").Header
                    == "Ограничения за FPS, автоматизация и измерване на кадрите",
                "Bulgarian advanced profile section"
            );
            check(
                AutomationProperties.GetName(Control<Slider>("Floor"))
                    == "Предпочитан минимум за FPS",
                "localized slider accessibility"
            );
            ButtonNamed("SavePerf").Content = "Save changes";
            check(
                (string)ButtonNamed("SavePerf").Content == "Запази промените",
                "dynamic button remains localized"
            );
            setupStep = 3;
            setupTitle = selected;
            setupGoal = "Work";
            DrawSetup();
            check(
                Control<TextBlock>("StepTitle").Text == "Проверете избора си",
                "Bulgarian setup review"
            );
            LocalizeWidgetChrome();
            check(
                WidgetControl<TextBlock>("WBCaption").Text == "БАТЕРИЯ",
                "optional metric language follows dashboard"
            );
            Tab(0);
            dashboard.Show();
            dashboard.UpdateLayout();
            Capture("Home-BG");
            check(
                ButtonNamed("Launch").Content.ToString()
                    == WidgetStateAction(CurrentState, selected),
                "localized launch action"
            );
            Tab(5);
            dashboard.UpdateLayout();
            Capture("Settings-BG");
            dashboard.Hide();
            bulgarian = false;
            LocalizeChrome();
            check(
                (string)ButtonNamed("ReadDisplays").Content == "Refresh",
                "English restores immediately"
            );
            check(
                AutomationProperties.GetName(Control<TextBox>("Search")) == "Search by game name",
                "search has an accessible name"
            );
            check(
                (string)ButtonNamed("SavePerf").Content == "Save changes",
                "restoring language preserves the button state"
            );
        }
        finally
        {
            setupStep = oldStep;
            setupTitle = oldTitle;
            setupGoal = oldGoal;
            bulgarian = old;
            LocalizeWidgetChrome();
            Tab(0);
            LocalizeChrome();
            ButtonNamed("SavePerf").Content = oldSave;
            if (Control<StackPanel>("SetupPage").Visibility == Visibility.Visible)
                DrawSetup();
        }
    }
}
