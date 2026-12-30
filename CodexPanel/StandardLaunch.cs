using System.Diagnostics;

namespace VpnZapretSwitch;

internal static class StandardLaunch
{
    internal static int Start(bool probe, CliFromCard? launch, string? queue)
    {
        var launcher = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "runas.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = AppContext.BaseDirectory
        };
        launcher.ArgumentList.Add("/trustlevel:0x20000");
        string command = $"\"{Application.ExecutablePath}\" --limited";
        string key = launch?.Key ?? Guid.NewGuid().ToString("N");
        using var ready = probe ? new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\HonestlyCodex.Check." + key) : null;
        if (probe) command += " --check-rights " + key;
        if (launch != null) command += $" --open-cli {launch.Key} {launch.Hash}";
        if (queue != null) command += " --usage-queue " + queue;
        launcher.ArgumentList.Add(command);
        using var process = Process.Start(launcher) ?? throw new IOException("Служба запуска Windows недоступна.");
        if (!process.WaitForExit(8000) || process.ExitCode != 0)
            throw new InvalidOperationException("Windows отклонила запуск с ограниченными правами.");
        return ready == null || ready.WaitOne(5000) ? 0 : 4;
    }
}
