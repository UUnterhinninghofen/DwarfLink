using System;

namespace DwarfLink.Projection;

/// <summary>A firmware cannot be generated for a target with a profile, for example because two variables get the same name.</summary>
public sealed class ProjectionException : Exception
{
    /// <summary>Initializes the exception with a default message.</summary>
    public ProjectionException()
    {
    }

    /// <summary>Initializes the exception with a message.</summary>
    /// <param name="message">The message; one line per problem.</param>
    public ProjectionException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes the exception with a message and its cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public ProjectionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
