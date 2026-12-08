namespace Search.Models;

/// <summary>
/// Controls how multiple search terms are matched against a project folder name.
/// </summary>
public enum TermMatchMode
{
    /// <summary>
    /// Project name must contain all search terms (AND).
    /// </summary>
    All,

    /// <summary>
    /// Project name must contain at least one search term (OR).
    /// </summary>
    Any
}

/// <summary>
/// Typed CLI options for searching training project directories.
/// </summary>
public sealed record SearchOptions(
    IReadOnlyList<string> SearchTerms,
    DateOnly? CreatedAfter = null,
    string? RootDirectoryOverride = null,
    bool RefreshCache = false,
    bool DisableCache = false,
    TermMatchMode MatchMode = TermMatchMode.All,
    int? CreatedYear = null);

/// <summary>
/// Result of parsing command-line arguments into <see cref="SearchOptions"/>.
/// </summary>
public sealed record ArgumentParseResult(
    SearchOptions? Options,
    string? ErrorMessage = null,
    bool ShowHelp = false)
{
    public bool IsSuccess => Options is not null && ErrorMessage is null && !ShowHelp;
}
