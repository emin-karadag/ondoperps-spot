namespace OndoPerps.SpotApi;

/// <summary>The Ondo Perps environment to connect to.</summary>
public enum OndoEnvironment
{
    /// <summary>Production: <c>https://api.ondoperps.xyz</c> and <c>wss://api.ondoperps.xyz/ws</c>.</summary>
    Production = 0,

    /// <summary>
    /// Sandbox with demo funds: <c>https://api.ondoperps-sandbox.xyz</c> and <c>wss://api.ondoperps-sandbox.xyz/ws</c>.
    /// Sandbox accounts and API keys are separate from production ones.
    /// </summary>
    Sandbox = 1,
}

/// <summary>Well-known Ondo Perps endpoints.</summary>
public static class OndoEndpoints
{
    /// <summary>Production REST base address.</summary>
    public static readonly Uri ProductionRest = new("https://api.ondoperps.xyz/");

    /// <summary>Production WebSocket address.</summary>
    public static readonly Uri ProductionWebSocket = new("wss://api.ondoperps.xyz/ws");

    /// <summary>Sandbox REST base address.</summary>
    public static readonly Uri SandboxRest = new("https://api.ondoperps-sandbox.xyz/");

    /// <summary>Sandbox WebSocket address.</summary>
    public static readonly Uri SandboxWebSocket = new("wss://api.ondoperps-sandbox.xyz/ws");
}
