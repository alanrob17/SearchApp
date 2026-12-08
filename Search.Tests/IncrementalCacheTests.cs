using Search.Caching;
using Search.Models;
using Xunit;

namespace Search.Tests;

public sealed class IncrementalCacheTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _tempCacheDir;

    public IncrementalCacheTests()
    {
        var id = Guid.NewGuid().ToString("N");
        _tempRoot = Path.Combine(Path.GetTempPath(), $"SearchCacheRoot_{id}");
        _tempCacheDir = Path.Combine(Path.GetTempPath(), $"SearchCacheDir_{id}");
        Directory.CreateDirectory(_tempRoot);
        Directory.CreateDirectory(_tempCacheDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }

        if (Directory.Exists(_tempCacheDir))
        {
            Directory.Delete(_tempCacheDir, recursive: true);
        }
    }

    private string CreateProjectFolder(string company, string project, DateTimeOffset createdUtc)
    {
        var companyPath = Path.Combine(_tempRoot, company);
        Directory.CreateDirectory(companyPath);

        var projectPath = Path.Combine(companyPath, project);
        Directory.CreateDirectory(projectPath);
        Directory.SetCreationTimeUtc(projectPath, createdUtc.UtcDateTime);

        return projectPath;
    }

    private DirectorySearcher CreateCachedSearcher(IEnumerable<string>? excludedFolders = null) =>
        new(_tempRoot, excludedFolders, cacheEnabled: true, cacheDirectory: _tempCacheDir);

    [Fact]
    public void SearchWithStats_ColdThenWarm_ReusesCachedCompaniesWithoutRescanning()
    {
        CreateProjectFolder("Acme", "Docker Fundamentals", new DateTimeOffset(2026, 1, 10, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Beta", "Docker Compose", new DateTimeOffset(2026, 2, 10, 10, 0, 0, TimeSpan.Zero));

        var searcher = CreateCachedSearcher();
        var options = new SearchOptions(["Docker"]);

        var cold = searcher.SearchWithStats(options);
        Assert.True(cold.Stats.UsedCache);
        Assert.Equal(2, cold.Stats.CompaniesScanned);
        Assert.Equal(0, cold.Stats.CompaniesCached);
        Assert.Equal(["Docker Compose", "Docker Fundamentals"], cold.Projects.Select(p => p.Name));

        var warm = searcher.SearchWithStats(options);
        Assert.True(warm.Stats.UsedCache);
        Assert.Equal(0, warm.Stats.CompaniesScanned);
        Assert.Equal(2, warm.Stats.CompaniesCached);
        Assert.Equal(["Docker Compose", "Docker Fundamentals"], warm.Projects.Select(p => p.Name));
    }

    [Fact]
    public void SearchWithStats_SingleCompanyModified_RescansOnlyChangedCompany()
    {
        CreateProjectFolder("Acme", "Docker Fundamentals", new DateTimeOffset(2026, 1, 10, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Beta", "Docker Compose", new DateTimeOffset(2026, 2, 10, 10, 0, 0, TimeSpan.Zero));

        var searcher = CreateCachedSearcher();
        var options = new SearchOptions(["Docker"]);

        _ = searcher.SearchWithStats(options);

        // Add a new project under Acme and advance Acme's LastWriteTimeUtc explicitly.
        var acmePath = Path.Combine(_tempRoot, "Acme");
        var priorWriteUtc = Directory.GetLastWriteTimeUtc(acmePath);
        CreateProjectFolder("Acme", "Docker Swarm", new DateTimeOffset(2026, 3, 15, 10, 0, 0, TimeSpan.Zero));
        Directory.SetLastWriteTimeUtc(acmePath, priorWriteUtc.AddSeconds(2));

        var incremental = searcher.SearchWithStats(options);
        Assert.True(incremental.Stats.UsedCache);
        Assert.Equal(1, incremental.Stats.CompaniesScanned);
        Assert.Equal(1, incremental.Stats.CompaniesCached);
        Assert.Equal(
            ["Docker Swarm", "Docker Compose", "Docker Fundamentals"],
            incremental.Projects.Select(p => p.Name));
    }

    [Fact]
    public void SearchWithStats_DeletedCompany_IsRemovedFromResultsAndCache()
    {
        CreateProjectFolder("Acme", "Docker One", new DateTimeOffset(2026, 1, 10, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Beta", "Docker Two", new DateTimeOffset(2026, 2, 10, 10, 0, 0, TimeSpan.Zero));

        var searcher = CreateCachedSearcher();
        _ = searcher.SearchWithStats(new SearchOptions(["Docker"]));

        Directory.Delete(Path.Combine(_tempRoot, "Beta"), recursive: true);

        var afterDelete = searcher.SearchWithStats(new SearchOptions(["Docker"]));
        var match = Assert.Single(afterDelete.Projects);
        Assert.Equal("Docker One", match.Name);

        var subsequent = searcher.SearchWithStats(new SearchOptions(["Docker"]));
        Assert.Equal(1, subsequent.Stats.CompaniesCached);
        Assert.Equal(0, subsequent.Stats.CompaniesScanned);
        Assert.Single(subsequent.Projects);
    }

    [Fact]
    public void SearchWithStats_RefreshCache_RescansAllCompaniesEvenWhenUnchanged()
    {
        var projectPath = CreateProjectFolder(
            "Acme",
            "Docker Course",
            new DateTimeOffset(2026, 1, 10, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Beta", "Kubernetes Course", new DateTimeOffset(2026, 2, 10, 10, 0, 0, TimeSpan.Zero));

        var searcher = CreateCachedSearcher();
        _ = searcher.SearchWithStats(new SearchOptions(["Course"]));

        var updatedUtc = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        Directory.SetCreationTimeUtc(projectPath, updatedUtc.UtcDateTime);

        var refreshed = searcher.SearchWithStats(new SearchOptions(["Course"], RefreshCache: true));
        Assert.True(refreshed.Stats.UsedCache);
        Assert.Equal(2, refreshed.Stats.CompaniesScanned);
        Assert.Equal(0, refreshed.Stats.CompaniesCached);
        Assert.Equal("Docker Course", refreshed.Projects[0].Name);
        Assert.Equal(updatedUtc, refreshed.Projects[0].CreatedUtc);
    }

    [Fact]
    public void SearchWithStats_DisableCache_StreamsWithoutReadingOrWritingCache()
    {
        CreateProjectFolder("Acme", "Docker Course", new DateTimeOffset(2026, 1, 10, 10, 0, 0, TimeSpan.Zero));

        var searcher = CreateCachedSearcher();
        var result = searcher.SearchWithStats(new SearchOptions(["Docker"], DisableCache: true));

        Assert.False(result.Stats.UsedCache);
        Assert.Equal(1, result.Stats.CompaniesScanned);
        Assert.Equal(0, result.Stats.CompaniesCached);
        Assert.Single(result.Projects);

        var cacheFilePath = SearchIndexStore.GetCacheFilePath(_tempRoot, _tempCacheDir);
        Assert.False(File.Exists(cacheFilePath));
    }

    [Fact]
    public void SearchWithStats_CorruptedCacheFile_RecoversAndRebuilds()
    {
        CreateProjectFolder("Acme", "Docker Course", new DateTimeOffset(2026, 1, 10, 10, 0, 0, TimeSpan.Zero));

        var cacheFilePath = SearchIndexStore.GetCacheFilePath(_tempRoot, _tempCacheDir);
        File.WriteAllText(cacheFilePath, "{ not valid json !!!");

        var searcher = CreateCachedSearcher();
        var result = searcher.SearchWithStats(new SearchOptions(["Docker"]));

        Assert.True(result.Stats.UsedCache);
        Assert.Equal(1, result.Stats.CompaniesScanned);
        Assert.Equal(0, result.Stats.CompaniesCached);
        Assert.Single(result.Projects);

        // Cache should now be valid and warm on the next call.
        var warm = searcher.SearchWithStats(new SearchOptions(["Docker"]));
        Assert.Equal(0, warm.Stats.CompaniesScanned);
        Assert.Equal(1, warm.Stats.CompaniesCached);
    }

    [Fact]
    public void SearchWithStats_ExcludedFoldersChanged_InvalidatesCacheAndRescans()
    {
        CreateProjectFolder("Acme", "Docker Keep", new DateTimeOffset(2026, 1, 10, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Archive", "Docker Old", new DateTimeOffset(2026, 1, 11, 10, 0, 0, TimeSpan.Zero));

        var firstSearcher = CreateCachedSearcher(["_Training_CleanUp"]);
        var first = firstSearcher.SearchWithStats(new SearchOptions(["Docker"]));
        Assert.Equal(2, first.Projects.Count);

        var secondSearcher = CreateCachedSearcher(["_Training_CleanUp", "Archive"]);
        var second = secondSearcher.SearchWithStats(new SearchOptions(["Docker"]));
        Assert.True(second.Stats.UsedCache);
        Assert.Equal(1, second.Stats.CompaniesScanned);
        Assert.Equal(0, second.Stats.CompaniesCached);
        var match = Assert.Single(second.Projects);
        Assert.Equal("Docker Keep", match.Name);
    }

    [Fact]
    public void SearchWithStats_AllAndAnyMatchModes_ShareWarmCache()
    {
        CreateProjectFolder("Acme", "Agentic AI Systems", new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Acme", "Agentic Patterns", new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Beta", "AI Foundations", new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero));

        var searcher = CreateCachedSearcher();

        var allResults = searcher.SearchWithStats(new SearchOptions(["Agentic", "AI"]));
        Assert.Equal(2, allResults.Stats.CompaniesScanned);
        Assert.Equal(0, allResults.Stats.CompaniesCached);
        var allMatch = Assert.Single(allResults.Projects);
        Assert.Equal("Agentic AI Systems", allMatch.Name);

        var anyResults = searcher.SearchWithStats(new SearchOptions(["Agentic", "AI"], MatchMode: TermMatchMode.Any));
        Assert.Equal(0, anyResults.Stats.CompaniesScanned);
        Assert.Equal(2, anyResults.Stats.CompaniesCached);
        Assert.Equal(
            ["Agentic AI Systems", "Agentic Patterns", "AI Foundations"],
            anyResults.Projects.Select(p => p.Name));
    }

    [Fact]
    public void SearchWithStats_CreatedYear_QueriesWarmCacheWithoutRescanning()
    {
        CreateProjectFolder("Acme", "Docker 2024", new DateTimeOffset(2024, 6, 1, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Acme", "Docker 2025", new DateTimeOffset(2025, 6, 1, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Beta", "Kubernetes 2025", new DateTimeOffset(2025, 9, 1, 10, 0, 0, TimeSpan.Zero));
        CreateProjectFolder("Beta", "Docker 2026", new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero));

        var searcher = CreateCachedSearcher();

        var first = searcher.SearchWithStats(new SearchOptions([], CreatedYear: 2025));
        Assert.Equal(2, first.Stats.CompaniesScanned);
        Assert.Equal(0, first.Stats.CompaniesCached);
        Assert.Equal(["Docker 2026", "Kubernetes 2025", "Docker 2025"], first.Projects.Select(p => p.Name));

        var warm = searcher.SearchWithStats(new SearchOptions(["Docker"], CreatedYear: 2025));
        Assert.Equal(0, warm.Stats.CompaniesScanned);
        Assert.Equal(2, warm.Stats.CompaniesCached);
        Assert.Equal(["Docker 2026", "Docker 2025"], warm.Projects.Select(p => p.Name));
    }
}
