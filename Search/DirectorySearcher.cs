using System.IO.Enumeration;
using Search.Configuration;
using Search.Models;

namespace Search;

/// <summary>
/// Searches a two-level <c>&lt;Root&gt;\&lt;Company&gt;\&lt;Project&gt;</c> directory tree in a single metadata pass.
/// </summary>
public sealed class DirectorySearcher
{
    private readonly string _rootDirectory;
    private readonly IReadOnlyList<string> _excludedFolders;

    public DirectorySearcher(string rootDirectory, IEnumerable<string>? excludedFolders = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);

        _rootDirectory = rootDirectory;
        _excludedFolders = excludedFolders is null
            ? SearchConfig.Default.ExcludedFolders
            : excludedFolders
                .Where(folder => !string.IsNullOrWhiteSpace(folder))
                .Select(folder => folder.Trim())
                .ToArray();
    }

    public IReadOnlyList<TrainingProject> Search(SearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!Directory.Exists(_rootDirectory))
        {
            throw new DirectoryNotFoundException($"Root directory not found: '{_rootDirectory}'.");
        }

        var enumOptions = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
        };

        var companies = new FileSystemEnumerable<(string Name, string FullPath)>(
            _rootDirectory,
            static (ref FileSystemEntry entry) => (entry.FileName.ToString(), entry.ToFullPath()),
            enumOptions)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                entry.IsDirectory && !IsExcluded(entry.FileName)
        };

        var results = new List<TrainingProject>();

        foreach (var (companyName, companyPath) in companies)
        {
            try
            {
                var projects = new FileSystemEnumerable<TrainingProject>(
                    companyPath,
                    (ref FileSystemEntry entry) => new TrainingProject(
                        entry.FileName.ToString(),
                        companyName,
                        entry.ToFullPath(),
                        DateOnly.FromDateTime(entry.CreationTimeUtc.LocalDateTime)),
                    enumOptions)
                {
                    ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                    {
                        if (!entry.IsDirectory || IsExcluded(entry.FileName))
                        {
                            return false;
                        }

                        if (options.SearchTerms.Count > 0 && !MatchesAnyTerm(entry.FileName, options.SearchTerms))
                        {
                            return false;
                        }

                        if (options.CreatedAfter is DateOnly afterDate)
                        {
                            var createDate = DateOnly.FromDateTime(entry.CreationTimeUtc.LocalDateTime);
                            if (createDate <= afterDate)
                            {
                                return false;
                            }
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

        results.Sort(static (left, right) =>
        {
            int dateComparison = right.CreateDate.CompareTo(left.CreateDate);
            return dateComparison != 0
                ? dateComparison
                : StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
        });

        return results;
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

    private static bool MatchesAnyTerm(ReadOnlySpan<char> folderName, IReadOnlyList<string> searchTerms)
    {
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
