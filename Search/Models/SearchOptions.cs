namespace Search.Models;

/// <summary>
/// Typed CLI options for searching training project directories.
/// </summary>
public sealed record SearchOptions(
    IReadOnlyList<string> SearchTerms,
    DateOnly? CreatedAfter = null,
    string? RootDirectoryOverride = null,
    bool RefreshCache = false,
    bool DisableCache = false);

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
