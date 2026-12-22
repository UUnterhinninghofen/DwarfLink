namespace DwarfLink.Runtime;

/// <summary>The reasons why a remote procedure call fails.</summary>
public enum RemoteCallError
{
    /// <summary>There is no RPC server at the expected address, or it does not fit to the generated code.</summary>
    NoServer,

    /// <summary>An earlier call, which ended with a timeout, is still running.</summary>
    Busy,

    /// <summary>The arguments need more space than the buffer of the server has.</summary>
    TooMuchData,

    /// <summary>The server did not start the call in time: the firmware does not call the poll function.</summary>
    NotStarted,

    /// <summary>The function did not return in time.</summary>
    NotReturned,

    /// <summary>The target was reset during the call.</summary>
    TargetReset,

    /// <summary>The server refused the call.</summary>
    Rejected,
}
