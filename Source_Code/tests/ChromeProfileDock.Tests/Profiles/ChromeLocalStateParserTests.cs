using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Core.Profiles;
using Xunit;

namespace ChromeProfileDock.Tests.Profiles;

public class ChromeLocalStateParserTests
{
    [Fact]
    public void ParseJson_ExtractsVietnameseNamesSignedHighlightColorsAndOrdersDefaultFirst()
    {
        const string sampleJson = """
        {
          "profile": {
            "info_cache": {
              "Profile 13": {
                "name": "01 WS",
                "shortcut_name": "01 WS",
                "user_name": "ws01@example.com",
                "profile_highlight_color": -12845056,
                "active_time": 1700000200.5
              },
              "Default": {
                "name": "Person 1",
                "shortcut_name": "Tien Dung (9999)",
                "gaia_name": "Tien Dung",
                "user_name": "dung@example.com",
                "default_avatar_fill_color": -14575885,
                "gaia_picture_file_name": "Google Profile Picture.png",
                "active_time": 1700000500.0
              },
              "Profile 3": {
                "name": "Dũng (01)",
                "gaia_name": "Lê Tiến Dũng",
                "active_time": 1700000100.0
              }
            }
          }
        }
        """;

        var profiles = ChromeLocalStateParser.ParseJson(sampleJson, @"C:\FakeChrome\User Data");

        Assert.Equal(3, profiles.Count);
        Assert.Equal("Default", profiles[0].ProfileId);
        Assert.Equal("Tien Dung (9999)", profiles[0].DisplayName);
        Assert.Equal("dung@example.com", profiles[0].AccountName);
        Assert.Equal(unchecked((uint)-14575885), profiles[0].HighlightColorArgb);
        Assert.Equal(@"C:\FakeChrome\User Data\Default\Google Profile.ico", profiles[0].IconPath);
        Assert.Equal(@"C:\FakeChrome\User Data\Default\Google Profile Picture.png", profiles[0].AvatarPicturePath);

        Assert.Equal("Profile 13", profiles[1].ProfileId);
        Assert.Equal("01 WS", profiles[1].DisplayName);
        Assert.Equal(unchecked((uint)-12845056), profiles[1].HighlightColorArgb);

        Assert.Equal("Profile 3", profiles[2].ProfileId);
        Assert.Equal("Dũng (01)", profiles[2].DisplayName);
        Assert.Equal("Lê Tiến Dũng", profiles[2].AccountName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ invalid json")]
    [InlineData("""{ "other": 123 }""")]
    public void ParseJson_ReturnsEmptyListGracefullyWhenMalformedOrMissingCache(string rawJson)
    {
        var profiles = ChromeLocalStateParser.ParseJson(rawJson, @"C:\FakeChrome\User Data");
        Assert.Empty(profiles);
    }

    [Fact]
    public void ParseJson_RejectsDriveRelativeVolumeSeparatorAndPathTraversalSegments()
    {
        const string maliciousJson = """
        {
          "profile": {
            "info_cache": {
              "D:EvilProfile": { "name": "BadDrive" },
              "..\\Escape": { "name": "BadTraversal" },
              "Default": {
                "name": "Safe",
                "gaia_picture_file_name": "C:leak.png"
              }
            }
          }
        }
        """;

        var profiles = ChromeLocalStateParser.ParseJson(maliciousJson, @"C:\FakeChrome\User Data");

        var only = Assert.Single(profiles);
        Assert.Equal("Default", only.ProfileId);
        Assert.Null(only.AvatarPicturePath);
    }

    [Fact]
    public void LoadFromFile_ReadsSuccessfullyWhileChromeHoldsOpenWriteHandle()
    {
        var scratchDir = Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "..",
            ".important", "scratch-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratchDir);
        var localStateFile = Path.Combine(scratchDir, "Local State");

        try
        {
            const string json = """
            {
              "profile": {
                "info_cache": {
                  "Default": { "shortcut_name": "Locked But Readable" }
                }
              }
            }
            """;

            using var chromeWriterStream = new FileStream(
                localStateFile,
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.ReadWrite);
            using (var writer = new StreamWriter(chromeWriterStream, leaveOpen: true))
            {
                writer.Write(json);
                writer.Flush();
            }

            var profiles = ChromeLocalStateParser.LoadFromFile(localStateFile);
            var loaded = Assert.Single(profiles);
            Assert.Equal("Locked But Readable", loaded.DisplayName);
        }
        finally
        {
            if (Directory.Exists(scratchDir))
            {
                Directory.Delete(scratchDir, recursive: true);
            }
        }
    }
}
