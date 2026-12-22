using System;

namespace DwarfLink.Cli;

/// <summary>The command line is invalid.</summary>
internal sealed class UsageException : Exception
{
    /// <summary>Initializes the exception with a default message.</summary>
    public UsageException()
    {
    }

    /// <summary>Initializes the exception with a message.</summary>
    /// <param name="message">The message.</param>
    public UsageException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes the exception with a message and its cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public UsageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
