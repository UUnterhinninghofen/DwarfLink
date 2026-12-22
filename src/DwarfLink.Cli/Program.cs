using System;
using System.IO;
using System.Reflection;
using DwarfLink.Model;
using DwarfLink.Projection;
using DwarfLink.Rendering;

namespace DwarfLink.Cli;

/// <summary>Entry point of the <c>dwarflink</c> command.</summary>
internal static class Program
{
    private const int ErrorExitCode = 1;
    private const int UsageExitCode = 2;

    private const string Help = """
        Generates remote interfaces for the global variables of a firmware from its ELF file.

        dwarflink [options]                          generate the outputs of the project
        dwarflink target list                        list the targets and their profiles
        dwarflink target export <target> <folder>    copy the files of a target to change them

        Options:
          --project <file>      project file; dwarflink.json in the current folder if missing
          --elf <file>          ELF file, instead of the one of the project
          --target <name>       generate only this output
          --profile <name>      profile of the target, or the path of a .json file
          --out <folder>        output folder
          --set <name>=<value>  value of the profile, for example --set naming.unit.suffix=Module
          --target-dir <folder> folder with own targets or templates
          --help                show this text
          --version             show the version

        Without a project file, --elf, --target and --out are needed.
        """;

    /// <summary>Runs the command.</summary>
    /// <param name="args">The command line arguments.</param>
    /// <param name="workingDirectory">The folder for relative paths.</param>
    /// <param name="output">The standard output.</param>
    /// <param name="error">The standard error output.</param>
    /// <returns>The process exit code: 0 on success, 1 for an error, 2 for a wrong command line.</returns>
    internal static int Run(string[] args, string workingDirectory, TextWriter output, TextWriter error)
    {
        try
        {
            CommandLineOptions options = CommandLineOptions.Parse(args);
            if (options.IsHelp)
            {
                output.WriteLine(Help);
            }
            else if (options.IsVersion)
            {
                output.WriteLine(typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
            }
            else
            {
                RunCommand(options, workingDirectory, output, error);
            }

            return 0;
        }
        catch (UsageException exception)
        {
            error.WriteLine($"dwarflink: error: {exception.Message}");
            error.WriteLine("Run 'dwarflink --help' for help.");
            return UsageExitCode;
        }
        catch (Exception exception) when (exception is ModelException or ConfigurationException or ProjectionException or RenderingException or IOException or UnauthorizedAccessException)
        {
            foreach (string line in exception.Message.Split('\n'))
            {
                error.WriteLine($"dwarflink: error: {line}");
            }

            return ErrorExitCode;
        }
    }

    private static int Main(string[] args)
    {
        return Run(args, Environment.CurrentDirectory, Console.Out, Console.Error);
    }

    private static void RunCommand(CommandLineOptions options, string workingDirectory, TextWriter output, TextWriter error)
    {
        switch (options.Arguments)
        {
            case []:
                GenerateCommand.Run(options, workingDirectory, output, error);
                break;
            case ["target", "list"]:
                TargetLibrary library = GenerateCommand.CreateLibrary(options, workingDirectory, workingDirectory);
                foreach (string target in library.GetTargets())
                {
                    output.WriteLine($"{target}: {string.Join(", ", library.GetProfiles(target))}");
                }

                break;
            case ["target", "export", string name, string folder]:
                foreach (string file in GenerateCommand.CreateLibrary(options, workingDirectory, workingDirectory).Export(name, Path.GetFullPath(folder, workingDirectory)))
                {
                    output.WriteLine(file);
                }

                break;
            default:
                throw new UsageException($"The command '{string.Join(' ', options.Arguments)}' is unknown.");
        }
    }
}
