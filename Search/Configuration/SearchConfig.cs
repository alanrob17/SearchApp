using System.Text.Json;

namespace Search.Configuration;

/// <summary>
/// Application settings controlling where and how training projects are searched.
/// </summary>
public sealed record SearchConfig(
    string RootDirectory,
    IReadOnlyList<string> ExcludedFolders,
    bool CacheEnabled = true,
    string? CacheDirectory = null)
{
    public static SearchConfig Default { get; } = new(
        @"G:\Training",
        ["_Training_CleanUp", "Youtube"],
        CacheEnabled: true,
        CacheDirectory: null);
}

/// <summary>
/// Loads <see cref="SearchConfig"/> from <c>appsettings.json</c> and environment variable overrides.
/// </summary>
public static class SearchConfigLoader
{
    private const string RootEnvVar = "SEARCH_ROOT_DIRECTORY";
    private const string ExcludedEnvVar = "SEARCH_EXCLUDED_FOLDERS";
    private const string CacheEnabledEnvVar = "SEARCH_CACHE_ENABLED";
    private const string CacheDirectoryEnvVar = "SEARCH_CACHE_DIRECTORY";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static SearchConfig Load(string? configFilePath = null, Func<string, string?>? getEnv = null)
    {
        configFilePath ??= Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        getEnv ??= Environment.GetEnvironmentVariable;

        var rootDirectory = SearchConfig.Default.RootDirectory;
        IReadOnlyList<string> excludedFolders = SearchConfig.Default.ExcludedFolders;
        bool cacheEnabled = SearchConfig.Default.CacheEnabled;
        string? cacheDirectory = SearchConfig.Default.CacheDirectory;

        if (File.Exists(configFilePath))
        {
            AppSettingsDocument? document;
            try
            {
                var json = File.ReadAllText(configFilePath);
                document = JsonSerializer.Deserialize<AppSettingsDocument>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(
                    $"Failed to parse configuration file '{configFilePath}': {ex.Message}",
                    ex);
            }

            if (document?.Search is not null)
            {
                if (!string.IsNullOrWhiteSpace(document.Search.RootDirectory))
                {
                    rootDirectory = document.Search.RootDirectory.Trim();
                }

                if (document.Search.ExcludedFolders is not null)
                {
                    excludedFolders = document.Search.ExcludedFolders
                        .Where(folder => !string.IsNullOrWhiteSpace(folder))
                        .Select(folder => folder.Trim())
                        .ToArray();
                }

                if (document.Search.CacheEnabled.HasValue)
                {
                    cacheEnabled = document.Search.CacheEnabled.Value;
                }

                if (!string.IsNullOrWhiteSpace(document.Search.CacheDirectory))
                {
                    cacheDirectory = document.Search.CacheDirectory.Trim();
                }
            }
        }

        var envRoot = getEnv(RootEnvVar);
        if (!string.IsNullOrWhiteSpace(envRoot))
        {
            rootDirectory = envRoot.Trim();
        }

        var envExcluded = getEnv(ExcludedEnvVar);
        if (!string.IsNullOrWhiteSpace(envExcluded))
        {
            excludedFolders = envExcluded.Split(
                '|',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        var envCacheEnabled = getEnv(CacheEnabledEnvVar);
        if (!string.IsNullOrWhiteSpace(envCacheEnabled))
        {
            if (TryParseBool(envCacheEnabled.Trim(), out bool parsedCacheEnabled))
            {
                cacheEnabled = parsedCacheEnabled;
            }
        }

        var envCacheDir = getEnv(CacheDirectoryEnvVar);
        if (!string.IsNullOrWhiteSpace(envCacheDir))
        {
            cacheDirectory = envCacheDir.Trim();
        }

        return new SearchConfig(rootDirectory, excludedFolders, cacheEnabled, cacheDirectory);
    }

    private static bool TryParseBool(string value, out bool result)
    {
        if (value.Equals("true", StringComparison.OrdinalIgnoreCase) || value == "1")
        {
            result = true;
            return true;
        }

        if (value.Equals("false", StringComparison.OrdinalIgnoreCase) || value == "0")
        {
            result = false;
            return true;
        }

        result = false;
        return false;
    }

    private sealed class AppSettingsDocument
    {
        public SearchSection? Search { get; set; }
    }

    private sealed class SearchSection
    {
        public string? RootDirectory { get; set; }
        public List<string>? ExcludedFolders { get; set; }
        public bool? CacheEnabled { get; set; }
        public string? CacheDirectory { get; set; }
    }
}
