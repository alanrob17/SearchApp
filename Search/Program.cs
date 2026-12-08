using System.Globalization;
using Search.Configuration;
using Search.Models;

namespace Search;

public static class Program
{
    public static int Main(string[] args)
    {
        var parseResult = ArgumentParser.Parse(args);

        if (parseResult.ShowHelp)
        {
            PrintUsage();
            return args.Length == 0 ? 1 : 0;
        }

        if (!parseResult.IsSuccess || parseResult.Options is null)
        {
            Console.Error.WriteLine($"Error: {parseResult.ErrorMessage}");
            Console.Error.WriteLine();
            PrintUsage();
            return 1;
        }

        var options = parseResult.Options;

        SearchConfig config;
        try
        {
            config = SearchConfigLoader.Load();
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine($"Configuration error: {ex.Message}");
            return 1;
        }

        var rootDirectory = options.RootDirectoryOverride ?? config.RootDirectory;
        Console.WriteLine(FormatSearchSummary(options, rootDirectory));

        try
        {
            var directorySearcher = new DirectorySearcher(
                rootDirectory,
                config.ExcludedFolders,
                cacheEnabled: config.CacheEnabled && !options.DisableCache,
                cacheDirectory: config.CacheDirectory);
            var searchResults = directorySearcher.Search(options);
            ResultsPrinter.Print(searchResults);
            return 0;
        }
        catch (Exception ex) when (ex is DirectoryNotFoundException or UnauthorizedAccessException or IOException)
        {
            Console.Error.WriteLine($"Search failed: {ex.Message}");
            return 1;
        }
    }

    private static string FormatSearchSummary(SearchOptions options, string rootDirectory)
    {
        var parts = new List<string>();

        if (options.SearchTerms.Count > 0)
        {
            parts.Add($"terms: {string.Join(", ", options.SearchTerms)}");
        }

        if (options.CreatedAfter is DateOnly afterDate)
        {
            parts.Add($"created after {afterDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        }

        return $"Searching '{rootDirectory}' ({string.Join("; ", parts)})";
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: Search [<terms>] [-d|--after <date>] [-r|--root <path>] [--refresh] [--no-cache] [-h|--help]");
        Console.WriteLine("  <terms>              One or more search phrases separated by '|' (e.g. \"ASP.Net Core|Docker\")");
        Console.WriteLine("  -d, --after <date>   Filter projects created after <date> (yyyy-MM-dd, dd-MM-yyyy, dd/MM/yyyy)");
        Console.WriteLine("  -r, --root <path>    Override the root training directory from appsettings.json");
        Console.WriteLine("  --refresh            Force a full rescan and rebuild the local search index cache");
        Console.WriteLine("  --no-cache           Bypass the local search index cache for this run");
        Console.WriteLine("  -h, --help           Show this help message");
    }
}
