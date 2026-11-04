using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ChronosWidgets;
public static class InstanceLifecycle
{
    public static List<Process> SameExecutablePeers()
    {
        var peers = new List<Process>();
        string? path = Environment.ProcessPath;
        if (path == null || Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            return peers;
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
        {
            bool keep = false;
            try
            {
                keep = process.Id != Environment.ProcessId && string.Equals(process.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
            }

            if (keep)
                peers.Add(process);
            else
                process.Dispose();
        }

        return peers;
    }

    public static async Task<bool> WaitForExitAsync(IEnumerable<Process> processes, TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        try
        {
            foreach (var process in processes)
                await process.WaitForExitAsync(cancellation.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
