using System.Text.Json;
using System.Text.Json.Serialization;
using ChromeProfileDock.Core.Models;

namespace ChromeProfileDock.Core.Settings;

public sealed class JsonDockSettingsStore(string settingsFilePath)
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public string SettingsFilePath { get; } = settingsFilePath;

    public static string ResolveUnifiedSettingsFilePath(string baseDirectory)
    {
        // Anchor settings.json at the workspace root when running from bin/ or publish/ inside the repo,
        // falling back to baseDirectory when copied elsewhere as a standalone portable folder.
        var dir = new DirectoryInfo(baseDirectory);
        for (var depth = 0; depth < 8 && dir is not null; depth++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Source_Code", "ChromeProfileDock.sln")))
            {
                return Path.Combine(dir.FullName, "data", "settings.json");
            }

            if (File.Exists(Path.Combine(dir.FullName, "ChromeProfileDock.sln")))
            {
                if (string.Equals(dir.Name, "Source_Code", StringComparison.OrdinalIgnoreCase) &&
                    dir.Parent is not null &&
                    (File.Exists(Path.Combine(dir.Parent.FullName, "start.bat")) ||
                     Directory.Exists(Path.Combine(dir.Parent.FullName, ".git")) ||
                     File.Exists(Path.Combine(dir.Parent.FullName, ".git"))))
                {
                    return Path.Combine(dir.Parent.FullName, "data", "settings.json");
                }

                return Path.Combine(dir.FullName, "data", "settings.json");
            }

            dir = dir.Parent;
        }

        return Path.Combine(baseDirectory, "data", "settings.json");
    }

    public DockSettings Load()
    {
        if (string.IsNullOrWhiteSpace(SettingsFilePath) || !File.Exists(SettingsFilePath))
        {
            return new DockSettings().Normalize();
        }

        try
        {
            var json = File.ReadAllText(SettingsFilePath);
            var loaded = JsonSerializer.Deserialize<DockSettings>(json, SerializerOptions);
            return (loaded ?? new DockSettings()).Normalize();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new DockSettings().Normalize();
        }
    }

    public bool Save(DockSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized = settings.Clone().Normalize();
        var tempFile = $"{SettingsFilePath}.{Guid.NewGuid():N}.tmp";

        try
        {
            var directory = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(normalized, SerializerOptions);
            File.WriteAllText(tempFile, json);
            File.Move(tempFile, SettingsFilePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
            catch
            {
            }

            return false;
        }
    }
}
