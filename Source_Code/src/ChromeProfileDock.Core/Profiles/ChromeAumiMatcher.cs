using System.Text.RegularExpressions;
using ChromeProfileDock.Core.Models;

namespace ChromeProfileDock.Core.Profiles;

public static partial class ChromeAumiMatcher
{
    private const string UserDataMarker = ".UserData.";

    [GeneratedRegex(@"--profile-directory=(?:""([^""]+)""|([^\s""]+))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProfileDirectoryArgRegex();

    [GeneratedRegex(@"^Profile(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CompactProfileIdRegex();

    [GeneratedRegex(@"^Chrome(?:Beta|Dev|Canary|SxS)?(?:\.[A-Za-z0-9]+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BaseChromeDefaultAumiRegex();

    public static WindowMatchResult MatchWindow(
        ChromeWindowMetadata window,
        IReadOnlyCollection<string> knownProfileIds,
        bool excludePwaApps = true)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(knownProfileIds);

        var isPwa = IsPwaWindow(window);
        var profileId = ResolveProfileId(window, knownProfileIds) ?? ChromeProfileInfo.FallbackProfileId;
        var shouldManage = !(isPwa && excludePwaApps);

        return new WindowMatchResult(
            ShouldManage: shouldManage,
            IsPwaApp: isPwa,
            ProfileId: profileId);
    }

    public static bool IsPwaWindow(ChromeWindowMetadata window)
    {
        if (!string.IsNullOrWhiteSpace(window.AppUserModelId) &&
            window.AppUserModelId.Contains("._crx_", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(window.RelaunchCommand) &&
            (window.RelaunchCommand.Contains("--app-id=", StringComparison.OrdinalIgnoreCase) ||
             window.RelaunchCommand.Contains("--app=", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }

    private static string? ResolveProfileId(
        ChromeWindowMetadata window,
        IReadOnlyCollection<string> knownProfileIds)
    {
        var fromCommand = TryExtractFromRelaunchCommand(window.RelaunchCommand);
        if (!string.IsNullOrWhiteSpace(fromCommand))
        {
            return MatchCanonicalProfileId(fromCommand, knownProfileIds);
        }

        var fromIcon = TryExtractFromIconResource(window.RelaunchIconResource);
        if (!string.IsNullOrWhiteSpace(fromIcon))
        {
            return MatchCanonicalProfileId(fromIcon, knownProfileIds);
        }

        var fromAumi = TryExtractFromAumi(window.AppUserModelId, knownProfileIds);
        if (!string.IsNullOrWhiteSpace(fromAumi))
        {
            return fromAumi;
        }

        return null;
    }

    private static string? TryExtractFromRelaunchCommand(string? relaunchCommand)
    {
        if (string.IsNullOrWhiteSpace(relaunchCommand))
        {
            return null;
        }

        var match = ProfileDirectoryArgRegex().Match(relaunchCommand);
        if (!match.Success)
        {
            return null;
        }

        var extracted = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        return SanitizeDirectorySegment(extracted);
    }

    private static string? TryExtractFromIconResource(string? iconResource)
    {
        if (string.IsNullOrWhiteSpace(iconResource))
        {
            return null;
        }

        var cleaned = iconResource.Trim().Trim('"');
        if (cleaned.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return null;
        }

        var commaIndex = cleaned.LastIndexOf(',');
        if (commaIndex > 0)
        {
            cleaned = cleaned[..commaIndex].Trim().Trim('"');
        }

        var fileName = Path.GetFileName(cleaned);
        if (!string.Equals(fileName, "Google Profile.ico", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var parentDir = Path.GetDirectoryName(cleaned);
        var folderName = string.IsNullOrWhiteSpace(parentDir) ? null : Path.GetFileName(parentDir);
        return SanitizeDirectorySegment(folderName);
    }

    private static string? TryExtractFromAumi(string? aumi, IReadOnlyCollection<string> knownProfileIds)
    {
        if (string.IsNullOrWhiteSpace(aumi))
        {
            return null;
        }

        var trimmed = aumi.Trim();
        var markerIndex = trimmed.IndexOf(UserDataMarker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex >= 0)
        {
            var suffix = trimmed[(markerIndex + UserDataMarker.Length)..].Trim();
            if (string.IsNullOrWhiteSpace(suffix))
            {
                return null;
            }

            var normalizedSuffix = NormalizeForAumiComparison(suffix);
            foreach (var known in knownProfileIds)
            {
                if (string.Equals(NormalizeForAumiComparison(known), normalizedSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    return known;
                }
            }

            var compactMatch = CompactProfileIdRegex().Match(suffix);
            if (compactMatch.Success)
            {
                return $"Profile {compactMatch.Groups[1].Value}";
            }

            return SanitizeDirectorySegment(suffix);
        }

        // Handle both system-wide ("Chrome") and per-user hashed installs ("Chrome.3GT7K2...") for Default profile.
        if (!trimmed.Contains("._crx_", StringComparison.OrdinalIgnoreCase) &&
            BaseChromeDefaultAumiRegex().IsMatch(trimmed))
        {
            return MatchCanonicalProfileId("Default", knownProfileIds);
        }

        return null;
    }

    private static string NormalizeForAumiComparison(string value) =>
        value.Replace(" ", string.Empty, StringComparison.Ordinal)
             .Replace("_", string.Empty, StringComparison.Ordinal);

    private static string MatchCanonicalProfileId(string candidate, IReadOnlyCollection<string> knownProfileIds)
    {
        foreach (var known in knownProfileIds)
        {
            if (string.Equals(known, candidate, StringComparison.OrdinalIgnoreCase))
            {
                return known;
            }
        }

        return candidate;
    }

    private static string? SanitizeDirectorySegment(string? segment)
    {
        if (!ChromeLocalStateParser.IsSafeFileNameSegment(segment))
        {
            return null;
        }

        return segment!.Trim();
    }
}
