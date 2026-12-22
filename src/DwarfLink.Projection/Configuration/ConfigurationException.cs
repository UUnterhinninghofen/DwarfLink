using System;

namespace DwarfLink.Projection;

/// <summary>A project file, profile or target definition is invalid.</summary>
public sealed class ConfigurationException : Exception
{
    /// <summary>Initializes the exception with a default message.</summary>
    public ConfigurationException()
    {
    }

    /// <summary>Initializes the exception with a message.</summary>
    /// <param name="message">The message, which names the file.</param>
    public ConfigurationException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes the exception with a message and its cause.</summary>
    /// <param name="message">The message, which names the file.</param>
    /// <param name="innerException">The cause.</param>
    public ConfigurationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
