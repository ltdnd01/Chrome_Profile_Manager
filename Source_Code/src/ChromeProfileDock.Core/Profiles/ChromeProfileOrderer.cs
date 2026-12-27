using ChromeProfileDock.Core.Models;

namespace ChromeProfileDock.Core.Profiles;

public static class ChromeProfileOrderer
{
    public static List<string> NormalizeOrder(IEnumerable<string>? profileOrder)
    {
        if (profileOrder is null)
        {
            return [];
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawId in profileOrder)
        {
            if (string.IsNullOrWhiteSpace(rawId))
            {
                continue;
            }

            var trimmed = rawId.Trim();
            if (seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }

    public static List<ChromeProfileInfo> OrderProfiles(
        IReadOnlyList<ChromeProfileInfo> profiles,
        IReadOnlyList<string>? preferredOrder)
    {
        ArgumentNullException.ThrowIfNull(profiles);

        if (profiles.Count <= 1 || preferredOrder is null || preferredOrder.Count == 0)
        {
            return [.. profiles];
        }

        var rankById = BuildRankLookup(preferredOrder);
        if (rankById.Count == 0)
        {
            return [.. profiles];
        }

        return profiles
            .Select((profile, originalIndex) => (
                Profile: profile,
                OriginalIndex: originalIndex,
                Rank: rankById.TryGetValue(profile.ProfileId, out var r) ? r : int.MaxValue))
            .OrderBy(x => x.Profile.IsSyntheticFallback ? 1 : 0)
            .ThenBy(x => x.Rank)
            .ThenBy(x => x.OriginalIndex)
            .Select(x => x.Profile)
            .ToList();
    }

    public static List<string> ReorderId(IReadOnlyList<string> orderedIds, string sourceProfileId, int targetIndex)
    {
        ArgumentNullException.ThrowIfNull(orderedIds);

        var list = NormalizeOrder(orderedIds);
        if (list.Count <= 1 || string.IsNullOrWhiteSpace(sourceProfileId))
        {
            return list;
        }

        var sourceIndex = list.FindIndex(id => string.Equals(id, sourceProfileId, StringComparison.OrdinalIgnoreCase));
        if (sourceIndex < 0)
        {
            return list;
        }

        var clampedTarget = Math.Clamp(targetIndex, 0, list.Count - 1);
        if (sourceIndex == clampedTarget)
        {
            return list;
        }

        var item = list[sourceIndex];
        list.RemoveAt(sourceIndex);
        list.Insert(clampedTarget, item);
        return list;
    }

    public static List<string> MoveRelativeToVisibleNeighbor(
        IReadOnlyList<string> fullOrder,
        IReadOnlyList<string> visibleOrder,
        string profileId,
        int direction)
    {
        ArgumentNullException.ThrowIfNull(fullOrder);
        ArgumentNullException.ThrowIfNull(visibleOrder);

        var result = NormalizeOrder(fullOrder);
        foreach (var visibleId in NormalizeOrder(visibleOrder))
        {
            if (!result.Contains(visibleId, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(visibleId);
            }
        }

        if (direction == 0 || result.Count <= 1 || string.IsNullOrWhiteSpace(profileId))
        {
            return result;
        }

        var visibleList = NormalizeOrder(visibleOrder);
        var visibleIndex = visibleList.FindIndex(id => string.Equals(id, profileId, StringComparison.OrdinalIgnoreCase));
        if (visibleIndex < 0)
        {
            return result;
        }

        var neighborVisibleIndex = visibleIndex + Math.Sign(direction);
        if (neighborVisibleIndex < 0 || neighborVisibleIndex >= visibleList.Count)
        {
            return result;
        }

        var neighborId = visibleList[neighborVisibleIndex];
        var currentIndex = result.FindIndex(id => string.Equals(id, profileId, StringComparison.OrdinalIgnoreCase));
        if (currentIndex < 0)
        {
            return result;
        }

        var movedId = result[currentIndex];
        result.RemoveAt(currentIndex);

        var neighborIndex = result.FindIndex(id => string.Equals(id, neighborId, StringComparison.OrdinalIgnoreCase));
        if (neighborIndex < 0)
        {
            result.Insert(currentIndex, movedId);
            return result;
        }

        var insertIndex = direction < 0 ? neighborIndex : neighborIndex + 1;
        result.Insert(insertIndex, movedId);
        return result;
    }

    public static bool SequenceEqualIgnoreCase(IReadOnlyList<string>? left, IReadOnlyList<string>? right)
    {
        var a = left ?? [];
        var b = right ?? [];
        if (a.Count != b.Count)
        {
            return false;
        }

        for (var i = 0; i < a.Count; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static Dictionary<string, int> BuildRankLookup(IReadOnlyList<string> preferredOrder)
    {
        var rankById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var rank = 0;
        foreach (var rawId in preferredOrder)
        {
            if (string.IsNullOrWhiteSpace(rawId))
            {
                continue;
            }

            var trimmed = rawId.Trim();
            if (!rankById.ContainsKey(trimmed))
            {
                rankById[trimmed] = rank++;
            }
        }

        return rankById;
    }
}
