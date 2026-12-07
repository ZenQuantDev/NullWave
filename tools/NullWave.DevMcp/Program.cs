using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NullWave.DevMcp;

// Dev-only stdio MCP server that forwards tool calls to a running NullWave's dev control pipe.
// Usage: NullWave.DevMcp [--home <data dir of the app>]   (else NULLWAVE_HOME, else the default data dirs)
string? home = null;
var homeIndex = Array.IndexOf(args, "--home");
if (homeIndex >= 0 && homeIndex + 1 < args.Length) home = Path.GetFullPath(args[homeIndex + 1]);

var builder = Host.CreateApplicationBuilder(); // not given args: --home is ours, not host configuration
builder.Logging.ClearProviders();
// stdout is the MCP channel, so every log line goes to stderr.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton(new PipeClient(home));
builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();
await builder.Build().RunAsync();
