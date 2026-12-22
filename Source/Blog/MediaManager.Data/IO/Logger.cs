namespace MediaManager.IO;

using Spectre.Console;

internal static class Logger
{
    internal static void MarkupLine(string message = "") => AnsiConsole.MarkupLine(message);

    internal static void WriteLine(string message = "") => Console.WriteLine(message);
}