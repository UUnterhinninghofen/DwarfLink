using System;

namespace DwarfLink.Rendering;

/// <summary>A target or template is missing or has an error, or the output cannot be written.</summary>
public sealed class RenderingException : Exception
{
    /// <summary>Initializes the exception with a default message.</summary>
    public RenderingException()
    {
    }

    /// <summary>Initializes the exception with a message.</summary>
    /// <param name="message">The message.</param>
    public RenderingException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes the exception with a message and its cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public RenderingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
