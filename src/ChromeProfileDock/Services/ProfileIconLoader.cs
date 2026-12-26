using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ChromeProfileDock.Core.Models;

namespace ChromeProfileDock.Services;

public sealed class ProfileIconLoader
{
    private const long MaxIconFileBytes = 4L * 1024 * 1024;
    private const long DiskTimestampCheckIntervalMs = 15_000;

    private sealed record CachedIconEntry(
        DateTime LastWriteUtc,
        long LastCheckedTickMs,
        ImageSource? Image);

    private readonly Dictionary<string, CachedIconEntry> _cache = new(StringComparer.OrdinalIgnoreCase);

    public ImageSource GetProfileIcon(ChromeProfileInfo profile)
    {
        var fromIco = TryLoadSafeLocalImage(profile.IconPath);
        if (fromIco is not null)
        {
            return fromIco;
        }

        var fromAvatar = TryLoadSafeLocalImage(profile.AvatarPicturePath);
        if (fromAvatar is not null)
        {
            return fromAvatar;
        }

        return RenderFallbackBadge(profile);
    }

    private ImageSource? TryLoadSafeLocalImage(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) ||
            filePath.StartsWith(@"\\", StringComparison.Ordinal) ||
            !Path.IsPathFullyQualified(filePath))
        {
            return null;
        }

        var nowTicks = Environment.TickCount64;
        if (_cache.TryGetValue(filePath, out var cached) &&
            (nowTicks - cached.LastCheckedTickMs) < DiskTimestampCheckIntervalMs)
        {
            return cached.Image;
        }

        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists || info.Length is <= 0 or > MaxIconFileBytes)
            {
                _cache[filePath] = new CachedIconEntry(DateTime.MinValue, nowTicks, null);
                return null;
            }

            var lastWrite = info.LastWriteTimeUtc;
            if (cached?.Image is not null && cached.LastWriteUtc == lastWrite)
            {
                _cache[filePath] = cached with { LastCheckedTickMs = nowTicks };
                return cached.Image;
            }

            byte[] rawBytes;
            using (var fileStream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            {
                if (fileStream.Length is <= 0 or > MaxIconFileBytes)
                {
                    return null;
                }

                rawBytes = new byte[(int)fileStream.Length];
                var offset = 0;
                while (offset < rawBytes.Length)
                {
                    var read = fileStream.Read(rawBytes, offset, rawBytes.Length - offset);
                    if (read == 0)
                    {
                        break;
                    }

                    offset += read;
                }
            }

            using var memoryStream = new MemoryStream(rawBytes);
            var decoder = BitmapDecoder.Create(
                memoryStream,
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);

            var bestFrame = decoder.Frames
                .OrderByDescending(f => f.PixelWidth)
                .FirstOrDefault(f => f.PixelWidth is >= 48 and <= 128)
                ?? decoder.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();

            if (bestFrame is null)
            {
                return null;
            }

            var frozenCopy = new WriteableBitmap(bestFrame);
            frozenCopy.Freeze();
            _cache[filePath] = new CachedIconEntry(lastWrite, nowTicks, frozenCopy);
            return frozenCopy;
        }
        catch
        {
            return null;
        }
    }

    private ImageSource RenderFallbackBadge(ChromeProfileInfo profile)
    {
        var cacheKey = $"fallback::{profile.ProfileId}::{profile.DisplayName}::{profile.HighlightColorArgb}";
        if (_cache.TryGetValue(cacheKey, out var existing) && existing.Image is not null)
        {
            return existing.Image;
        }

        var color = System.Windows.Media.Color.FromArgb(
            (byte)((profile.HighlightColorArgb >> 24) & 0xFF),
            (byte)((profile.HighlightColorArgb >> 16) & 0xFF),
            (byte)((profile.HighlightColorArgb >> 8) & 0xFF),
            (byte)(profile.HighlightColorArgb & 0xFF));

        var initials = ExtractTextElementsInitials(profile.DisplayName);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            var borderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(70, 255, 255, 255));
            borderBrush.Freeze();
            var pen = new System.Windows.Media.Pen(borderBrush, 2);
            pen.Freeze();

            dc.DrawRoundedRectangle(brush, pen, new Rect(2, 2, 60, 60), 16, 16);

            var formatted = new FormattedText(
                initials,
                CultureInfo.CurrentUICulture,
                System.Windows.FlowDirection.LeftToRight,
                new Typeface(new System.Windows.Media.FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                22,
                System.Windows.Media.Brushes.White,
                1.25);

            var textX = (64 - formatted.Width) / 2.0;
            var textY = (64 - formatted.Height) / 2.0;
            dc.DrawText(formatted, new System.Windows.Point(textX, textY));
        }

        var rtb = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        _cache[cacheKey] = new CachedIconEntry(DateTime.MinValue, long.MaxValue / 2, rtb);
        return rtb;
    }

    private static string ExtractTextElementsInitials(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return "C";
        }

        var parts = displayName
            .Split([' ', '(', ')', '-', '_'], StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Length > 0)
            .ToArray();

        if (parts.Length == 0)
        {
            return FirstGraphemes(displayName.Trim(), 1).ToUpperInvariant();
        }

        if (parts.Length == 1)
        {
            return FirstGraphemes(parts[0], 2).ToUpperInvariant();
        }

        return string.Concat(
            FirstGraphemes(parts[0], 1).ToUpperInvariant(),
            FirstGraphemes(parts[^1], 1).ToUpperInvariant());
    }

    private static string FirstGraphemes(string text, int maxElements)
    {
        var enumerator = StringInfo.GetTextElementEnumerator(text);
        var collected = new List<string>(maxElements);
        while (enumerator.MoveNext() && collected.Count < maxElements)
        {
            collected.Add(enumerator.GetTextElement());
        }

        return string.Concat(collected);
    }
}
