using System;

namespace DwarfLink.Runtime;

/// <summary>A remote procedure call failed.</summary>
public sealed class RemoteCallException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="error">The reason.</param>
    /// <param name="message">The message.</param>
    public RemoteCallException(RemoteCallError error, string message)
        : base(message)
    {
        Error = error;
    }

    /// <summary>The reason.</summary>
    public RemoteCallError Error { get; }
}
