namespace ChromeProfileDock.Core.Models;

public sealed record ChromeProfileInfo(
    string ProfileId,
    string DisplayName,
    string? AccountName,
    uint HighlightColorArgb,
    string? IconPath,
    string? AvatarPicturePath,
    double ActiveTime,
    bool IsSyntheticFallback = false)
{
    public const string FallbackProfileId = "__other__";
    public const uint DefaultAccentArgb = 0xFF3B82F6;

    public static ChromeProfileInfo CreateFallback() =>
        new(
            ProfileId: FallbackProfileId,
            DisplayName: "Cửa sổ khác",
            AccountName: "Ẩn danh / Khách",
            HighlightColorArgb: 0xFF64748B,
            IconPath: null,
            AvatarPicturePath: null,
            ActiveTime: 0,
            IsSyntheticFallback: true);
}

public sealed record ChromeWindowMetadata(
    nint Handle,
    string Title,
    string? AppUserModelId,
    string? RelaunchCommand,
    string? RelaunchIconResource,
    string? RelaunchDisplayName,
    bool IsMinimized = false,
    bool IsForeground = false);

public sealed record WindowMatchResult(
    bool ShouldManage,
    bool IsPwaApp,
    string ProfileId);
