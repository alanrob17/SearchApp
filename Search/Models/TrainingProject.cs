namespace Search.Models;

/// <summary>
/// Represents a matched training project directory under a company folder.
/// </summary>
public sealed record TrainingProject(
    string Name,
    string Company,
    string FullPath,
    DateOnly CreateDate);
