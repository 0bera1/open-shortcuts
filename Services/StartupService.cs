using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace OpenShortcut.Services;

public static class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "OpenShortcut";

    public static string? ReadRegisteredCommand()
    {
        try
        {
            using RegistryKey? readKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return readKey?.GetValue(ValueName) as string;
        }
        catch
        {
            return null;
        }
    }

    public static bool IsEnabled() => !string.IsNullOrWhiteSpace(ReadRegisteredCommand());

    /// <summary>
    /// Makes the registry match the requested state and the current executable path.
    /// Returns true when the registry is in sync afterwards.
    /// </summary>
    public static bool Sync(bool enabled, out string? error)
    {
        error = null;
        try
        {
            string? existing = ReadRegisteredCommand();
            if (!enabled)
            {
                if (!string.IsNullOrWhiteSpace(existing))
                {
                    using RegistryKey? writeKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
                    writeKey?.DeleteValue(ValueName, throwOnMissingValue: false);
                }

                return true;
            }

            string command = BuildStartupCommand();
            if (string.Equals(existing, command, StringComparison.Ordinal))
            {
                return true;
            }

            using RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)
                ?? throw new InvalidOperationException("Başlangıç kayıt anahtarı açılamadı.");
            runKey.SetValue(ValueName, command, RegistryValueKind.String);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static string BuildStartupCommand()
    {
        string processPath = Environment.ProcessPath ?? string.Empty;
        if (string.Equals(Path.GetFileNameWithoutExtension(processPath), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            // Works for both regular and single-file publishes (no Assembly.Location, which is empty when bundled).
            string assemblyName = Assembly.GetEntryAssembly()?.GetName().Name ?? "OpenShortcut";
            string assemblyPath = Path.Combine(AppContext.BaseDirectory, assemblyName + ".dll");
            return $"\"{processPath}\" \"{assemblyPath}\" --background";
        }

        return $"\"{processPath}\" --background";
    }
}
