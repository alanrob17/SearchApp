using Search.Configuration;
using Xunit;

namespace Search.Tests;

public sealed class SearchConfigLoaderTests : IDisposable
{
    private readonly string _tempDir;

    public SearchConfigLoaderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "SearchConfigTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void Load_MissingConfigFile_ReturnsDefaultConfig()
    {
        var missingPath = Path.Combine(_tempDir, "appsettings.json");

        var config = SearchConfigLoader.Load(missingPath, _ => null);

        Assert.Equal(SearchConfig.Default.RootDirectory, config.RootDirectory);
        Assert.Equal(SearchConfig.Default.ExcludedFolders, config.ExcludedFolders);
    }

    [Fact]
    public void Load_ValidConfigFile_OverridesDefaults()
    {
        var configPath = Path.Combine(_tempDir, "appsettings.json");
        File.WriteAllText(configPath, """
        {
          "Search": {
            "RootDirectory": "D:\\MyTraining",
            "ExcludedFolders": ["Archive", "Temp"]
          }
        }
        """);

        var config = SearchConfigLoader.Load(configPath, _ => null);

        Assert.Equal(@"D:\MyTraining", config.RootDirectory);
        Assert.Equal(["Archive", "Temp"], config.ExcludedFolders);
    }

    [Fact]
    public void Load_EnvironmentVariables_OverrideConfigFileValues()
    {
        var configPath = Path.Combine(_tempDir, "appsettings.json");
        File.WriteAllText(configPath, """
        {
          "Search": {
            "RootDirectory": "D:\\MyTraining",
            "ExcludedFolders": ["Archive"]
          }
        }
        """);

        var env = new Dictionary<string, string?>
        {
            ["SEARCH_ROOT_DIRECTORY"] = @"E:\EnvTraining",
            ["SEARCH_EXCLUDED_FOLDERS"] = "Old | Scratch "
        };

        var config = SearchConfigLoader.Load(configPath, key => env.GetValueOrDefault(key));

        Assert.Equal(@"E:\EnvTraining", config.RootDirectory);
        Assert.Equal(["Old", "Scratch"], config.ExcludedFolders);
    }

    [Fact]
    public void Load_MalformedJson_ThrowsInvalidOperationException()
    {
        var configPath = Path.Combine(_tempDir, "appsettings.json");
        File.WriteAllText(configPath, "{ invalid json");

        Assert.Throws<InvalidOperationException>(() => SearchConfigLoader.Load(configPath, _ => null));
    }

    [Fact]
    public void Load_CacheSettingsFromJsonAndEnvVars_OverrideDefaults()
    {
        var configPath = Path.Combine(_tempDir, "appsettings.json");
        File.WriteAllText(configPath, """
        {
          "Search": {
            "RootDirectory": "D:\\MyTraining",
            "ExcludedFolders": ["Archive"],
            "CacheEnabled": false,
            "CacheDirectory": "D:\\CacheFromJson"
          }
        }
        """);

        var fromJson = SearchConfigLoader.Load(configPath, _ => null);
        Assert.False(fromJson.CacheEnabled);
        Assert.Equal(@"D:\CacheFromJson", fromJson.CacheDirectory);

        var env = new Dictionary<string, string?>
        {
            ["SEARCH_CACHE_ENABLED"] = "1",
            ["SEARCH_CACHE_DIRECTORY"] = @"E:\CacheFromEnv"
        };

        var fromEnv = SearchConfigLoader.Load(configPath, key => env.GetValueOrDefault(key));
        Assert.True(fromEnv.CacheEnabled);
        Assert.Equal(@"E:\CacheFromEnv", fromEnv.CacheDirectory);
    }
}
