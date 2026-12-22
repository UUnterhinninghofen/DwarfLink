using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using DwarfLink.Model;
using DwarfLink.Projection;
using DwarfLink.Rendering;

namespace DwarfLink.Cli;

/// <summary>Generates the outputs of a project.</summary>
internal static class GenerateCommand
{
    /// <summary>The name of the project file that is used without <c>--project</c>.</summary>
    internal const string DefaultProjectFile = "dwarflink.json";

    /// <summary>Runs the command.</summary>
    /// <param name="options">The options.</param>
    /// <param name="workingDirectory">The folder for relative paths of the command line.</param>
    /// <param name="output">Receives the results.</param>
    /// <param name="error">Receives the warnings.</param>
    internal static void Run(CommandLineOptions options, string workingDirectory, TextWriter output, TextWriter error)
    {
        (ProjectConfiguration project, string projectFolder) = ReadProject(options, workingDirectory);
        TargetLibrary library = CreateLibrary(options, workingDirectory, projectFolder);
        FirmwareModel model = FirmwareModel.Load(project.Elf, new ModelOptions { IncludeFunctions = true });
        if (model.RemovedVariables.Count > 0)
        {
            output.WriteLine($"{model.RemovedVariables.Count} variables are left out, because the linker removed them.");
        }

        // All outputs are created before the first one is written, so that an error does not leave half of them.
        List<(OutputConfiguration Output, IReadOnlyList<RenderedFile> Files)> results = new List<(OutputConfiguration Output, IReadOnlyList<RenderedFile> Files)>();
        SourceFilter filter = new SourceFilter(project.Include, project.Exclude);
        foreach (OutputConfiguration configuration in project.Outputs)
        {
            TargetDefinition target = library.ReadTarget(configuration.Target);
            Profile profile = ReadProfile(library, configuration, target, options.Overrides, projectFolder);
            FirmwareView view = Projector.Project(model, Path.GetFileName(project.Elf), target, profile, filter);
            TemplateRenderer renderer = new TemplateRenderer(library, configuration.Target);
            foreach (string warning in view.Warnings.Prepend(renderer.CheckVersion(target)).OfType<string>())
            {
                error.WriteLine($"dwarflink: warning: {configuration.Target}: {warning}");
            }

            foreach (string note in view.Notes)
            {
                output.WriteLine($"{configuration.Target}: {note}");
            }

            results.Add((configuration, renderer.Render(view)));
        }

        foreach ((OutputConfiguration configuration, IReadOnlyList<RenderedFile> files) in results)
        {
            (int written, int removed) = OutputFolder.Write(configuration.Out, files);
            output.WriteLine($"{configuration.Target}: {files.Count} files in {configuration.Out} ({written} written, {removed} removed)");
        }
    }

    /// <summary>Finds the targets of the command line, of the project and the built-in ones.</summary>
    /// <param name="options">The options.</param>
    /// <param name="workingDirectory">The folder for relative paths of the command line.</param>
    /// <param name="projectFolder">The folder of the project file.</param>
    /// <returns>The library.</returns>
    internal static TargetLibrary CreateLibrary(CommandLineOptions options, string workingDirectory, string projectFolder)
    {
        List<ITargetLayer> layers = [new FolderTargetLayer(Path.Combine(projectFolder, ".dwarflink", "targets"))];
        if (options.TargetFolder is not null)
        {
            string folder = Path.GetFullPath(options.TargetFolder, workingDirectory);
            if (!Directory.Exists(folder))
            {
                throw new UsageException($"The folder '{folder}' of '--target-dir' does not exist.");
            }

            layers.Add(new FolderTargetLayer(folder));
        }

        layers.Add(new EmbeddedTargetLayer(typeof(GenerateCommand).Assembly));
        return new TargetLibrary(layers);
    }

    // The paths of the result are absolute.
    private static (ProjectConfiguration Project, string Folder) ReadProject(CommandLineOptions options, string workingDirectory)
    {
        string path = Path.GetFullPath(options.Project ?? DefaultProjectFile, workingDirectory);
        string folder = Path.GetDirectoryName(path) ?? workingDirectory;
        ProjectConfiguration? project = null;
        if (File.Exists(path))
        {
            project = new ConfigurationReader().ReadProject(new ConfigurationFile(path, File.ReadAllText(path)));
            project = project with
            {
                Elf = Path.GetFullPath(project.Elf, folder),
                Outputs = project.Outputs.Select(output => output with { Out = Path.GetFullPath(output.Out, folder) }).ToList(),
            };
        }
        else if (options.Project is not null || options.Elf is null || options.Target is null || options.Out is null)
        {
            throw new UsageException($"The project file '{path}' does not exist. Without one, '--elf', '--target' and '--out' are needed.");
        }

        string? elf = options.Elf is null ? null : Path.GetFullPath(options.Elf, workingDirectory);
        string? outputFolder = options.Out is null ? null : Path.GetFullPath(options.Out, workingDirectory);
        project ??= new ProjectConfiguration { Elf = elf ?? string.Empty, Outputs = [] };
        return (project with { Elf = elf ?? project.Elf, Outputs = SelectOutputs(options, project.Outputs, outputFolder) }, folder);
    }

    private static List<OutputConfiguration> SelectOutputs(CommandLineOptions options, IReadOnlyList<OutputConfiguration> outputs, string? folder)
    {
        List<OutputConfiguration> selected = outputs.Where(output => options.Target is null || output.Target == options.Target).ToList();
        if (selected.Count == 0 && options.Target is not null && folder is not null)
        {
            selected.Add(new OutputConfiguration { Target = options.Target, Out = folder });
        }

        if (selected.Count == 0)
        {
            throw new UsageException(options.Target is null ? "The project file has no outputs." : $"The project file has no output for '{options.Target}'. Add '--out' to generate one.");
        }

        if (selected.Count > 1 && (folder is not null || options.Profile is not null))
        {
            throw new UsageException("'--out' and '--profile' are for one output. Select it with '--target'.");
        }

        return selected.ConvertAll(output => output with { Out = folder ?? output.Out, Profile = options.Profile ?? output.Profile });
    }

    private static Profile ReadProfile(TargetLibrary library, OutputConfiguration output, TargetDefinition target, JsonObject overrides, string projectFolder)
    {
        ConfigurationFile? Find(string name)
        {
            if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                return library.FindProfile(output.Target, name);
            }

            string path = Path.GetFullPath(name, projectFolder);
            return File.Exists(path) ? new ConfigurationFile(path, File.ReadAllText(path)) : null;
        }

        return new ConfigurationReader().ReadProfile(output.Profile ?? target.DefaultProfile, Find, output.Options ?? new JsonObject(), overrides);
    }
}
