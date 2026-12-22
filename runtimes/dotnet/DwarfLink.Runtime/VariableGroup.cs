using System;

namespace DwarfLink.Runtime;

/// <summary>Base class of the generated classes whose properties are variables: the root, compile units and functions.</summary>
public abstract class VariableGroup
{
    /// <summary>Initializes the group.</summary>
    /// <param name="memory">The memory with the variables.</param>
    protected VariableGroup(TargetMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        Memory = memory;
    }

    /// <summary>The memory with the variables.</summary>
    public TargetMemory Memory { get; }
}
