using System.Globalization;
using Search.Models;

namespace Search;

/// <summary>
/// Parses command-line arguments into strongly typed <see cref="SearchOptions"/>.
/// </summary>
public static class ArgumentParser
{
    private static readonly string[] SupportedDateFormats =
    [
        "yyyy-MM-dd",
        "yyyy/M/d",
        "d-M-yyyy",
        "d/M/yyyy"
    ];

    public static ArgumentParseResult Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var searchTerms = new List<string>();
        var seenTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateOnly? createdAfter = null;
        int? createdYear = null;
        string? rootOverride = null;
        bool refreshCache = false;
        bool disableCache = false;
        TermMatchMode? matchMode = null;

        for (int i = 0; i < args.Count; i++)
        {
            var arg = args[i];

            if (arg is "-h" or "--help" or "-?")
            {
                return new ArgumentParseResult(null, ShowHelp: true);
            }

            if (arg is "--refresh")
            {
                refreshCache = true;
                continue;
            }

            if (arg is "--no-cache")
            {
                disableCache = true;
                continue;
            }

            if (arg is "--any" or "--or")
            {
                if (matchMode == TermMatchMode.All)
                {
                    return new ArgumentParseResult(
                        null,
                        ErrorMessage: "Cannot combine --any/--or with --all/--and.");
                }

                matchMode = TermMatchMode.Any;
                continue;
            }

            if (arg is "--all" or "--and")
            {
                if (matchMode == TermMatchMode.Any)
                {
                    return new ArgumentParseResult(
                        null,
                        ErrorMessage: "Cannot combine --any/--or with --all/--and.");
                }

                matchMode = TermMatchMode.All;
                continue;
            }

            if (arg is "-d" or "--after")
            {
                if (i + 1 >= args.Count)
                {
                    return new ArgumentParseResult(
                        null,
                        ErrorMessage: "Missing date value for -d. Expected format: yyyy, yyyy-MM-dd, or dd-MM-yyyy.");
                }

                var dateValue = args[++i];
                if (dateValue.Length == 4 &&
                    int.TryParse(dateValue, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedYear) &&
                    parsedYear is >= 1 and <= 9999)
                {
                    createdYear = parsedYear;
                    createdAfter = null;
                    continue;
                }

                if (!DateOnly.TryParseExact(
                    dateValue,
                    SupportedDateFormats,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsedDate))
                {
                    return new ArgumentParseResult(
                        null,
                        ErrorMessage: $"Invalid date '{dateValue}'. Expected format: yyyy, yyyy-MM-dd, or dd-MM-yyyy.");
                }

                createdAfter = parsedDate;
                createdYear = null;
                continue;
            }

            if (arg is "-r" or "--root")
            {
                if (i + 1 >= args.Count || string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    return new ArgumentParseResult(
                        null,
                        ErrorMessage: "Missing directory path for -r/--root.");
                }

                rootOverride = args[++i].Trim();
                continue;
            }

            if (arg.StartsWith('-'))
            {
                return new ArgumentParseResult(null, ErrorMessage: $"Unknown option '{arg}'.");
            }

            foreach (var term in arg.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (seenTerms.Add(term))
                {
                    searchTerms.Add(term);
                }
            }
        }

        if (searchTerms.Count == 0 && createdAfter is null && createdYear is null)
        {
            return new ArgumentParseResult(null, ShowHelp: true);
        }

        return new ArgumentParseResult(
            new SearchOptions(
                searchTerms,
                createdAfter,
                rootOverride,
                refreshCache,
                disableCache,
                matchMode ?? TermMatchMode.All,
                createdYear));
    }
}
