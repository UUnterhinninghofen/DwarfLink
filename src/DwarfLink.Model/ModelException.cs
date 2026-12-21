using System;

namespace DwarfLink.Model;

/// <summary>The model of a firmware cannot be built, because the file is not an ELF file, has no debug information or is damaged.</summary>
public sealed class ModelException : Exception
{
    /// <summary>Initializes the exception with a default message.</summary>
    public ModelException()
    {
    }

    /// <summary>Initializes the exception with a message.</summary>
    /// <param name="message">The message.</param>
    public ModelException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes the exception with a message and its cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public ModelException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
