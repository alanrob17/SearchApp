using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Search.Caching;

/// <summary>
/// Cached metadata for a single training project directory.
/// </summary>
public sealed record CachedProject(
    string Name,
    string FullPath,
    DateTimeOffset CreatedUtc);

/// <summary>
/// Cached snapshot of a company directory keyed by its <see cref="LastWriteTimeUtc"/>.
/// </summary>
public sealed record CachedCompany(
    string Name,
    string FullPath,
    DateTimeOffset LastWriteTimeUtc,
    IReadOnlyList<CachedProject> Projects);

/// <summary>
/// Persisted local index document for incremental per-company search caching.
/// </summary>
public sealed record SearchIndexDocument(
    int Version,
    string RootDirectory,
    IReadOnlyList<string> ExcludedFolders,
    Dictionary<string, CachedCompany> Companies);

/// <summary>
/// Reads and writes per-root incremental directory index files under local application data.
/// </summary>
public static class SearchIndexStore
{
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static string NormalizeRootPath(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootDirectory));
    }

    public static string GetDefaultCacheDirectory() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SearchApp");

    public static string GetCacheFilePath(string rootDirectory, string? cacheDirectory = null)
    {
        var normalized = NormalizeRootPath(rootDirectory).ToUpperInvariant();
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        var hashPrefix = Convert.ToHexStringLower(hashBytes.AsSpan(0, 8));

        var targetDirectory = string.IsNullOrWhiteSpace(cacheDirectory)
            ? GetDefaultCacheDirectory()
            : cacheDirectory.Trim();

        return Path.Combine(targetDirectory, $"index-{hashPrefix}.json");
    }

    public static SearchIndexDocument? TryLoad(
        string cacheFilePath,
        string normalizedRoot,
        IReadOnlyList<string> excludedFolders)
    {
        if (!File.Exists(cacheFilePath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(cacheFilePath);
            var doc = JsonSerializer.Deserialize<SearchIndexDocument>(json, JsonOptions);

            if (doc is null ||
                doc.Version != CurrentVersion ||
                !string.Equals(doc.RootDirectory, normalizedRoot, StringComparison.OrdinalIgnoreCase) ||
                doc.Companies is null ||
                doc.ExcludedFolders is null ||
                !ExcludedFoldersMatch(doc.ExcludedFolders, excludedFolders))
            {
                return null;
            }

            var companies = new Dictionary<string, CachedCompany>(
                doc.Companies,
                StringComparer.OrdinalIgnoreCase);

            return doc with { Companies = companies };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public static bool TrySave(string cacheFilePath, SearchIndexDocument document)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheFilePath);
        ArgumentNullException.ThrowIfNull(document);

        var directory = Path.GetDirectoryName(cacheFilePath);
        var tempPath = $"{cacheFilePath}.{Guid.NewGuid():N}.tmp";

        try
        {
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(document, JsonOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, cacheFilePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Best-effort temp cleanup.
            }

            return false;
        }
    }

    private static bool ExcludedFoldersMatch(
        IReadOnlyList<string> cachedExcluded,
        IReadOnlyList<string> currentExcluded)
    {
        var cachedSet = new HashSet<string>(cachedExcluded, StringComparer.OrdinalIgnoreCase);
        var currentSet = new HashSet<string>(currentExcluded, StringComparer.OrdinalIgnoreCase);
        return cachedSet.SetEquals(currentSet);
    }
}
