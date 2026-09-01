using Search.Models;
using System;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Search
{
    public class Program
    {
        static int Main(string[] args)
        {
            var argList = ArgumentParser.ParseArguments(args).ToArray();

            if (argList.Length == 0)
            {
                PrintUsage();
                return 1;
            }
            else
            {
                Console.WriteLine($"Searching for: {string.Join(", ", argList)}");
            }

            var directorySearcher = new DirectorySearcher(@"G:\Training\");
            var searchResults = directorySearcher.Search(argList);

            ResultsPrinter.Print(searchResults);

            return 0;
        }

        private static void PrintUsage()
        {
            Console.WriteLine("Usage: Search \n\t<folder_name> OR [-d <date>]");
        }
    }
}
