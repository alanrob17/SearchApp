using Search.Models;
using Xunit;

namespace Search.Tests;

public sealed class ArgumentParserTests
{
    [Fact]
    public void Parse_EmptyArgs_ReturnsShowHelp()
    {
        var result = ArgumentParser.Parse([]);

        Assert.False(result.IsSuccess);
        Assert.True(result.ShowHelp);
        Assert.Null(result.ErrorMessage);
    }

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("-?")]
    public void Parse_HelpFlag_ReturnsShowHelp(string flag)
    {
        var result = ArgumentParser.Parse([flag]);

        Assert.False(result.IsSuccess);
        Assert.True(result.ShowHelp);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public void Parse_SingleTerm_ReturnsSingleSearchTerm()
    {
        var result = ArgumentParser.Parse(["ASP.Net Core"]);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Options);
        Assert.Equal(["ASP.Net Core"], result.Options.SearchTerms);
        Assert.Null(result.Options.CreatedAfter);
    }

    [Fact]
    public void Parse_TwoPipeSeparatedTerms_ReturnsBothTerms()
    {
        var result = ArgumentParser.Parse(["ASP.Net Core|Docker"]);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Options);
        Assert.Equal(["ASP.Net Core", "Docker"], result.Options.SearchTerms);
    }

    [Fact]
    public void Parse_ThreeOrMorePipeSeparatedTerms_ReturnsAllTermsPreservingCase()
    {
        var result = ArgumentParser.Parse(["ASP.Net Core|Docker|Kubernetes"]);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Options);
        Assert.Equal(["ASP.Net Core", "Docker", "Kubernetes"], result.Options.SearchTerms);
    }

    [Fact]
    public void Parse_WhitespaceAndDuplicateTerms_TrimsSkipsEmptyAndDeduplicatesCaseInsensitively()
    {
        var result = ArgumentParser.Parse([" ASP.Net Core | | Docker | docker "]);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Options);
        Assert.Equal(["ASP.Net Core", "Docker"], result.Options.SearchTerms);
    }

    [Fact]
    public void Parse_MultiplePositionalArgs_ReturnsAllTerms()
    {
        var result = ArgumentParser.Parse(["Docker", "Kubernetes"]);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Options);
        Assert.Equal(["Docker", "Kubernetes"], result.Options.SearchTerms);
    }

    [Theory]
    [InlineData("-d", "2026-01-01", 2026, 1, 1)]
    [InlineData("-d", "01-01-2026", 2026, 1, 1)]
    [InlineData("-d", "5/2/2026", 2026, 2, 5)]
    [InlineData("--after", "2026-03-15", 2026, 3, 15)]
    public void Parse_DateOnlyFilter_ParsesUnambiguously(string flag, string rawDate, int year, int month, int day)
    {
        var result = ArgumentParser.Parse([flag, rawDate]);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Options);
        Assert.Empty(result.Options.SearchTerms);
        Assert.Equal(new DateOnly(year, month, day), result.Options.CreatedAfter);
    }

    [Fact]
    public void Parse_CombinedTermsAndDateInEitherOrder_ParsesBoth()
    {
        var termsFirst = ArgumentParser.Parse(["ASP.Net Core|Docker", "-d", "2026-01-15"]);
        var dateFirst = ArgumentParser.Parse(["-d", "15-01-2026", "ASP.Net Core|Docker"]);

        Assert.True(termsFirst.IsSuccess);
        Assert.True(dateFirst.IsSuccess);
        Assert.Equal(["ASP.Net Core", "Docker"], termsFirst.Options!.SearchTerms);
        Assert.Equal(new DateOnly(2026, 1, 15), termsFirst.Options.CreatedAfter);
        Assert.Equal(termsFirst.Options.SearchTerms, dateFirst.Options!.SearchTerms);
        Assert.Equal(termsFirst.Options.CreatedAfter, dateFirst.Options.CreatedAfter);
    }

    [Theory]
    [InlineData("-r")]
    [InlineData("--root")]
    public void Parse_RootOverride_SetsRootDirectoryOverride(string flag)
    {
        var result = ArgumentParser.Parse(["Docker", flag, @"D:\CustomTraining"]);

        Assert.True(result.IsSuccess);
        Assert.Equal(@"D:\CustomTraining", result.Options!.RootDirectoryOverride);
    }

    [Fact]
    public void Parse_InvalidDate_ReturnsErrorMessage()
    {
        var result = ArgumentParser.Parse(["-d", "not-a-date"]);

        Assert.False(result.IsSuccess);
        Assert.False(result.ShowHelp);
        Assert.Contains("Invalid date", result.ErrorMessage);
    }

    [Fact]
    public void Parse_MissingDateValue_ReturnsErrorMessage()
    {
        var result = ArgumentParser.Parse(["-d"]);

        Assert.False(result.IsSuccess);
        Assert.Contains("Missing date value", result.ErrorMessage);
    }

    [Fact]
    public void Parse_MissingRootValue_ReturnsErrorMessage()
    {
        var result = ArgumentParser.Parse(["Docker", "--root"]);

        Assert.False(result.IsSuccess);
        Assert.Contains("Missing directory path", result.ErrorMessage);
    }

    [Fact]
    public void Parse_UnknownOption_ReturnsErrorMessage()
    {
        var result = ArgumentParser.Parse(["--unknown"]);

        Assert.False(result.IsSuccess);
        Assert.Contains("Unknown option", result.ErrorMessage);
    }

    [Fact]
    public void Parse_RefreshAndNoCacheFlags_SetBooleanOptions()
    {
        var refreshResult = ArgumentParser.Parse(["Docker", "--refresh"]);
        var noCacheResult = ArgumentParser.Parse(["--no-cache", "Docker", "-d", "2026-01-01"]);

        Assert.True(refreshResult.IsSuccess);
        Assert.True(refreshResult.Options!.RefreshCache);
        Assert.False(refreshResult.Options.DisableCache);

        Assert.True(noCacheResult.IsSuccess);
        Assert.False(noCacheResult.Options!.RefreshCache);
        Assert.True(noCacheResult.Options.DisableCache);
        Assert.Equal(["Docker"], noCacheResult.Options.SearchTerms);
        Assert.Equal(new DateOnly(2026, 1, 1), noCacheResult.Options.CreatedAfter);
    }

    [Fact]
    public void Parse_MultiTermDefault_UsesAllMatchMode()
    {
        var result = ArgumentParser.Parse(["Agentic|AI"]);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Agentic", "AI"], result.Options!.SearchTerms);
        Assert.Equal(TermMatchMode.All, result.Options.MatchMode);
    }

    [Theory]
    [InlineData("--any", TermMatchMode.Any)]
    [InlineData("--or", TermMatchMode.Any)]
    [InlineData("--all", TermMatchMode.All)]
    [InlineData("--and", TermMatchMode.All)]
    public void Parse_MatchModeFlags_SetMatchMode(string flag, TermMatchMode expectedMode)
    {
        var result = ArgumentParser.Parse(["Agentic|AI", flag, "-d", "2026-01-01"]);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Agentic", "AI"], result.Options!.SearchTerms);
        Assert.Equal(expectedMode, result.Options.MatchMode);
        Assert.Equal(new DateOnly(2026, 1, 1), result.Options.CreatedAfter);
    }

    [Theory]
    [InlineData("--any", "--all")]
    [InlineData("--or", "--and")]
    [InlineData("--all", "--any")]
    public void Parse_ConflictingMatchModeFlags_ReturnsError(string firstFlag, string secondFlag)
    {
        var result = ArgumentParser.Parse(["Agentic|AI", firstFlag, secondFlag]);

        Assert.False(result.IsSuccess);
        Assert.Contains("Cannot combine", result.ErrorMessage);
    }

    [Theory]
    [InlineData("-d", "2025", 2025)]
    [InlineData("--after", "2026", 2026)]
    public void Parse_YearOnlyFilter_SetsCreatedYearAndLeavesCreatedAfterNull(string flag, string rawYear, int expectedYear)
    {
        var result = ArgumentParser.Parse([flag, rawYear]);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Options!.SearchTerms);
        Assert.Equal(expectedYear, result.Options.CreatedYear);
        Assert.Null(result.Options.CreatedAfter);
    }

    [Fact]
    public void Parse_CombinedTermsAndYearInEitherOrder_ParsesBoth()
    {
        var termsFirst = ArgumentParser.Parse(["Agentic|AI", "-d", "2025"]);
        var yearFirst = ArgumentParser.Parse(["-d", "2025", "Agentic|AI"]);

        Assert.True(termsFirst.IsSuccess);
        Assert.True(yearFirst.IsSuccess);
        Assert.Equal(["Agentic", "AI"], termsFirst.Options!.SearchTerms);
        Assert.Equal(2025, termsFirst.Options.CreatedYear);
        Assert.Null(termsFirst.Options.CreatedAfter);
        Assert.Equal(termsFirst.Options.SearchTerms, yearFirst.Options!.SearchTerms);
        Assert.Equal(termsFirst.Options.CreatedYear, yearFirst.Options.CreatedYear);
    }

    [Theory]
    [InlineData("202")]
    [InlineData("20265")]
    [InlineData("0000")]
    public void Parse_InvalidYearValue_ReturnsError(string rawYear)
    {
        var result = ArgumentParser.Parse(["-d", rawYear]);

        Assert.False(result.IsSuccess);
        Assert.Contains("Invalid date", result.ErrorMessage);
    }
}
