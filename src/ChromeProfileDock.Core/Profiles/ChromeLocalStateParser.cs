using System.Text.Json;
using ChromeProfileDock.Core.Models;

namespace ChromeProfileDock.Core.Profiles;

public static class ChromeLocalStateParser
{
    private const long MaxLocalStateBytes = 32L * 1024 * 1024;
    private static readonly char[] InvalidSegmentChars = Path.GetInvalidFileNameChars();

    private static readonly uint[] FallbackPalette =
    [
        0xFF2563EB, 0xFF0D9488, 0xFFD97706, 0xFFDC2626,
        0xFF0284C7, 0xFF059669, 0xFFEA580C, 0xFF4F46E5
    ];

    public static IReadOnlyList<ChromeProfileInfo> LoadFromFile(string localStatePath)
    {
        if (string.IsNullOrWhiteSpace(localStatePath) ||
            localStatePath.StartsWith(@"\\", StringComparison.Ordinal) ||
            !File.Exists(localStatePath))
        {
            return [];
        }

        var userDataDirectory = Path.GetDirectoryName(localStatePath) ?? string.Empty;

        try
        {
            // Stream directly into JsonDocument without allocating a multi-MB string on the LOH,
            // while allowing Chrome to write or atomically replace Local State concurrently.
            using var stream = new FileStream(
                localStatePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            if (stream.Length is <= 0 or > MaxLocalStateBytes)
            {
                return [];
            }

            using var document = JsonDocument.Parse(stream);
            return ParseDocument(document, userDataDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }

    public static IReadOnlyList<ChromeProfileInfo> ParseJson(string json, string userDataDirectory)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return ParseDocument(document, userDataDirectory);
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static bool IsSafeFileNameSegment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (trimmed is "." or ".." ||
            trimmed.Contains("..", StringComparison.Ordinal) ||
            trimmed.Contains(Path.VolumeSeparatorChar) ||
            trimmed.IndexOfAny(InvalidSegmentChars) >= 0)
        {
            return false;
        }

        return true;
    }

    private static IReadOnlyList<ChromeProfileInfo> ParseDocument(JsonDocument document, string userDataDirectory)
    {
        if (!document.RootElement.TryGetProperty("profile", out var profileElement) ||
            profileElement.ValueKind != JsonValueKind.Object ||
            !profileElement.TryGetProperty("info_cache", out var infoCache) ||
            infoCache.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var results = new List<ChromeProfileInfo>();

        foreach (var property in infoCache.EnumerateObject())
        {
            var profileId = property.Name?.Trim() ?? string.Empty;
            if (!IsSafeFileNameSegment(profileId))
            {
                continue;
            }

            var entry = property.Value;
            if (entry.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var shortcutName = ReadOptionalString(entry, "shortcut_name");
            var name = ReadOptionalString(entry, "name");
            var gaiaName = ReadOptionalString(entry, "gaia_name");
            var userName = ReadOptionalString(entry, "user_name");

            var displayName = FirstNonEmpty(shortcutName, name, gaiaName, profileId)!;
            var accountName = FirstNonEmpty(
                userName,
                !string.Equals(gaiaName, displayName, StringComparison.OrdinalIgnoreCase) ? gaiaName : null);

            var colorArgb = ReadColorArgb(entry, "profile_highlight_color")
                ?? ReadColorArgb(entry, "default_avatar_fill_color")
                ?? PickDeterministicColor(profileId);

            var profileFolder = string.IsNullOrWhiteSpace(userDataDirectory)
                ? profileId
                : Path.Combine(userDataDirectory, profileId);

            var iconPath = Path.Combine(profileFolder, "Google Profile.ico");

            string? avatarPicturePath = null;
            var gaiaPictureFile = ReadOptionalString(entry, "gaia_picture_file_name");
            if (IsSafeFileNameSegment(gaiaPictureFile))
            {
                avatarPicturePath = Path.Combine(profileFolder, gaiaPictureFile!.Trim());
            }

            var activeTime = ReadOptionalDouble(entry, "active_time");

            results.Add(new ChromeProfileInfo(
                ProfileId: profileId,
                DisplayName: displayName,
                AccountName: accountName,
                HighlightColorArgb: colorArgb,
                IconPath: iconPath,
                AvatarPicturePath: avatarPicturePath,
                ActiveTime: activeTime));
        }

        return results
            .OrderBy(p => string.Equals(p.ProfileId, "Default", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(p => p.ProfileId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string? ReadOptionalString(JsonElement obj, string propertyName)
    {
        if (obj.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            var value = prop.GetString()?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        return null;
    }

    private static double ReadOptionalDouble(JsonElement obj, string propertyName)
    {
        if (obj.TryGetProperty(propertyName, out var prop) &&
            prop.ValueKind == JsonValueKind.Number &&
            prop.TryGetDouble(out var number))
        {
            return number;
        }

        return 0;
    }

    private static uint? ReadColorArgb(JsonElement obj, string propertyName)
    {
        if (!obj.TryGetProperty(propertyName, out var prop) || prop.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        if (!prop.TryGetInt64(out var rawValue))
        {
            return null;
        }

        // Chromium serializes SkColor as a signed 32-bit integer in JSON.
        var argb = unchecked((uint)(int)rawValue);
        if (argb == 0)
        {
            return null;
        }

        return (argb & 0xFF000000) == 0 ? (0xFF000000 | argb) : argb;
    }

    private static uint PickDeterministicColor(string profileId)
    {
        uint hash = 17;
        foreach (var ch in profileId)
        {
            hash = unchecked((hash * 31u) + char.ToUpperInvariant(ch));
        }

        var index = (int)(hash % (uint)FallbackPalette.Length);
        return FallbackPalette[index];
    }

    private static string? FirstNonEmpty(params string?[] candidates) =>
        candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c));
}
