using System.Xml.Linq;
using UnpackStation.Localization;
using Xunit;

namespace UnpackStation.Tests;

public class LocalizationTests
{
    [Fact]
    public void LanguageText_LoadsBothCulturesFromResources()
    {
        Assert.Equal("Package details", LanguageText.GetForLanguage("en-US", "Main_PackageDetails_Title"));
        Assert.Equal("包信息", LanguageText.GetForLanguage("zh-CN", "Main_PackageDetails_Title"));
        Assert.Equal("Ready to start extraction", LanguageText.GetForLanguage("en-US", "Status_ReadyToStart"));
        Assert.Equal("可以开始解包", LanguageText.GetForLanguage("zh-CN", "Status_ReadyToStart"));
    }

    [Fact]
    public void LanguageText_FormatsStringsWithRequestedCulture()
    {
        Assert.Equal("2 files", LanguageText.GetForLanguage("en-US", "Progress_Files", 2));
        Assert.Equal("1 / 2 个文件", LanguageText.GetForLanguage("zh-CN", "Progress_FileCount", 1, 2));
    }

    [Fact]
    public void ResourceFiles_HaveTheSameKeys()
    {
        var resources = FindResourcesDirectory();
        var neutral = LoadKeys(Path.Combine(resources, "Strings.resx"));
        var chinese = LoadKeys(Path.Combine(resources, "Strings.zh-CN.resx"));

        Assert.NotEmpty(neutral);
        Assert.Equal(neutral.OrderBy(key => key), chinese.OrderBy(key => key));
    }

    private static string FindResourcesDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "Resources");
            if (File.Exists(Path.Combine(candidate, "Strings.resx")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException($"Could not locate src/Resources from {AppContext.BaseDirectory}");
    }

    private static IEnumerable<string> LoadKeys(string path) =>
        XDocument.Load(path).Descendants("data").Select(data => (string?)data.Attribute("name") ?? string.Empty);
}
