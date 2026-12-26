using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenShortcut.Models;

namespace OpenShortcut.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _gate = new();
    private AppSettings _current = new();

    public SettingsService()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        SettingsPath = Path.Combine(appData, "OpenShortcut", "settings.json");
    }

    public string SettingsPath { get; }

    public bool IsFirstRun { get; private set; }

    public event Action<AppSettings>? Changed;

    public AppSettings GetSnapshot()
    {
        lock (_gate)
        {
            return _current.Clone();
        }
    }

    public void Load()
    {
        IsFirstRun = !File.Exists(SettingsPath);
        if (IsFirstRun)
        {
            _current = new AppSettings();
            return;
        }

        try
        {
            string json = File.ReadAllText(SettingsPath);
            AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (loaded is null)
            {
                _current = new AppSettings();
                return;
            }

            loaded.Normalize();
            _current = loaded;
        }
        catch
        {
            _current = new AppSettings();
        }
    }

    public AppSettings Apply(AppSettings updated)
    {
        AppSettings copy = updated.Clone();
        copy.Normalize();

        lock (_gate)
        {
            _current = copy.Clone();
        }

        AppSettings snapshot = copy.Clone();
        Changed?.Invoke(snapshot);
        return snapshot;
    }

    public bool TrySave(out string? error)
    {
        error = null;
        AppSettings snapshot = GetSnapshot();
        string? tempPath = null;

        try
        {
            string? directory = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(snapshot, JsonOptions);
            tempPath = SettingsPath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, SettingsPath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            try
            {
                if (tempPath is not null && File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Ignore cleanup failures.
            }

            return false;
        }
    }
}
