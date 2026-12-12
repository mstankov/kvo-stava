using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KvoStava;

internal static class ProcessIcons
{
    // Only resolve visible rows, never all processes on a sampling tick.
    static readonly Dictionary<string, Task<ImageSource>> cache = new(
        StringComparer.OrdinalIgnoreCase
    );
    static readonly SemaphoreSlim limit = new(2);

    public static async void Update(Image target, ProcessReading row)
    {
        string key = row?.Name;
        if (target.Tag as string == key)
            return;
        target.Tag = key;
        target.Source = null;
        if (target.Parent is not Grid { Children.Count: > 0 } holder)
            return;
        var fallback = holder.Children[0];
        fallback.Visibility = Visibility.Visible;
        if (row == null)
            return;
        if (!cache.TryGetValue(key, out var task))
        {
            if (cache.Count >= 128)
                cache.Clear();
            cache[key] = task = Load(row);
        }
        var image = await task;
        if (target.Tag as string == key && image != null)
        {
            target.Source = image;
            fallback.Visibility = Visibility.Collapsed;
        }
    }

    static async Task<ImageSource> Load(ProcessReading row)
    {
        await limit.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
                {
                    using var process = Process.GetProcessById(row.Pid);
                    if (!row.Name.Equals(process.ProcessName, StringComparison.OrdinalIgnoreCase))
                        return null;
                    string path = process.MainModule?.FileName;
                    if (
                        string.IsNullOrEmpty(path)
                        || path.StartsWith(@"\\")
                        || !Path.IsPathFullyQualified(path)
                        || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                        || new DriveInfo(Path.GetPathRoot(path)).DriveType != DriveType.Fixed
                    )
                        return null;
                    using var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
                    if (icon == null)
                        return null;
                    var source = Imaging.CreateBitmapSourceFromHIcon(
                        icon.Handle,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromWidthAndHeight(20, 20)
                    );
                    source.Freeze();
                    return (ImageSource)source;
                })
                .ConfigureAwait(false);
        }
        catch (Exception e)
        {
            // An icon is optional. Restricted and short-lived processes keep their monogram.
            Trace.WriteLine(e.Message);
            return null;
        }
        finally
        {
            limit.Release();
        }
    }
}
