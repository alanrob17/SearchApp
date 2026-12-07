using System.Globalization;
using Search.Models;

namespace Search;

/// <summary>
/// Formats and prints matched training projects.
/// </summary>
public static class ResultsPrinter
{
    public static void Print(IReadOnlyList<TrainingProject> searchResults, TextWriter? output = null)
    {
        ArgumentNullException.ThrowIfNull(searchResults);
        output ??= Console.Out;

        if (searchResults.Count == 0)
        {
            output.WriteLine("No results found.");
            return;
        }

        foreach (var item in searchResults)
        {
            var formattedDate = item.CreateDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            output.WriteLine($"{formattedDate} - [{item.Company}] {item.Name}");
        }
    }
}
