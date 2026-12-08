using Search.Models;
using Xunit;

namespace Search.Tests;

public sealed class DirectorySearcherTests : IDisposable
{
    private readonly string _tempRoot;

    public DirectorySearcherTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SearchTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private string CreateProjectFolder(string company, string project, DateTime localCreationDate, params string[] nestedSubfolders)
    {
        var companyPath = Path.Combine(_tempRoot, company);
        Directory.CreateDirectory(companyPath);

        var projectPath = Path.Combine(companyPath, project);
        Directory.CreateDirectory(projectPath);

        foreach (var nested in nestedSubfolders)
        {
            Directory.CreateDirectory(Path.Combine(projectPath, nested));
        }

        var utcTime = DateTime.SpecifyKind(localCreationDate, DateTimeKind.Local).ToUniversalTime();
        Directory.SetCreationTimeUtc(projectPath, utcTime);

        return projectPath;
    }

    [Fact]
    public void Search_SingleTermCaseInsensitive_ReturnsMatchingProjectsSortedLatestFirst()
    {
        CreateProjectFolder("Pluralsight", "ASP.Net Core Fundamentals", new DateTime(2024, 5, 10, 12, 0, 0));
        CreateProjectFolder("Udemy", "asp.net core Web API", new DateTime(2025, 8, 20, 12, 0, 0));
        CreateProjectFolder("Udemy", "Python Basics", new DateTime(2026, 1, 5, 12, 0, 0));

        var searcher = new DirectorySearcher(_tempRoot);
        var results = searcher.Search(new SearchOptions(["ASP.Net Core"]));

        Assert.Equal(2, results.Count);
        Assert.Equal("asp.net core Web API", results[0].Name);
        Assert.Equal("Udemy", results[0].Company);
        Assert.Equal(new DateOnly(2025, 8, 20), results[0].CreateDate);
        Assert.Equal("ASP.Net Core Fundamentals", results[1].Name);
        Assert.Equal("Pluralsight", results[1].Company);
    }

    [Fact]
    public void Search_MultipleTerms_DefaultMatchesAllTermsInSingleProject()
    {
        CreateProjectFolder("Acme", "Agentic Patterns", new DateTime(2026, 1, 10, 12, 0, 0));
        CreateProjectFolder("Acme", "Generative AI", new DateTime(2026, 1, 15, 12, 0, 0));
        CreateProjectFolder("Acme", "Agentic AI Workflows", new DateTime(2026, 2, 1, 12, 0, 0));
        CreateProjectFolder("Beta", "Building AI Agentic Systems", new DateTime(2026, 3, 1, 12, 0, 0));

        var searcher = new DirectorySearcher(_tempRoot);
        var results = searcher.Search(new SearchOptions(["Agentic", "AI"]));

        Assert.Equal(
            ["Building AI Agentic Systems", "Agentic AI Workflows"],
            results.Select(r => r.Name));
    }

    [Fact]
    public void Search_TwoAndThreeTerms_UsesOrSemantics()
    {
        CreateProjectFolder("Acme", "ASP.Net Core Microservices", new DateTime(2025, 1, 10, 12, 0, 0));
        CreateProjectFolder("Acme", "Docker Deep Dive", new DateTime(2025, 6, 15, 12, 0, 0));
        CreateProjectFolder("Beta", "Kubernetes in Practice", new DateTime(2026, 2, 1, 12, 0, 0));
        CreateProjectFolder("Beta", "Rust Essentials", new DateTime(2026, 3, 1, 12, 0, 0));

        var searcher = new DirectorySearcher(_tempRoot);

        var twoTerms = searcher.Search(new SearchOptions(["ASP.Net Core", "Docker"], MatchMode: TermMatchMode.Any));
        Assert.Equal(["Docker Deep Dive", "ASP.Net Core Microservices"], twoTerms.Select(r => r.Name));

        var threeTerms = searcher.Search(new SearchOptions(["ASP.Net Core", "Docker", "Kubernetes"], MatchMode: TermMatchMode.Any));
        Assert.Equal(
            ["Kubernetes in Practice", "Docker Deep Dive", "ASP.Net Core Microservices"],
            threeTerms.Select(r => r.Name));
    }

    [Fact]
    public void Search_CreatedAfterDate_FiltersStrictlyGreaterThanBoundary()
    {
        CreateProjectFolder("Acme", "Before", new DateTime(2026, 1, 9, 12, 0, 0));
        CreateProjectFolder("Acme", "OnBoundary", new DateTime(2026, 1, 10, 12, 0, 0));
        CreateProjectFolder("Acme", "After", new DateTime(2026, 1, 11, 12, 0, 0));

        var searcher = new DirectorySearcher(_tempRoot);
        var results = searcher.Search(new SearchOptions([], CreatedAfter: new DateOnly(2026, 1, 10)));

        var match = Assert.Single(results);
        Assert.Equal("After", match.Name);
        Assert.Equal(new DateOnly(2026, 1, 11), match.CreateDate);
    }

    [Fact]
    public void Search_CombinedTermsAndCreatedAfter_AppliesBothFilters()
    {
        CreateProjectFolder("Acme", "Docker Kubernetes Old", new DateTime(2025, 12, 1, 12, 0, 0));
        CreateProjectFolder("Acme", "Docker Kubernetes New", new DateTime(2026, 3, 1, 12, 0, 0));
        CreateProjectFolder("Acme", "Docker Only New", new DateTime(2026, 3, 15, 12, 0, 0));
        CreateProjectFolder("Acme", "React New", new DateTime(2026, 4, 1, 12, 0, 0));

        var searcher = new DirectorySearcher(_tempRoot);

        var allMode = searcher.Search(
            new SearchOptions(["Docker", "Kubernetes"], CreatedAfter: new DateOnly(2026, 1, 1)));
        var allMatch = Assert.Single(allMode);
        Assert.Equal("Docker Kubernetes New", allMatch.Name);

        var anyMode = searcher.Search(
            new SearchOptions(
                ["Docker", "Kubernetes"],
                CreatedAfter: new DateOnly(2026, 1, 1),
                MatchMode: TermMatchMode.Any));
        Assert.Equal(["Docker Only New", "Docker Kubernetes New"], anyMode.Select(r => r.Name));
    }

    [Fact]
    public void Search_ExcludedFolders_AreFilteredCaseInsensitivelyAtBothLevels()
    {
        CreateProjectFolder("_training_cleanup", "Docker Cleanup", new DateTime(2026, 1, 5, 12, 0, 0));
        CreateProjectFolder("YouTube", "Docker Channel", new DateTime(2026, 1, 6, 12, 0, 0));
        CreateProjectFolder("Acme", "Docker YOUTUBE Notes", new DateTime(2026, 1, 7, 12, 0, 0));
        var expectedPath = CreateProjectFolder("Acme", "Docker Production", new DateTime(2026, 1, 8, 12, 0, 0));

        var searcher = new DirectorySearcher(_tempRoot);
        var results = searcher.Search(new SearchOptions(["Docker"]));

        var match = Assert.Single(results);
        Assert.Equal("Docker Production", match.Name);
        Assert.Equal("Acme", match.Company);
        Assert.Equal(expectedPath, match.FullPath);
    }

    [Fact]
    public void Search_RespectsStrictTwoLevelDepth()
    {
        // Company folder itself contains "Docker", and a 3rd-level subfolder contains "Docker",
        // but the 2nd-level project folder is named "Containers". Neither should match.
        CreateProjectFolder("DockerCorp", "Containers", new DateTime(2026, 2, 1, 12, 0, 0), "DockerSubmodule");

        var searcher = new DirectorySearcher(_tempRoot);
        var results = searcher.Search(new SearchOptions(["Docker"]));

        Assert.Empty(results);
    }

    [Fact]
    public void Search_MissingRootDirectory_ThrowsDirectoryNotFoundException()
    {
        var missingPath = Path.Combine(_tempRoot, "does-not-exist");
        var searcher = new DirectorySearcher(missingPath);

        Assert.Throws<DirectoryNotFoundException>(() => searcher.Search(new SearchOptions(["Docker"])));
    }

    [Fact]
    public void Search_SameDayProjects_SortsByUtcCreationTimeDescending()
    {
        CreateProjectFolder("Acme", "Morning Course", new DateTime(2026, 4, 10, 8, 30, 0));
        CreateProjectFolder("Acme", "Evening Course", new DateTime(2026, 4, 10, 20, 15, 0));

        var searcher = new DirectorySearcher(_tempRoot);
        var results = searcher.Search(new SearchOptions(["Course"]));

        Assert.Equal(["Evening Course", "Morning Course"], results.Select(r => r.Name));
    }

    [Fact]
    public void GetExclusiveAfterUtcCutoff_RespectsTimeZoneOffset()
    {
        var afterDate = new DateOnly(2026, 1, 10);
        var plusEleven = TimeZoneInfo.CreateCustomTimeZone("UTC+11", TimeSpan.FromHours(11), "UTC+11", "UTC+11");
        var minusFive = TimeZoneInfo.CreateCustomTimeZone("UTC-5", TimeSpan.FromHours(-5), "UTC-5", "UTC-5");

        // 2026-01-11 00:00:00 +11:00 == 2026-01-10 13:00:00Z
        Assert.Equal(
            new DateTimeOffset(2026, 1, 10, 13, 0, 0, TimeSpan.Zero),
            DirectorySearcher.GetExclusiveAfterUtcCutoff(afterDate, plusEleven));

        // 2026-01-11 00:00:00 -05:00 == 2026-01-11 05:00:00Z
        Assert.Equal(
            new DateTimeOffset(2026, 1, 11, 5, 0, 0, TimeSpan.Zero),
            DirectorySearcher.GetExclusiveAfterUtcCutoff(afterDate, minusFive));
    }

    [Fact]
    public void Search_CreatedYear_ReturnsProjectsFromStartOfYearOnwards()
    {
        CreateProjectFolder("Acme", "Late 2019", new DateTime(2019, 12, 31, 23, 30, 0));
        CreateProjectFolder("Acme", "Early 2020", new DateTime(2020, 1, 1, 0, 30, 0));
        CreateProjectFolder("Acme", "Mid 2020", new DateTime(2020, 6, 15, 12, 0, 0));
        CreateProjectFolder("Beta", "Late 2025", new DateTime(2025, 12, 31, 23, 30, 0));
        CreateProjectFolder("Beta", "Early 2026", new DateTime(2026, 1, 1, 0, 30, 0));

        var searcher = new DirectorySearcher(_tempRoot);
        var results = searcher.Search(new SearchOptions([], CreatedYear: 2020));

        Assert.Equal(["Early 2026", "Late 2025", "Mid 2020", "Early 2020"], results.Select(r => r.Name));
    }

    [Fact]
    public void Search_CombinedTermsAndCreatedYear_AppliesBothFilters()
    {
        CreateProjectFolder("Acme", "Agentic AI 2019", new DateTime(2019, 11, 1, 12, 0, 0));
        CreateProjectFolder("Acme", "Agentic AI 2020", new DateTime(2020, 5, 1, 12, 0, 0));
        CreateProjectFolder("Acme", "Docker 2025", new DateTime(2025, 6, 1, 12, 0, 0));
        CreateProjectFolder("Acme", "Agentic AI 2026", new DateTime(2026, 2, 1, 12, 0, 0));

        var searcher = new DirectorySearcher(_tempRoot);
        var results = searcher.Search(new SearchOptions(["Agentic", "AI"], CreatedYear: 2020));

        Assert.Equal(["Agentic AI 2026", "Agentic AI 2020"], results.Select(r => r.Name));
    }

    [Fact]
    public void GetYearStartUtc_RespectsTimeZoneOffset()
    {
        var plusEleven = TimeZoneInfo.CreateCustomTimeZone("UTC+11", TimeSpan.FromHours(11), "UTC+11", "UTC+11");
        var minusFive = TimeZoneInfo.CreateCustomTimeZone("UTC-5", TimeSpan.FromHours(-5), "UTC-5", "UTC-5");

        Assert.Equal(
            new DateTimeOffset(2019, 12, 31, 13, 0, 0, TimeSpan.Zero),
            DirectorySearcher.GetYearStartUtc(2020, plusEleven));

        Assert.Equal(
            new DateTimeOffset(2020, 1, 1, 5, 0, 0, TimeSpan.Zero),
            DirectorySearcher.GetYearStartUtc(2020, minusFive));
    }
}
