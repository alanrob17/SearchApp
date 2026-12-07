using Search.Models;
using Xunit;

namespace Search.Tests;

public sealed class ResultsPrinterTests
{
    [Fact]
    public void Print_EmptyResults_WritesNoResultsFound()
    {
        using var writer = new StringWriter();

        ResultsPrinter.Print([], writer);

        Assert.Equal($"No results found.{Environment.NewLine}", writer.ToString());
    }

    [Fact]
    public void Print_SingleAndDoubleDigitDates_FormatsDeterministicallyWithCompanyAndName()
    {
        var results = new List<TrainingProject>
        {
            new("Kubernetes", "Acme", @"G:\Training\Acme\Kubernetes", new DateOnly(2026, 12, 25)),
            new("ASP.Net Core", "Pluralsight", @"G:\Training\Pluralsight\ASP.Net Core", new DateOnly(2026, 2, 5))
        };

        using var writer = new StringWriter();
        ResultsPrinter.Print(results, writer);

        var lines = writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Equal("25/12/2026 - [Acme] Kubernetes", lines[0]);
        Assert.Equal("05/02/2026 - [Pluralsight] ASP.Net Core", lines[1]);
    }
}
