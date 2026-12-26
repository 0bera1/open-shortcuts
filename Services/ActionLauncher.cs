using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Win32;
using OpenShortcut.Models;

namespace OpenShortcut.Services;

public static class ActionLauncher
{
    public static bool TryLaunch(ActionId action, out string? error)
    {
        error = null;
        try
        {
            switch (action)
            {
                case ActionId.DefaultBrowser:
                    LaunchDefaultBrowser();
                    break;
                case ActionId.Terminal:
                    LaunchTerminal();
                    break;
                case ActionId.ThisPc:
                    Start("explorer.exe", "shell:MyComputerFolder", useShellExecute: false);
                    break;
                case ActionId.TaskManager:
                    Start("taskmgr.exe");
                    break;
                case ActionId.FileExplorer:
                    Start("explorer.exe", useShellExecute: false);
                    break;
                case ActionId.Calculator:
                    Start("calc.exe");
                    break;
                case ActionId.Notepad:
                    Start("notepad.exe");
                    break;
                case ActionId.CommandPrompt:
                    Start("cmd.exe");
                    break;
                case ActionId.PowerShell:
                    Start("powershell.exe");
                    break;
                case ActionId.Paint:
                    Start("mspaint.exe");
                    break;
                case ActionId.Settings:
                    Start("ms-settings:");
                    break;
                case ActionId.ControlPanel:
                    Start("control.exe");
                    break;
                case ActionId.Screenshot:
                    Start("ms-screenclip:");
                    break;
                case ActionId.RecycleBin:
                    Start("explorer.exe", "shell:RecycleBinFolder", useShellExecute: false);
                    break;
                case ActionId.Downloads:
                    Start("explorer.exe", "shell:Downloads", useShellExecute: false);
                    break;
                case ActionId.Documents:
                    Start("explorer.exe", "shell:Personal", useShellExecute: false);
                    break;
                default:
                    throw new NotSupportedException($"Bilinmeyen kısayol: {action}");
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            LogError(action, ex);
            return false;
        }
    }

    private static void LaunchTerminal()
    {
        try
        {
            Start("wt.exe");
        }
        catch
        {
            Start("powershell.exe");
        }
    }

    private static void LaunchDefaultBrowser()
    {
        string? executable = TryFindDefaultBrowserExecutable();
        if (!string.IsNullOrEmpty(executable) && File.Exists(executable))
        {
            try
            {
                Start(executable);
                return;
            }
            catch
            {
                // Fall through to a URL launch through the shell.
            }
        }

        // ShellExecute on an https URL always hands off to the user's default browser.
        Start("https://www.google.com");
    }

    private static string? TryFindDefaultBrowserExecutable()
    {
        string? progId = null;

        foreach (string protocol in new[] { "http", "https" })
        {
            try
            {
                using RegistryKey? choice = Registry.CurrentUser.OpenSubKey(
                    $@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\{protocol}\UserChoice",
                    writable: false);
                progId = choice?.GetValue("ProgId") as string;
            }
            catch
            {
                progId = null;
            }

            if (!string.IsNullOrWhiteSpace(progId))
            {
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(progId))
        {
            return null;
        }

        try
        {
            using RegistryKey? commandKey = Registry.ClassesRoot.OpenSubKey($@"{progId}\shell\open\command", writable: false);
            string? command = commandKey?.GetValue(null) as string;
            return ExtractExecutable(command);
        }
        catch
        {
            return null;
        }
    }

    private static string? ExtractExecutable(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        string trimmed = command.Trim();

        if (trimmed.StartsWith('"'))
        {
            int endQuote = trimmed.IndexOf('"', 1);
            if (endQuote > 1)
            {
                return Environment.ExpandEnvironmentVariables(trimmed[1..endQuote]);
            }
        }

        int exeIndex = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIndex >= 0)
        {
            return Environment.ExpandEnvironmentVariables(trimmed[..(exeIndex + 4)].Trim().Trim('"'));
        }

        int firstSpace = trimmed.IndexOf(' ');
        string token = firstSpace > 0 ? trimmed[..firstSpace] : trimmed;
        return Environment.ExpandEnvironmentVariables(token.Trim('"'));
    }

    private static void Start(string fileName, string? arguments = null, bool useShellExecute = true)
    {
        var info = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = useShellExecute
        };

        if (!string.IsNullOrEmpty(arguments))
        {
            info.Arguments = arguments;
        }

        Process.Start(info);
    }

    private static void LogError(ActionId action, Exception ex)
    {
        try
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "OpenShortcut");
            Directory.CreateDirectory(folder);
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {action}: {ex.GetType().Name}: {ex.Message}{Environment.NewLine}";
            File.AppendAllText(Path.Combine(folder, "errors.log"), line, Encoding.UTF8);
        }
        catch
        {
            // Logging must never break launching.
        }
    }
}
