using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DwarfLink.Model;

namespace DwarfLink.Projection;

/// <summary>Projects the functions that can be called through the RPC server of the firmware.</summary>
internal sealed class FunctionProjector
{
    // The names of runtimes/c/dwarflink_rpc.h.
    private const string ServerType = "dwarflink_rpc_server_t";
    private const string ServerPrefix = "dwarflink_rpc_";

    private readonly ProjectionContext context;
    private readonly List<(FirmwareFunction Function, string UnitName)> functions = new List<(FirmwareFunction Function, string UnitName)>();
    private readonly List<string> omitted = new List<string>();
    private readonly Variable? server;
    private readonly string serverPath = string.Empty;

    /// <summary>Selects the functions; none if the firmware has no server.</summary>
    /// <param name="context">The context.</param>
    /// <param name="allUnits">All units, because the server can be in one that is not selected.</param>
    /// <param name="allUnitNames">The names of all units.</param>
    /// <param name="units">The selected units.</param>
    /// <param name="unitNames">The names of the selected units.</param>
    internal FunctionProjector(
        ProjectionContext context,
        IReadOnlyList<FirmwareUnit> allUnits,
        IReadOnlyList<string> allUnitNames,
        IReadOnlyList<FirmwareUnit> units,
        IReadOnlyList<string> unitNames)
    {
        this.context = context;
        if (context.Profile.Functions == FunctionSelection.None)
        {
            return;
        }

        List<(Variable Variable, string Path)> servers = allUnits.Zip(allUnitNames)
            .SelectMany(pair => pair.First.Variables.Where(IsServer).Select(variable => (variable, pair.Second + "." + variable.Name)))
            .ToList();
        if (servers.Count == 0)
        {
            return;
        }

        (server, serverPath) = servers[0];
        if (servers.Count > 1)
        {
            context.Notes.Add($"The firmware has {servers.Count} RPC servers; functions are called through '{serverPath}'.");
        }

        foreach ((FirmwareUnit unit, string unitName) in units.Zip(unitNames))
        {
            // Compilers can write optimized functions in any order.
            foreach (FirmwareFunction function in unit.Subprograms.OrderBy(function => function.Location?.Line))
            {
                Select(function, unitName);
            }
        }
    }

    /// <summary>The types that the selected functions use, with the names of the units.</summary>
    internal IEnumerable<(ModelType Type, string UnitName)> Types => functions.SelectMany(pair =>
        pair.Function.Parameters.Select(parameter => parameter.Type).Append(pair.Function.ResultType).Select(type => (type, pair.UnitName)));

    /// <summary>Whether a variable belongs to the RPC server and not to the application: the server itself and the pointers of <c>DWARFLINK_RPC_KEEP</c>.</summary>
    /// <param name="variable">The variable.</param>
    /// <returns><see langword="true"/> if it is not generated.</returns>
    internal static bool IsInternal(Variable variable)
    {
        return IsServer(variable) || variable.Name.StartsWith(ServerPrefix, StringComparison.Ordinal);
    }

    /// <summary>Projects the selected functions.</summary>
    /// <param name="typeNames">The scope for the names of all types.</param>
    /// <param name="types">The projected types.</param>
    /// <param name="rootName">The name of the root class.</param>
    /// <returns>The functions, or <see langword="null"/> if none can be called.</returns>
    internal FunctionGroupView? CreateGroup(NameScope typeNames, TypeProjector types, string rootName)
    {
        FunctionGroupView? group = null;
        if (server is not null)
        {
            string typeName = typeNames.Add(NameConverter.ConvertWithoutAffixes(rootName + "_functions", context.Profile.Naming.Type), "the class of the functions");
            NameScope scope = context.CreateScope($"in '{typeName}'", [.. context.Target.Identifiers.Reserved.Functions, typeName]);
            HashSet<string> repeatedNames = functions.GroupBy(pair => pair.Function.Name).Where(equal => equal.Count() > 1).Select(equal => equal.Key).ToHashSet();
            List<FunctionView> views = functions
                .Select(pair => CreateFunction(pair.Function, pair.UnitName, repeatedNames.Contains(pair.Function.Name), scope, types))
                .OfType<FunctionView>()
                .ToList();
            group = views.Count == 0 ? null : new FunctionGroupView
            {
                TypeName = context.Escape(typeName),
                ServerPath = serverPath,
                ServerAddress = server.Address,
                RegistersSize = GetRegistersSize((StructType)server.Type),
                Functions = views,
            };
        }

        if (omitted.Count > 0)
        {
            context.Notes.Add($"{omitted.Count} functions are left out, because they cannot be called: {string.Join(", ", omitted)}.");
        }

        return group;
    }

    private static bool IsServer(Variable variable)
    {
        return variable.Type is StructType { Name: ServerType, IsIncomplete: false };
    }

    // The buffer follows the registers.
    private static int GetRegistersSize(StructType type)
    {
        return (int)(type.Members.Single(member => member.Name == "buffer").Offset - type.Members.Single(member => member.Name == "registers").Offset);
    }

    private static string WriteSignature(FirmwareFunction function)
    {
        string parameters = function.Parameters.Count == 0 ? "void"
            : string.Join(", ", function.Parameters.Select(parameter => parameter.Name is null ? parameter.TypeName : WriteDeclaration(parameter.TypeName, parameter.Name)));
        return WriteDeclaration(function.ResultTypeName, $"{function.Name}({parameters})");
    }

    // The name in a declaration follows the first "*" in parentheses: "void (*)(int)" is "void (*name)(int)".
    private static string WriteDeclaration(string type, string name)
    {
        int position = type.IndexOf("(*", StringComparison.Ordinal);
        return position >= 0 ? type.Insert(position + 2, name)
            : type.EndsWith('*') ? type + name
            : type + " " + name;
    }

    private void Select(FirmwareFunction function, string unitName)
    {
        // "main" runs already, and the server refuses calls of itself.
        bool isSelected = (context.Profile.Functions == FunctionSelection.All || (function.IsExternal && !function.Name.StartsWith('_')))
            && function.Name != "main"
            && !function.Name.StartsWith(ServerPrefix, StringComparison.Ordinal);

        // An inline function can have code in several units.
        if (!isSelected || (function.IsExternal && functions.Exists(pair => pair.Function.IsExternal && pair.Function.Name == function.Name)))
        {
            return;
        }

        string? reason = function.Obstacle switch
        {
            CallObstacle.None when function.Layout is not null => FindMissingSnapshot(function),
            CallObstacle.ChangedConvention => "changed by the optimizer",
            CallObstacle.NoReturn => "does not return",
            CallObstacle.VariableArguments => "variable arguments",
            _ => "type of a parameter or the result",
        };
        if (reason is null)
        {
            functions.Add((function, unitName));
        }
        else
        {
            Omit(function, unitName, reason);
        }
    }

    private string? FindMissingSnapshot(FirmwareFunction function)
    {
        return !context.Profile.GenerateSnapshots && function.Parameters.Select(parameter => parameter.Type).Append(function.ResultType).Any(type => type is CompositeType)
            ? "struct by value needs 'generateSnapshots'"
            : null;
    }

    private void Omit(FirmwareFunction function, string unitName, string reason)
    {
        omitted.Add($"{unitName}.{function.Name} ({reason})");
    }

    private FunctionView? CreateFunction(FirmwareFunction function, string unitName, bool needsUnit, NameScope scope, TypeProjector types)
    {
        CallLayout layout = function.Layout ?? throw new ArgumentException("The function cannot be called.", nameof(function));
        List<TypeView> parameterTypes = function.Parameters.Select(parameter => types.GetView(parameter.Type)).OfType<TypeView>().ToList();
        TypeView? resultType = function.ResultType is VoidType ? null : types.GetView(function.ResultType);
        if (parameterTypes.Count < function.Parameters.Count
            || parameterTypes.Exists(type => type.Kind == TypeKind.Opaque)
            || (function.ResultType is not VoidType && resultType is null or { Kind: TypeKind.Opaque }))
        {
            Omit(function, unitName, $"{context.Target.DisplayName} has no such type");
            return null;
        }

        string path = unitName + "." + function.Name;
        string name = context.FindRename(path) ?? NameConverter.Convert(needsUnit ? unitName + "_" + function.Name : function.Name, context.Profile.Naming.Call);
        NameScope parameterScope = context.CreateScope($"in the function '{path}'", context.Target.Identifiers.Reserved.Parameters);
        List<ParameterView> parameters = new List<ParameterView>();
        for (int i = 0; i < function.Parameters.Count; i++)
        {
            FunctionParameter parameter = function.Parameters[i];
            string cName = parameter.Name ?? string.Create(CultureInfo.InvariantCulture, $"argument{i + 1}");
            string parameterPath = path + "." + cName;
            string parameterName = NameConverter.Convert(cName, context.Profile.Naming.Parameter);
            parameters.Add(new ParameterView
            {
                Name = context.Escape(parameterScope.Add(parameterName, parameterPath)),
                CName = parameter.Name,
                CType = parameter.TypeName,
                Type = parameterTypes[i],
                Parts = layout.Arguments[i],
            });
        }

        return new FunctionView
        {
            Name = context.Escape(scope.Add(name, path)),
            Path = path,
            CName = function.Name,
            Signature = WriteSignature(function),
            Location = ProjectionContext.WriteLocation(function.Location),
            Address = function.Address | 1, // there are only layouts for Cortex-M, which always runs Thumb code
            Parameters = parameters,
            Result = resultType is null ? null : new ResultView
            {
                CType = function.ResultTypeName,
                Type = resultType,
                IsThroughMemory = layout.ReturnsThroughMemory,
                Offset = layout.Result?.Offset ?? 0,
            },
            StackSize = layout.StackSize,
        };
    }
}
