using System.Collections.Generic;
using ElfTools.Dwarf;
using ElfTools.Elf;

namespace DwarfLink.Model;

/// <summary>Builds a <see cref="FirmwareModel"/> from an ELF file; implements the model rules of <c>PLAN.md</c>, section 6.</summary>
internal sealed class ModelBuilder
{
    private readonly ElfFile elf;
    private readonly ModelOptions options;
    private readonly SourceLocationReader locations = new SourceLocationReader();
    private readonly TypeBuilder types;
    private readonly RemovedVariableFilter filter;
    private readonly FunctionReader functionReader;
    private readonly List<string> removedVariables = new List<string>();

    // The variables of the current unit, to read each only once.
    private readonly HashSet<(string Name, ulong Address)> knownVariables = new HashSet<(string Name, ulong Address)>();

    /// <summary>Initializes the builder.</summary>
    /// <param name="elf">The ELF file, which must have debug information.</param>
    /// <param name="options">What to include.</param>
    internal ModelBuilder(ElfFile elf, ModelOptions options)
    {
        this.elf = elf;
        this.options = options;
        types = new TypeBuilder(elf.IsLittleEndian, locations);
        filter = new RemovedVariableFilter(elf);
        functionReader = new FunctionReader(elf, types, locations);
    }

    /// <summary>Reads all units.</summary>
    /// <returns>The model.</returns>
    internal FirmwareModel Build()
    {
        List<FirmwareUnit> units = new List<FirmwareUnit>();
        foreach (CompileUnit unit in elf.GetDwarfInfo().EnumerateCompileUnits())
        {
            // DWARF 5 keeps type units in the same section; they are read through references.
            if (unit.GetTopDie().Tag == DwarfTag.CompileUnit)
            {
                units.Add(ReadUnit(unit));
            }
        }

        TypeMerger merger = new TypeMerger(types.Types);
        List<FirmwareUnit> mergedUnits = units.ConvertAll(unit => Merge(unit, merger));
        return new FirmwareModel
        {
            IsLittleEndian = elf.IsLittleEndian,
            AddressSize = elf.ElfClass == ElfClass.Elf64 ? 8 : 4,
            Units = mergedUnits,
            Types = CollectNamedTypes(mergedUnits),
            RemovedVariables = removedVariables,
        };
    }

    private FirmwareUnit ReadUnit(CompileUnit unit)
    {
        knownVariables.Clear();
        List<Variable> variables = new List<Variable>();
        List<FunctionScope> functions = new List<FunctionScope>();
        foreach (DebugInfoEntry die in unit.GetTopDie().EnumerateChildren())
        {
            if (die.Tag == DwarfTag.Variable)
            {
                AddVariable(die, variables);
            }
            else if (die.Tag == DwarfTag.Subprogram && options.IncludeStaticLocals)
            {
                AddFunction(die, functions, variables);
            }
        }

        return new FirmwareUnit
        {
            File = SourceLocationReader.GetUnitFile(unit),
            Variables = variables,
            Functions = functions,
            Subprograms = options.IncludeFunctions ? functionReader.Read(unit) : [],
        };
    }

    private void AddVariable(DebugInfoEntry die, List<Variable> variables)
    {
        // Variables without a name are made by the compiler: clang describes string literals this way.
        if (VariableLocation.GetAddress(die) is not ulong address || die.GetName() is not string name)
        {
            return;
        }

        // The abstract and the concrete instance of an inlined function can both have the static local.
        if (!knownVariables.Add((name, address)))
        {
            return;
        }

        bool isExternal = die.HasFlag(DwarfAttributeName.External);
        if (filter.IsRemoved(die, name, address, isExternal))
        {
            removedVariables.Add(name);
            return;
        }

        ResolvedType resolved = types.ResolveTypeOf(die, name + "_t");
        variables.Add(new Variable
        {
            Name = name,
            Address = address,
            Type = resolved.Type,
            TypeName = TypeSpelling.Write(die),
            IsConst = resolved.IsConst,
            IsExternal = isExternal,
            Location = locations.GetLocation(die),
        });
    }

    private void AddFunction(DebugInfoEntry die, List<FunctionScope> functions, List<Variable> unitVariables)
    {
        if (die.GetName() is not string name)
        {
            // clang puts the static locals of a function that is inlined everywhere into an entry
            // without a name or a link to the function. They are kept as variables of the unit.
            AddStaticLocals(die, unitVariables);
            return;
        }

        int index = functions.FindIndex(function => function.Name == name);
        List<Variable> staticLocals = index < 0 ? new List<Variable>() : new List<Variable>(functions[index].StaticLocals);
        AddStaticLocals(die, staticLocals);
        if (staticLocals.Count == 0)
        {
            return;
        }

        FunctionScope function = new FunctionScope { Name = name, StaticLocals = staticLocals };
        if (index < 0)
        {
            functions.Add(function);
        }
        else
        {
            functions[index] = function;
        }
    }

    private void AddStaticLocals(DebugInfoEntry scope, List<Variable> variables)
    {
        foreach (DebugInfoEntry die in scope.EnumerateChildren())
        {
            if (die.Tag == DwarfTag.Variable)
            {
                AddVariable(die, variables);
            }
            else if (die.Tag == DwarfTag.LexicalBlock)
            {
                AddStaticLocals(die, variables);
            }
        }
    }

    private FirmwareUnit Merge(FirmwareUnit unit, TypeMerger merger)
    {
        List<FunctionScope> functions = new List<FunctionScope>();
        foreach (FunctionScope function in unit.Functions)
        {
            functions.Add(new FunctionScope { Name = function.Name, StaticLocals = Merge(function.StaticLocals, merger) });
        }

        List<FirmwareFunction> subprograms = new List<FirmwareFunction>();
        foreach (FirmwareFunction function in unit.Subprograms)
        {
            List<FunctionParameter> parameters = new List<FunctionParameter>();
            foreach (FunctionParameter parameter in function.Parameters)
            {
                parameters.Add(parameter with { Type = merger.GetMerged(parameter.Type) });
            }

            subprograms.Add(functionReader.AddLayout(function with { Parameters = parameters, ResultType = merger.GetMerged(function.ResultType) }));
        }

        return new FirmwareUnit { File = unit.File, Variables = Merge(unit.Variables, merger), Functions = functions, Subprograms = subprograms };
    }

    private static List<Variable> Merge(IReadOnlyList<Variable> variables, TypeMerger merger)
    {
        List<Variable> merged = new List<Variable>(variables.Count);
        foreach (Variable variable in variables)
        {
            merged.Add(variable with { Type = merger.GetMerged(variable.Type) });
        }

        return merged;
    }

    private static List<NamedType> CollectNamedTypes(List<FirmwareUnit> units)
    {
        List<NamedType> namedTypes = new List<NamedType>();
        HashSet<ModelType> visited = new HashSet<ModelType>();
        foreach (FirmwareUnit unit in units)
        {
            foreach (Variable variable in unit.Variables)
            {
                CollectNamedTypes(variable.Type, visited, namedTypes);
            }

            foreach (FunctionScope function in unit.Functions)
            {
                foreach (Variable variable in function.StaticLocals)
                {
                    CollectNamedTypes(variable.Type, visited, namedTypes);
                }
            }
        }

        foreach (FirmwareUnit unit in units)
        {
            foreach (FirmwareFunction function in unit.Subprograms)
            {
                CollectNamedTypes(function.ResultType, visited, namedTypes);
                foreach (FunctionParameter parameter in function.Parameters)
                {
                    CollectNamedTypes(parameter.Type, visited, namedTypes);
                }
            }
        }

        return namedTypes;
    }

    private static void CollectNamedTypes(ModelType type, HashSet<ModelType> visited, List<NamedType> namedTypes)
    {
        if (!visited.Add(type))
        {
            return;
        }

        if (type is NamedType named)
        {
            namedTypes.Add(named);
        }

        switch (type)
        {
            case PointerType pointer:
                CollectNamedTypes(pointer.Target, visited, namedTypes);
                break;
            case ArrayType array:
                CollectNamedTypes(array.Element, visited, namedTypes);
                break;
            case CompositeType composite:
                foreach (CompositeMember member in composite.Members)
                {
                    CollectNamedTypes(member.Type, visited, namedTypes);
                }

                break;
        }
    }
}
