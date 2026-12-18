using System;
using System.Threading.Tasks;

namespace NullWave.Services.P2P;

public enum RemoteResult { Done, Denied, Unreachable }

/// <summary>
/// Foundation for the guest-side remote buttons (v0.7.0, not wired in yet). Turns a <see cref="PeerSession.SendCommandAsync"/> call
/// into the three outcomes a screen shows: it ran, the other device said no (or did not answer), or it could not be reached.
/// </summary>
public static class RemoteControl
{
    /// <summary>Sends a whitelisted remote command: Done if the other device accepted it, Denied if it refused, Unreachable on network or connection errors. A command outside the whitelist throws.</summary>
    public static async Task<RemoteResult> SendAsync(Func<string, Task<bool>> send, string command)
    {
        if (Array.IndexOf(PeerProtocol.Commands, command) < 0) throw new ArgumentException("Not a remote command.", nameof(command));
        try { return await send(command) ? RemoteResult.Done : RemoteResult.Denied; }
        catch (Exception ex) when (ex is PeerException or System.IO.IOException or System.Net.Sockets.SocketException
            or OperationCanceledException or System.Security.Authentication.AuthenticationException)
        { return RemoteResult.Unreachable; }
    }
}
