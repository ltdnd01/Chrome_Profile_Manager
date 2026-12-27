using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Core.Profiles;
using Xunit;

namespace ChromeProfileDock.Tests.Profiles;

public class ChromeProfileOrdererTests
{
    private static ChromeProfileInfo Profile(string id, string name, bool isFallback = false) =>
        new(id, name, null, ChromeProfileInfo.DefaultAccentArgb, null, null, 0, IsSyntheticFallback: isFallback);

    [Fact]
    public void NormalizeOrder_TrimsIgnoresBlanksAndDeduplicatesCaseInsensitively()
    {
        var normalized = ChromeProfileOrderer.NormalizeOrder(
            ["  Profile 3 ", "", "   ", "default", "PROFILE 3", "Default", "Profile 1"]);

        Assert.Equal(["Profile 3", "default", "Profile 1"], normalized);
    }

    [Fact]
    public void OrderProfiles_PlacesPreferredProfilesFirstAppendsNewOnesAndKeepsFallbackLast()
    {
        var profiles = new[]
        {
            Profile("Default", "Main"),
            Profile("Profile 1", "Work"),
            Profile("Profile 2", "Personal"),
            Profile(ChromeProfileInfo.FallbackProfileId, "Other", isFallback: true),
            Profile("Profile 3", "Dev")
        };

        var ordered = ChromeProfileOrderer.OrderProfiles(
            profiles,
            ["profile 2", "Profile 99", "Default"]);

        Assert.Equal(
            ["Profile 2", "Default", "Profile 1", "Profile 3", ChromeProfileInfo.FallbackProfileId],
            ordered.Select(p => p.ProfileId).ToArray());
    }

    [Fact]
    public void ReorderId_MovesItemToClampedTargetIndex()
    {
        var ids = new[] { "Default", "Profile 1", "Profile 2", "Profile 3" };

        Assert.Equal(
            ["Profile 2", "Default", "Profile 1", "Profile 3"],
            ChromeProfileOrderer.ReorderId(ids, "Profile 2", 0));

        Assert.Equal(
            ["Default", "Profile 2", "Profile 3", "Profile 1"],
            ChromeProfileOrderer.ReorderId(ids, "Profile 1", 99));
    }

    [Fact]
    public void MoveRelativeToVisibleNeighbor_JumpsPastHiddenProfilesInBothDirections()
    {
        // Profile 1 and Profile 2 are hidden, so visible dock items are [Default, Profile 3, Profile 4].
        var fullOrder = new[] { "Default", "Profile 1", "Profile 2", "Profile 3", "Profile 4" };
        var visibleOrder = new[] { "Default", "Profile 3", "Profile 4" };

        var movedLeft = ChromeProfileOrderer.MoveRelativeToVisibleNeighbor(fullOrder, visibleOrder, "Profile 3", -1);
        Assert.Equal(["Profile 3", "Default", "Profile 1", "Profile 2", "Profile 4"], movedLeft);

        var movedRight = ChromeProfileOrderer.MoveRelativeToVisibleNeighbor(fullOrder, visibleOrder, "Default", 1);
        Assert.Equal(["Profile 1", "Profile 2", "Profile 3", "Default", "Profile 4"], movedRight);

        // Moving past edges is a safe no-op.
        Assert.Equal(fullOrder, ChromeProfileOrderer.MoveRelativeToVisibleNeighbor(fullOrder, visibleOrder, "Default", -1));
        Assert.Equal(fullOrder, ChromeProfileOrderer.MoveRelativeToVisibleNeighbor(fullOrder, visibleOrder, "Profile 4", 1));
    }
}
