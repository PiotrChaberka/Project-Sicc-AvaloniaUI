using System;
using System.IO;
using System.Security;
using System.Text.Json;

namespace Project_SICC.Services;

/// <summary>A per-user UI preference only. This file must never contain business data or credentials.</summary>
internal sealed class NavigationPreferencesStore
{
    internal const bool DefaultVisibility = true;
    private readonly string? _path;

    public NavigationPreferencesStore()
    {
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _path = string.IsNullOrWhiteSpace(localData) ? null :
            Path.Combine(localData, "SICC", "navigation-preferences.json");
    }

    internal NavigationPreferencesStore(string path) => _path = Path.GetFullPath(path);

    internal (bool Visibility, string? Warning) Load()
    {
        try
        {
            if (_path is null) throw new IOException();
            using var stream = File.OpenRead(_path);
            if (stream.Length > 65536) throw new JsonException();
            using var document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("showUnregisteredActivityTools", out var value) ||
                value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new JsonException();

            return (value.GetBoolean(), null);
        }
        catch (FileNotFoundException) { return (DefaultVisibility, null); }
        catch (DirectoryNotFoundException) { return (DefaultVisibility, null); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException)
        {
            return (DefaultVisibility, "Navigation preferences could not be loaded. Safe defaults are in use.");
        }
    }

    /// <summary>Write to a sibling temporary file and publish only after flushing successfully.</summary>
    internal bool TrySave(bool visibility, out string? error)
    {
        error = null;
        string? temporary = null;
        try
        {
            if (_path is null) throw new IOException();
            var directory = Path.GetDirectoryName(_path) ?? throw new IOException();
            Directory.CreateDirectory(directory);
            temporary = Path.Combine(directory, $".navigation-{Guid.NewGuid():N}.tmp");
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new { showUnregisteredActivityTools = visibility },
                    new JsonSerializerOptions { WriteIndented = true });
                stream.Flush(flushToDisk: true);
            }

            // Do not truncate the previous preference if the write fails.
            File.Move(temporary, _path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            error = "Could not save your preference. Existing navigation settings have not changed.";
            return false;
        }
        finally
        {
            if (temporary is not null)
            {
                try { File.Delete(temporary); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { }
            }
        }
    }
}
