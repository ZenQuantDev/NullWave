using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Services.Plugins.Store;

/// <summary>
/// Calls from the plugin host process to NullWave over the same pipe: request {rid, call, args}, answer {rid, result}
/// or {rid, error}. Today only "http" exists: the child has no network of its own to rely on, the app makes the request.
/// </summary>
internal sealed class ChildCalls(PluginPipe pipe)
{
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> _pending = new();
    private int _next;

    /// <summary>Sends a numbered request to the other side and waits for the answer with the same number.</summary>
    public async Task<JsonElement> CallAsync(string call, object args, CancellationToken ct)
    {
        var rid = Interlocked.Increment(ref _next);
        var reply = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[rid] = reply;
        try
        {
            await pipe.WriteAsync(new { rid, call, args });
            return await reply.Task.WaitAsync(ct);
        }
        finally { _pending.TryRemove(rid, out _); }
    }

    /// <summary>Hands an answer from the app to the call waiting for it.</summary>
    public void Complete(JsonElement message)
    {
        if (!_pending.TryRemove(message.GetProperty("rid").GetInt32(), out var reply)) return;
        if (message.TryGetProperty("error", out var error)) reply.TrySetException(new HttpRequestException(error.GetString()));
        else reply.TrySetResult(message.GetProperty("result"));
    }

    /// <summary>The child's HttpClient transport: every request is made by the app, under the plugin's own permissions.</summary>
    public sealed class RpcHttpHandler(ChildCalls calls) : HttpMessageHandler
    {
        /// <summary>Lets the confined plugin make web requests: the request is sent to the app, which makes it (with its size limit and domain rules) and returns the answer.</summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content == null ? [] : await request.Content.ReadAsByteArrayAsync(ct);
            if (body.Length > AppSide.MaxBodyBytes) throw new HttpRequestException("The request body is too large for a store plugin.");
            var headers = request.Headers.Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
                .Select(h => new[] { h.Key, string.Join(", ", h.Value) }).ToArray();
            var reply = await calls.CallAsync("http", new
            {
                method = request.Method.Method,
                url = request.RequestUri!.AbsoluteUri,
                headers,
                body = Convert.ToBase64String(body),
            }, ct);

            var response = new HttpResponseMessage((HttpStatusCode)reply.GetProperty("status").GetInt32())
            {
                Content = new ByteArrayContent(Convert.FromBase64String(reply.GetProperty("body").GetString() ?? "")),
                RequestMessage = request,
            };
            foreach (var pair in reply.GetProperty("headers").EnumerateArray())
            {
                var name = pair[0].GetString()!;
                var value = pair[1].GetString() ?? "";
                if (!response.Headers.TryAddWithoutValidation(name, value)) response.Content.Headers.TryAddWithoutValidation(name, value);
            }
            return response;
        }
    }

    /// <summary>What the app does for the child's "http" call.</summary>
    public static class AppSide
    {
        // A message is one line of at most 1 MiB, and base64 adds a third: bodies stay well under that.
        // shortcut: whole bodies in one message (no streaming); a radio search answer is a few tens of KB. Chunk it if a plugin needs more.
        public const int MaxBodyBytes = 512 * 1024;

        /// <summary>Runs a web request on behalf of the plugin (body size is limited) and returns its answer in a form that can go over the pipe.</summary>
        public static async Task<object> HttpAsync(HttpClient http, JsonElement args, CancellationToken ct)
        {
            using var request = new HttpRequestMessage(new HttpMethod(args.GetProperty("method").GetString()!), args.GetProperty("url").GetString());
            var body = Convert.FromBase64String(args.GetProperty("body").GetString() ?? "");
            if (body.Length > MaxBodyBytes) throw new HttpRequestException("The request body is too large for a store plugin.");
            if (body.Length > 0) request.Content = new ByteArrayContent(body);
            foreach (var pair in args.GetProperty("headers").EnumerateArray())
            {
                var name = pair[0].GetString()!;
                if (name.Equals("Host", StringComparison.OrdinalIgnoreCase)) continue;   // the plugin may not name another site on an allowed server
                var value = pair[1].GetString() ?? "";
                if (!request.Headers.TryAddWithoutValidation(name, value)) request.Content?.Headers.TryAddWithoutValidation(name, value);
            }

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new System.IO.MemoryStream();
            var chunk = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > MaxBodyBytes) throw new HttpRequestException("The answer is too large for a store plugin.");
                buffer.Write(chunk, 0, read);
            }
            var headers = response.Headers.Concat(response.Content.Headers)
                .Select(h => new[] { h.Key, string.Join(", ", h.Value) }).ToArray();
            return new { status = (int)response.StatusCode, headers, body = Convert.ToBase64String(buffer.ToArray()) };
        }
    }
}
