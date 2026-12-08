namespace Search.Models;

/// <summary>
/// Diagnostic statistics describing how a search satisfied its directory scan.
/// </summary>
public sealed record SearchStats(
    bool UsedCache,
    int CompaniesCached,
    int CompaniesScanned);

/// <summary>
/// Matched training projects along with scan/cache statistics.
/// </summary>
public sealed record SearchResult(
    IReadOnlyList<TrainingProject> Projects,
    SearchStats Stats);
