using Microsoft.Win32;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IFY.PrintToRemarkable;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppConfig))]
internal partial class AppConfigJsonContext : JsonSerializerContext
{
}

internal sealed class AppConfig
{
    public string? RemarkableExePath { get; set; }

    private static string ConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PrintToRemarkable",
        "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                return JsonSerializer.Deserialize(json, AppConfigJsonContext.Default.AppConfig) ?? new AppConfig();
            }
        }
        catch
        {
            // Ignore corrupt config
        }

        return new AppConfig();
    }

    public void Save()
    {
        var dir = Path.GetDirectoryName(ConfigPath)!;
        Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(this, AppConfigJsonContext.Default.AppConfig);
        File.WriteAllText(ConfigPath, json);
    }

    public static string? DiscoverRemarkableExe(AppConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.RemarkableExePath) && File.Exists(config.RemarkableExePath))
        {
            return config.RemarkableExePath;
        }

        string[] candidates =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "reMarkable", "reMarkable.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "reMarkable", "reMarkable.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "reMarkable", "reMarkable.exe"),
        ];

        foreach (var path in candidates)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                return path;
            }
        }

        return tryFindInRegistry(Registry.CurrentUser) ?? tryFindInRegistry(Registry.LocalMachine);
    }

    private static string? tryFindInRegistry(RegistryKey root)
    {
        try
        {
            using var appPathKey = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\reMarkable.exe");
            if (appPathKey?.GetValue(null) is string appPath && File.Exists(appPath))
            {
                return appPath;
            }
        }
        catch
        {
            // Ignore registry access errors
        }

        return null;
    }
}
