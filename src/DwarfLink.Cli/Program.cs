namespace DwarfLink.Cli;

/// <summary>
/// Entry point of the <c>dwarflink</c> command.
/// </summary>
/// <remarks>
/// Placeholder of milestone M0; the commands are added in milestone M3 (PLAN.md, section 10).
/// </remarks>
internal static class Program
{
    /// <summary>
    /// Runs the command.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The process exit code; 0 on success.</returns>
    private static int Main(string[] args)
    {
        System.Console.Error.WriteLine("dwarflink: no commands are implemented yet.");
        return args.Length == 0 ? 0 : 1;
    }
}
