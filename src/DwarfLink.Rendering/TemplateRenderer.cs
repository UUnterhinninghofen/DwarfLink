using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using DwarfLink.Projection;
using Scriban;
using Scriban.Parsing;
using Scriban.Runtime;
using Scriban.Syntax;

namespace DwarfLink.Rendering;

/// <summary>Renders a view model with the templates of a target.</summary>
/// <remarks>
/// The template <c>file.sbn</c> is rendered once for each file with the variables <c>firmware</c>
/// (<see cref="FirmwareView"/>) and <c>file</c> (<see cref="FileView"/>); it includes the others.
/// </remarks>
public sealed class TemplateRenderer
{
    private const string EntryTemplate = "file.sbn";

    private readonly TargetLibrary library;
    private readonly string target;

    /// <summary>Initializes the renderer.</summary>
    /// <param name="library">The library with the templates.</param>
    /// <param name="target">The name of the target.</param>
    public TemplateRenderer(TargetLibrary library, string target)
    {
        ArgumentNullException.ThrowIfNull(library);
        this.library = library;
        this.target = target;
    }

    /// <summary>Checks whether the templates are written for the current view model.</summary>
    /// <param name="definition">The definition of the target.</param>
    /// <returns>A warning that names the affected templates, or <see langword="null"/>.</returns>
    public string? CheckVersion(TargetDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.ViewModelVersion == FirmwareView.CurrentVersion)
        {
            return null;
        }

        IReadOnlyList<string> templates = library.GetCustomTemplates(target);
        return $"The target '{target}' is written for version {definition.ViewModelVersion} of the view model, but this version of DwarfLink has version {FirmwareView.CurrentVersion}. "
            + $"Check these templates and then change 'viewModelVersion' in target.json: {(templates.Count == 0 ? "none" : string.Join(", ", templates))}.";
    }

    /// <summary>Renders all files.</summary>
    /// <param name="firmware">The view model.</param>
    /// <returns>The files.</returns>
    /// <exception cref="RenderingException">A template is missing or has an error.</exception>
    public IReadOnlyList<RenderedFile> Render(FirmwareView firmware)
    {
        ArgumentNullException.ThrowIfNull(firmware);
        Loader loader = new Loader(library, target);
        TemplateFunctions globals = new TemplateFunctions();
        globals.SetValue("firmware", firmware, true);

        // Firmware can have any number of variables; the limits of Scriban are for templates from unknown sources.
        TemplateContext context = new TemplateContext
        {
            TemplateLoader = loader,
            StrictVariables = true,
            EnableRelaxedMemberAccess = false,
            NewLine = "\n",

            // The renamer of Scriban makes "ctype" of "CType".
            MemberRenamer = member => JsonNamingPolicy.SnakeCaseLower.ConvertName(member.Name),
            LoopLimit = 0,
            LimitToString = 0,
        };
        context.PushGlobal(globals);

        try
        {
            ConfigurationFile entry = loader.Find(EntryTemplate);
            Template template = Template.Parse(entry.Text, entry.Name);
            if (template.HasErrors)
            {
                throw new RenderingException(string.Join('\n', template.Messages));
            }

            List<RenderedFile> files = new List<RenderedFile>();
            foreach (FileView file in firmware.Files)
            {
                globals.SetValue("file", file, false);
                files.Add(new RenderedFile(file.Path, CleanUp(template.Render(context))));
            }

            return files;
        }
        catch (ScriptRuntimeException exception)
        {
            // The message starts with the name of the template and the position.
            throw new RenderingException(exception.Message, exception);
        }
    }

    // Included text is indented, also its empty lines.
    private static string CleanUp(string text)
    {
        IEnumerable<string> lines = text.ReplaceLineEndings("\n").Split('\n').Select(line => line.TrimEnd());
        return string.Join('\n', lines).Trim('\n') + "\n";
    }

    // The path of a template is its name in messages, which also tells the layer.
    private sealed class Loader(TargetLibrary library, string target) : ITemplateLoader
    {
        private readonly Dictionary<string, string> textsByPath = new Dictionary<string, string>();

        public string GetPath(TemplateContext context, SourceSpan callerSpan, string templateName)
        {
            return Find(templateName).Name;
        }

        public string? Load(TemplateContext context, SourceSpan callerSpan, string templatePath)
        {
            return textsByPath.GetValueOrDefault(templatePath);
        }

        public ValueTask<string?> LoadAsync(TemplateContext context, SourceSpan callerSpan, string templatePath)
        {
            return ValueTask.FromResult(Load(context, callerSpan, templatePath));
        }

        internal ConfigurationFile Find(string templateName)
        {
            ConfigurationFile file = library.FindTemplate(target, templateName)
                ?? throw new RenderingException($"The target '{target}' has no template '{templateName}'.");

            // The line break at the end of the file belongs to the file, not to the text that is included.
            string text = file.Text.ReplaceLineEndings("\n");
            textsByPath[file.Name] = text.EndsWith('\n') ? text[..^1] : text;
            return file;
        }
    }
}
