using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal sealed partial class ProcessWindow
{
    internal void Preview()
    {
        Desktop.CaptureWindow(window, "Processes");
        window.Close();
    }

    internal bool Check()
    {
        query.Text = "node.js";
        bool node = table.Items.Count == 2;
        query.Text = "no-match-for-this-query";
        bool filtered = table.Items.Count == 0;
        query.Clear();
        window.UpdateLayout();
        var pause = Find<Button>("PauseList");
        pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        int before = table.Items.Count;
        Update(new ProcessSnapshot([], []));
        bool result =
            node
            && filtered
            && table.Items.Count == before
            && paused
            && table.Columns[0].ActualWidth >= 155
            && table.Items.SortDescriptions.Count > 0;
        pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        result &= !paused;
        window.Close();
        return result;
    }
}
