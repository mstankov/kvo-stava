using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32.SafeHandles;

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

    // Reading the executable path does not require enumerating modules or reading memory.
    [DllImport("kernel32.dll")]
    static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(
        SafeProcessHandle process,
        uint flags,
        StringBuilder path,
        ref int length
    );

    internal static string ImagePath(int pid)
    {
        const uint queryLimitedInformation = 0x1000;
        using var handle = OpenProcess(queryLimitedInformation, false, pid);
        if (handle.IsInvalid)
            return null;
        var path = new StringBuilder(1024);
        int length = path.Capacity;
        return QueryFullProcessImageName(handle, 0, path, ref length) ? path.ToString() : null;
    }

    static async Task<ImageSource> Load(ProcessReading row)
    {
        await limit.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
                {
                    string path = ImagePath(row.Pid);
                    if (
                        !row.Name.Equals(
                            Path.GetFileNameWithoutExtension(path),
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                        return null;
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
