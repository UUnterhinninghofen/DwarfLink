using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace DwarfLink.Model.Tests;

/// <summary>Writes a model in the format of <c>tools/prototype/golden.py</c>.</summary>
internal static class ModelJson
{
    /// <summary>Converts a model.</summary>
    /// <param name="model">The model.</param>
    /// <returns>The JSON document.</returns>
    internal static JsonObject Write(FirmwareModel model)
    {
        return new JsonObject
        {
            ["units"] = WriteAll(model.Units, unit => new JsonObject
            {
                ["path"] = unit.File.Path,
                ["variables"] = WriteAll(unit.Variables, WriteVariable),
                ["functions"] = WriteAll(unit.Functions, function => new JsonObject
                {
                    ["name"] = function.Name,
                    ["variables"] = WriteAll(function.StaticLocals, WriteVariable),
                }),
                ["subprograms"] = WriteAll(unit.Subprograms, WriteFunction),
            }),
            ["types"] = WriteAll(model.Types, type => new JsonObject
            {
                ["kind"] = GetKind(type),
                ["name"] = type.Name,
                ["size"] = type.Size,
                ["declared"] = WriteLocation(type.Location),
            }),
            ["removed"] = WriteAll(model.RemovedVariables, name => JsonValue.Create(name)),
        };
    }

    private static JsonArray WriteAll<T>(IEnumerable<T> items, Func<T, JsonNode> write)
    {
        return new JsonArray(items.Select(write).ToArray());
    }

    private static string? WriteLocation(SourceLocation? location)
    {
        return location is null ? null : string.Create(CultureInfo.InvariantCulture, $"{location.File.Path}:{location.Line}");
    }

    private static JsonObject WriteVariable(Variable variable)
    {
        return new JsonObject
        {
            ["name"] = variable.Name,
            ["address"] = variable.Address,
            ["const"] = variable.IsConst,
            ["external"] = variable.IsExternal,
            ["spelling"] = variable.TypeName,
            ["declared"] = WriteLocation(variable.Location),
            ["type"] = WriteType(variable.Type, []),
        };
    }

    private static JsonObject WriteFunction(FirmwareFunction function)
    {
        return new JsonObject
        {
            ["name"] = function.Name,
            ["linkage"] = function.LinkageName,
            ["address"] = function.Address,
            ["external"] = function.IsExternal,
            ["obstacle"] = function.Obstacle switch
            {
                CallObstacle.None => null,
                CallObstacle.ChangedConvention => "convention",
                CallObstacle.NoReturn => "no_return",
                CallObstacle.VariableArguments => "variable_arguments",
                _ => "signature",
            },
            ["declared"] = WriteLocation(function.Location),
            ["parameters"] = WriteAll(function.Parameters, parameter => new JsonObject
            {
                ["name"] = parameter.Name,
                ["type"] = WriteType(parameter.Type, []),
                ["spelling"] = parameter.TypeName,
            }),
            ["result"] = WriteType(function.ResultType, []),
            ["spelling"] = function.ResultTypeName,
            ["layout"] = function.Layout is not CallLayout layout ? null : new JsonObject
            {
                ["places"] = WriteAll(layout.Arguments, argument => WriteAll(argument, WritePart)),
                ["result"] = layout.Result is FramePart result ? WritePart(result) : null,
                ["indirect"] = layout.ReturnsThroughMemory,
                ["stack"] = layout.StackSize,
                ["stack_start"] = layout.StackOffset,
            },
        };
    }

    private static JsonArray WritePart(FramePart part)
    {
        return new JsonArray(part.Offset, part.Length);
    }

    private static string GetKind(ModelType type)
    {
        return type switch
        {
            VoidType => "void",
            BaseType => "base",
            EnumType => "enum",
            StructType => "struct",
            UnionType => "union",
            ArrayType => "array",
            PointerType => "pointer",
            FunctionType => "function",
            _ => "opaque",
        };
    }

    // The enclosing structs are passed on, because a struct inside itself is written as a reference.
    private static JsonObject WriteType(ModelType type, ImmutableList<ModelType> enclosing)
    {
        JsonObject json = new JsonObject { ["kind"] = GetKind(type) };
        switch (type)
        {
            case BaseType baseType:
                json["name"] = baseType.Name;
                json["encoding"] = WriteEncoding(baseType.Encoding);
                json["size"] = baseType.Size;
                break;
            case EnumType enumType:
                json["name"] = enumType.Name;
                json["size"] = enumType.Size;
                json["signed"] = enumType.IsSigned;
                json["items"] = WriteAll(enumType.Enumerators, enumerator => new JsonArray(enumerator.Name, (long)enumerator.Value));
                json["declared"] = WriteLocation(enumType.Location);
                break;
            case CompositeType composite when enclosing.Contains(composite):
                json["name"] = composite.Name;
                json["ref"] = true;
                break;
            case CompositeType composite:
                json["name"] = composite.Name;
                json["size"] = composite.Size;
                json["declaration"] = composite.IsIncomplete;
                json["declared"] = WriteLocation(composite.Location);
                json["members"] = WriteAll(composite.Members, member => WriteMember(member, enclosing.Add(composite)));
                break;
            case ArrayType array:
                json["dims"] = WriteAll(array.Dimensions, dimension => JsonValue.Create(dimension));
                json["element"] = WriteType(array.Element, enclosing);
                break;
            case PointerType pointer:
                json["size"] = pointer.Size;
                json["const"] = pointer.IsTargetConst;
                json["target"] = WriteType(pointer.Target, enclosing);
                break;
        }

        return json;
    }

    private static JsonObject WriteMember(CompositeMember member, ImmutableList<ModelType> enclosing)
    {
        JsonObject json = new JsonObject
        {
            ["name"] = member.Name,
            ["offset"] = member.Offset,
            ["const"] = member.IsConst,
            ["spelling"] = member.TypeName,
            ["declared"] = WriteLocation(member.Location),
            ["type"] = WriteType(member.Type, enclosing),
        };
        if (member.BitField is BitField bitField)
        {
            json["bits"] = new JsonObject
            {
                ["storage"] = bitField.StorageSize,
                ["lsb"] = bitField.LeastSignificantBit,
                ["size"] = bitField.BitSize,
            };
        }

        return json;
    }

    private static string WriteEncoding(BaseTypeEncoding encoding)
    {
        return encoding switch
        {
            BaseTypeEncoding.Address => "address",
            BaseTypeEncoding.Boolean => "bool",
            BaseTypeEncoding.FloatingPoint => "float",
            BaseTypeEncoding.SignedInteger => "signed",
            BaseTypeEncoding.SignedCharacter => "signed_char",
            BaseTypeEncoding.UnsignedInteger => "unsigned",
            BaseTypeEncoding.UnsignedCharacter => "unsigned_char",
            BaseTypeEncoding.Utf => "utf",
            _ => "?",
        };
    }
}
