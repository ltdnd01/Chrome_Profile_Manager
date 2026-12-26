using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Core.Profiles;
using Xunit;

namespace ChromeProfileDock.Tests.Profiles;

public class ChromeAumiMatcherTests
{
    private static readonly string[] KnownProfiles = ["Default", "Profile 3", "Profile 10", "Profile 13"];

    [Fact]
    public void MatchWindow_ExtractsExactProfileWithSpacesFromRelaunchCommand()
    {
        var window = new ChromeWindowMetadata(
            Handle: 101,
            Title: "GitHub - Dũng (01) - Google Chrome",
            AppUserModelId: "Chrome.UserData.Profile3",
            RelaunchCommand: "\"C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe\" --profile-directory=\"Profile 3\"",
            RelaunchIconResource: @"C:\Users\DUNGLT\AppData\Local\Google\Chrome\User Data\Profile 3\Google Profile.ico,0",
            RelaunchDisplayName: "Dũng (01) - Chrome");

        var result = ChromeAumiMatcher.MatchWindow(window, KnownProfiles, excludePwaApps: true);

        Assert.True(result.ShouldManage);
        Assert.False(result.IsPwaApp);
        Assert.Equal("Profile 3", result.ProfileId);
    }

    [Fact]
    public void MatchWindow_ResolvesSanitizedAumiToKnownProfileWithSpaceWhenRelaunchCommandMissing()
    {
        var window = new ChromeWindowMetadata(
            Handle: 102,
            Title: "Docs - Google Chrome",
            AppUserModelId: "Chrome.UserData.Profile13",
            RelaunchCommand: null,
            RelaunchIconResource: null,
            RelaunchDisplayName: null);

        var result = ChromeAumiMatcher.MatchWindow(window, KnownProfiles, excludePwaApps: true);

        Assert.True(result.ShouldManage);
        Assert.Equal("Profile 13", result.ProfileId);
    }

    [Fact]
    public void MatchWindow_MapsBaseChromeAumiToDefaultProfile()
    {
        var window = new ChromeWindowMetadata(
            Handle: 103,
            Title: "New Tab - Google Chrome",
            AppUserModelId: "Chrome",
            RelaunchCommand: null,
            RelaunchIconResource: null,
            RelaunchDisplayName: null);

        var result = ChromeAumiMatcher.MatchWindow(window, KnownProfiles, excludePwaApps: true);

        Assert.True(result.ShouldManage);
        Assert.Equal("Default", result.ProfileId);
    }

    [Fact]
    public void MatchWindow_ExcludesStandalonePwaWindowByDefault()
    {
        var pwaWindow = new ChromeWindowMetadata(
            Handle: 104,
            Title: "ChatGPT",
            AppUserModelId: "Chrome._crx_jboldbekmmpoilc.UserData.Profile10",
            RelaunchCommand: null,
            RelaunchIconResource: null,
            RelaunchDisplayName: null);

        var excludedResult = ChromeAumiMatcher.MatchWindow(pwaWindow, KnownProfiles, excludePwaApps: true);
        var includedResult = ChromeAumiMatcher.MatchWindow(pwaWindow, KnownProfiles, excludePwaApps: false);

        Assert.True(excludedResult.IsPwaApp);
        Assert.False(excludedResult.ShouldManage);

        Assert.True(includedResult.IsPwaApp);
        Assert.True(includedResult.ShouldManage);
        Assert.Equal("Profile 10", includedResult.ProfileId);
    }

    [Fact]
    public void MatchWindow_AssignsFallbackBucketForIncognitoOrUntaggedBrowserWindows()
    {
        var incognito = new ChromeWindowMetadata(
            Handle: 105,
            Title: "New Incognito Tab - Google Chrome",
            AppUserModelId: null,
            RelaunchCommand: null,
            RelaunchIconResource: null,
            RelaunchDisplayName: null);

        var result = ChromeAumiMatcher.MatchWindow(incognito, KnownProfiles, excludePwaApps: true);

        Assert.True(result.ShouldManage);
        Assert.False(result.IsPwaApp);
        Assert.Equal(ChromeProfileInfo.FallbackProfileId, result.ProfileId);
    }

    [Fact]
    public void MatchWindow_MapsPerUserHashedChromeAumiToDefaultAndIconFallbackAndRejectsCommandLinePwa()
    {
        var perUserDefault = new ChromeWindowMetadata(
            Handle: 201,
            Title: "Per-User Chrome - Google Chrome",
            AppUserModelId: "Chrome.3GT7K2ABCD1234",
            RelaunchCommand: null,
            RelaunchIconResource: null,
            RelaunchDisplayName: null);

        var iconOnlyWindow = new ChromeWindowMetadata(
            Handle: 202,
            Title: "Icon Fallback - Google Chrome",
            AppUserModelId: null,
            RelaunchCommand: null,
            RelaunchIconResource: @"C:\Users\DUNGLT\AppData\Local\Google\Chrome\User Data\Profile 13\Google Profile.ico,0",
            RelaunchDisplayName: null);

        var cmdPwaWindow = new ChromeWindowMetadata(
            Handle: 203,
            Title: "Linear PWA",
            AppUserModelId: null,
            RelaunchCommand: "\"C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe\" --profile-directory=Default --app-id=abcdef",
            RelaunchIconResource: null,
            RelaunchDisplayName: null);

        Assert.Equal("Default", ChromeAumiMatcher.MatchWindow(perUserDefault, KnownProfiles, excludePwaApps: true).ProfileId);
        Assert.Equal("Profile 13", ChromeAumiMatcher.MatchWindow(iconOnlyWindow, KnownProfiles, excludePwaApps: true).ProfileId);

        var pwaMatch = ChromeAumiMatcher.MatchWindow(cmdPwaWindow, KnownProfiles, excludePwaApps: true);
        Assert.True(pwaMatch.IsPwaApp);
        Assert.False(pwaMatch.ShouldManage);
    }
}
