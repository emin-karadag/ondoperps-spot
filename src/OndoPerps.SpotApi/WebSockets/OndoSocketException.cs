namespace OndoPerps.SpotApi.WebSockets;

/// <summary>
/// The WebSocket server rejected an operation (for example <c>login required</c>, <c>channel unsupported</c> or
/// <c>Rate limit exceeded</c>) or the connection failed.
/// </summary>
public class OndoSocketException : OndoException
{
    /// <summary>Creates an exception.</summary>
    public OndoSocketException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public OndoSocketException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    public OndoSocketException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates an exception for a server error message.</summary>
    public OndoSocketException(string message, string? serverMessage, int? serverCode)
        : base(message)
    {
        ServerMessage = serverMessage;
        ServerCode = serverCode;
    }

    /// <summary>The server's <c>msg</c>, for example <c>channel unsupported</c>.</summary>
    public string? ServerMessage { get; }

    /// <summary>The server's <c>code</c>, if any.</summary>
    public int? ServerCode { get; }

    /// <summary>Whether the server reported that the channel is not available for this account (for example <c>balanceSpot</c>).</summary>
    public bool IsChannelUnsupported => string.Equals(ServerMessage, "channel unsupported", StringComparison.OrdinalIgnoreCase);
}
