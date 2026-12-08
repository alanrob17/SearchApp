using System.IO.Enumeration;
using Search.Caching;
using Search.Configuration;
using Search.Models;

namespace Search;

/// <summary>
/// Searches a two-level <c>&lt;Root&gt;\&lt;Company&gt;\&lt;Project&gt;</c> directory tree
/// using streaming <see cref="FileSystemEnumerable{TResult}"/> filtering, UTC timestamp comparisons,
/// and optional incremental per-company caching.
/// </summary>
public sealed class DirectorySearcher
{
    private static readonly EnumerationOptions DefaultEnumerationOptions = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
    };

    private readonly string _rootDirectory;
    private readonly IReadOnlyList<string> _excludedFolders;
    private readonly bool _cacheEnabled;
    private readonly string? _cacheDirectory;

    public DirectorySearcher(
        string rootDirectory,
        IEnumerable<string>? excludedFolders = null,
        bool cacheEnabled = false,
        string? cacheDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);

        _rootDirectory = rootDirectory;
        _excludedFolders = excludedFolders is null
            ? SearchConfig.Default.ExcludedFolders
            : excludedFolders
                .Where(folder => !string.IsNullOrWhiteSpace(folder))
                .Select(folder => folder.Trim())
                .ToArray();
        _cacheEnabled = cacheEnabled;
        _cacheDirectory = cacheDirectory;
    }

    public IReadOnlyList<TrainingProject> Search(SearchOptions options) =>
        SearchWithStats(options).Projects;

    public SearchResult SearchWithStats(SearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!Directory.Exists(_rootDirectory))
        {
            throw new DirectoryNotFoundException($"Root directory not found: '{_rootDirectory}'.");
        }

        DateTimeOffset? minCreatedUtc = null;

        if (options.CreatedYear is int year)
        {
            if (year is < 1 or > 9999)
            {
                throw new ArgumentOutOfRangeException(nameof(options), year, "Year must be between 1 and 9999.");
            }

            minCreatedUtc = GetYearStartUtc(year);
        }

        if (options.CreatedAfter is DateOnly afterDate)
        {
            var afterCutoff = GetExclusiveAfterUtcCutoff(afterDate);
            minCreatedUtc = minCreatedUtc is DateTimeOffset existing && existing > afterCutoff
                ? existing
                : afterCutoff;
        }

        return !_cacheEnabled || options.DisableCache
            ? SearchStreaming(options, minCreatedUtc)
            : SearchWithIncrementalIndex(options, minCreatedUtc);
    }

    internal static DateTimeOffset GetStartOfDayUtc(DateOnly date, TimeZoneInfo? timeZone = null)
    {
        timeZone ??= TimeZoneInfo.Local;
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        if (timeZone.IsInvalidTime(localMidnight))
        {
            localMidnight = localMidnight.AddHours(1);
        }

        var offset = timeZone.GetUtcOffset(localMidnight);
        return new DateTimeOffset(localMidnight, offset).ToUniversalTime();
    }

    internal static DateTimeOffset GetExclusiveAfterUtcCutoff(DateOnly afterDate, TimeZoneInfo? timeZone = null) =>
        GetStartOfDayUtc(afterDate.AddDays(1), timeZone);

    internal static DateTimeOffset GetYearStartUtc(int year, TimeZoneInfo? timeZone = null) =>
        GetStartOfDayUtc(new DateOnly(year, 1, 1), timeZone);

    private SearchResult SearchStreaming(
        SearchOptions options,
        DateTimeOffset? minCreatedUtc)
    {
        var companies = new FileSystemEnumerable<(string Name, string FullPath)>(
            _rootDirectory,
            static (ref FileSystemEntry entry) => (entry.FileName.ToString(), entry.ToFullPath()),
            DefaultEnumerationOptions)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                entry.IsDirectory && !IsExcluded(entry.FileName)
        };

        var results = new List<TrainingProject>();
        int companiesScanned = 0;

        foreach (var (companyName, companyPath) in companies)
        {
            companiesScanned++;

            try
            {
                var projects = new FileSystemEnumerable<TrainingProject>(
                    companyPath,
                    (ref FileSystemEntry entry) => new TrainingProject(
                        entry.FileName.ToString(),
                        companyName,
                        entry.ToFullPath(),
                        entry.CreationTimeUtc),
                    DefaultEnumerationOptions)
                {
                    ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                    {
                        if (!entry.IsDirectory || IsExcluded(entry.FileName))
                        {
                            return false;
                        }

                        if (options.SearchTerms.Count > 0 &&
                            !MatchesTerms(entry.FileName, options.SearchTerms, options.MatchMode))
                        {
                            return false;
                        }

                        if (minCreatedUtc is DateTimeOffset minUtc && entry.CreationTimeUtc < minUtc)
                        {
                            return false;
                        }

                        return true;
                    }
                };

                results.AddRange(projects);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or DirectoryNotFoundException or IOException)
            {
                continue;
            }
        }

        SortResults(results);
        return new SearchResult(
            results,
            new SearchStats(UsedCache: false, CompaniesCached: 0, CompaniesScanned: companiesScanned));
    }

    private SearchResult SearchWithIncrementalIndex(
        SearchOptions options,
        DateTimeOffset? minCreatedUtc)
    {
        var normalizedRoot = SearchIndexStore.NormalizeRootPath(_rootDirectory);
        var cacheFilePath = SearchIndexStore.GetCacheFilePath(_rootDirectory, _cacheDirectory);
        var cachedIndex = options.RefreshCache
            ? null
            : SearchIndexStore.TryLoad(cacheFilePath, normalizedRoot, _excludedFolders);

        var liveCompanies = new FileSystemEnumerable<(string Name, string FullPath, DateTimeOffset LastWriteTimeUtc)>(
            _rootDirectory,
            static (ref FileSystemEntry entry) => (entry.FileName.ToString(), entry.ToFullPath(), entry.LastWriteTimeUtc),
            DefaultEnumerationOptions)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                entry.IsDirectory && !IsExcluded(entry.FileName)
        };

        var updatedCompanies = new Dictionary<string, CachedCompany>(StringComparer.OrdinalIgnoreCase);
        int companiesCached = 0;
        int companiesScanned = 0;
        bool indexChanged = cachedIndex is null;

        foreach (var (companyName, companyPath, lastWriteTimeUtc) in liveCompanies)
        {
            if (cachedIndex is not null &&
                cachedIndex.Companies.TryGetValue(companyName, out var existing) &&
                existing.LastWriteTimeUtc == lastWriteTimeUtc)
            {
                updatedCompanies[companyName] = existing;
                companiesCached++;
                continue;
            }

            var scannedProjects = ScanCompanyProjectsForCache(companyPath);
            updatedCompanies[companyName] = new CachedCompany(
                companyName,
                companyPath,
                lastWriteTimeUtc,
                scannedProjects);
            companiesScanned++;
            indexChanged = true;
        }

        if (cachedIndex is not null && cachedIndex.Companies.Count != updatedCompanies.Count)
        {
            indexChanged = true;
        }

        if (indexChanged || options.RefreshCache)
        {
            var document = new SearchIndexDocument(
                SearchIndexStore.CurrentVersion,
                normalizedRoot,
                _excludedFolders,
                updatedCompanies);
            SearchIndexStore.TrySave(cacheFilePath, document);
        }

        var results = new List<TrainingProject>();
        foreach (var company in updatedCompanies.Values)
        {
            foreach (var project in company.Projects)
            {
                if (options.SearchTerms.Count > 0 &&
                    !MatchesTerms(project.Name.AsSpan(), options.SearchTerms, options.MatchMode))
                {
                    continue;
                }

                if (minCreatedUtc is DateTimeOffset minUtc && project.CreatedUtc < minUtc)
                {
                    continue;
                }

                results.Add(new TrainingProject(
                    project.Name,
                    company.Name,
                    project.FullPath,
                    project.CreatedUtc));
            }
        }

        SortResults(results);
        return new SearchResult(
            results,
            new SearchStats(UsedCache: true, CompaniesCached: companiesCached, CompaniesScanned: companiesScanned));
    }

    private List<CachedProject> ScanCompanyProjectsForCache(string companyPath)
    {
        var projects = new List<CachedProject>();

        try
        {
            var enumerable = new FileSystemEnumerable<CachedProject>(
                companyPath,
                static (ref FileSystemEntry entry) => new CachedProject(
                    entry.FileName.ToString(),
                    entry.ToFullPath(),
                    entry.CreationTimeUtc),
                DefaultEnumerationOptions)
            {
                ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                    entry.IsDirectory && !IsExcluded(entry.FileName)
            };

            projects.AddRange(enumerable);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or DirectoryNotFoundException or IOException)
        {
            // Return whatever was collected before an access or transient error.
        }

        return projects;
    }

    private static void SortResults(List<TrainingProject> results)
    {
        results.Sort(static (left, right) =>
        {
            int dateComparison = right.CreatedUtc.CompareTo(left.CreatedUtc);
            return dateComparison != 0
                ? dateComparison
                : StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
        });
    }

    private bool IsExcluded(ReadOnlySpan<char> folderName)
    {
        for (int i = 0; i < _excludedFolders.Count; i++)
        {
            if (folderName.Contains(_excludedFolders[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesTerms(
        ReadOnlySpan<char> folderName,
        IReadOnlyList<string> searchTerms,
        TermMatchMode matchMode)
    {
        if (matchMode == TermMatchMode.All)
        {
            for (int i = 0; i < searchTerms.Count; i++)
            {
                if (!folderName.Contains(searchTerms[i], StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        for (int i = 0; i < searchTerms.Count; i++)
        {
            if (folderName.Contains(searchTerms[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
