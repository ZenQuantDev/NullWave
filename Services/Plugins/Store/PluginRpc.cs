using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO.Pipelines;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Services.Plugins.Store;

/// <summary>Carries the kind of an exception over the pipe, so a network problem stays a network problem on the other side.</summary>
internal static class PluginError
{
    /// <summary>The short name an exception travels under; empty for everything without a special meaning.</summary>
    public static string KindOf(Exception ex) => ex switch
    {
        RequestsPausedException => "paused",
        HttpRequestException => "http",
        OperationCanceledException => "canceled",
        _ => "",
    };

    /// <summary>The exception a message with an "error" stands for.</summary>
    public static Exception From(JsonElement message, string prefix = "")
    {
        var text = prefix + message.GetProperty("error").GetString();
        return (message.TryGetProperty("kind", out var kind) ? kind.GetString() : "") switch
        {
            "paused" => new RequestsPausedException(text),
            "http" => new HttpRequestException(text),
            "canceled" => new TaskCanceledException(text),
            _ => new InvalidOperationException(text),
        };
    }
}

/// <summary>
/// Calls from the plugin host process to NullWave over the same pipe: request {rid, call, args}, answer {rid, result}
/// or {rid, error, kind}. "http" sends its body afterwards as {rid, chunk} messages and {rid, end}: the child has no
/// network of its own to rely on, the app makes the request. {stop: rid} says the plugin no longer wants the answer.
/// </summary>
internal sealed class ChildCalls(PluginPipe pipe)
{
    // The body pipe exists before the request goes out, so a chunk can never arrive ahead of it.
    private sealed record Waiting(TaskCompletionSource<JsonElement> Reply, Pipe? Body);

    private readonly ConcurrentDictionary<int, Waiting> _pending = new();
    private int _next;

    /// <summary>Sends a numbered request to the other side and waits for the answer with the same number.</summary>
    public Task<JsonElement> CallAsync(string call, object args, CancellationToken ct) => CallAsync(call, args, null, ct);

    private async Task<JsonElement> CallAsync(string call, object args, Pipe? body, CancellationToken ct)
    {
        var rid = Interlocked.Increment(ref _next);
        var waiting = new Waiting(new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously), body);
        _pending[rid] = waiting;
        try
        {
            await pipe.WriteAsync(new { rid, call, args });
            return await waiting.Reply.Task.WaitAsync(ct);
        }
        catch (Exception ex)
        {
            _pending.TryRemove(rid, out _);
            if (ex is OperationCanceledException) await pipe.WriteAsync(new { stop = rid });
            throw;
        }
    }

    /// <summary>Hands an answer (or a piece of one) from the app to the call waiting for it.</summary>
    public async Task CompleteAsync(JsonElement message)
    {
        var rid = message.GetProperty("rid").GetInt32();
        if (!_pending.TryGetValue(rid, out var call)) return;
        if (message.TryGetProperty("chunk", out var chunk))
        {
            var written = call.Body == null ? default : await call.Body.Writer.WriteAsync(chunk.GetBytesFromBase64());
            if (!written.IsCompleted) return;
            _pending.TryRemove(rid, out _);   // the plugin closed the answer early
            await pipe.WriteAsync(new { stop = rid });
            return;
        }
        if (message.TryGetProperty("result", out var result))
        {
            if (call.Body == null) _pending.TryRemove(rid, out _);
            call.Reply.TrySetResult(result);
            return;
        }
        _pending.TryRemove(rid, out _);
        var error = message.TryGetProperty("error", out _) ? PluginError.From(message) : null;
        if (error != null && call.Reply.TrySetException(error)) return;
        call.Body?.Writer.Complete(error);
    }

    /// <summary>The child's HttpClient transport: every request is made by the app, under the plugin's own permissions.</summary>
    public sealed class RpcHttpHandler(ChildCalls calls) : HttpMessageHandler
    {
        /// <summary>Lets the confined plugin make web requests: the request is sent to the app, which makes it (with its size limit and domain rules) and passes the answer on as it arrives.</summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content == null ? [] : await request.Content.ReadAsByteArrayAsync(ct);
            if (body.Length > AppSide.MaxRequestBytes) throw new HttpRequestException("The request body is too large for a store plugin.");
            var headers = request.Headers.Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
                .Select(h => new[] { h.Key, string.Join(", ", h.Value) }).ToArray();
            // Never waits for the plugin to read: one slow reader must not hold up the other answers in the pipe.
            var answer = new Pipe(new PipeOptions(pauseWriterThreshold: 0, useSynchronizationContext: false));
            var head = await calls.CallAsync("http", new
            {
                method = request.Method.Method,
                url = request.RequestUri!.AbsoluteUri,
                headers,
                body = Convert.ToBase64String(body),
            }, answer, ct);

            var response = new HttpResponseMessage((HttpStatusCode)head.GetProperty("status").GetInt32())
            {
                Content = new StreamContent(answer.Reader.AsStream()),
                RequestMessage = request,
            };
            foreach (var pair in head.GetProperty("headers").EnumerateArray())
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
        // A message is one line of at most 1 MiB, and base64 adds a third: a request body stays well under that.
        public const int MaxRequestBytes = 512 * 1024;
        /// <summary>One answer. Large enough for the progress lines of a model download that takes hours.</summary>
        public const int MaxAnswerBytes = 32 * 1024 * 1024;
        private const int ChunkBytes = 32 * 1024;

        /// <summary>Runs a web request on behalf of the plugin and sends the answer on in pieces, up to <see cref="MaxAnswerBytes"/>.</summary>
        public static async Task HttpAsync(HttpClient http, PluginPipe pipe, int rid, JsonElement args, CancellationToken ct)
        {
            using var request = new HttpRequestMessage(new HttpMethod(args.GetProperty("method").GetString()!), args.GetProperty("url").GetString());
            var body = Convert.FromBase64String(args.GetProperty("body").GetString() ?? "");
            if (body.Length > MaxRequestBytes) throw new HttpRequestException("The request body is too large for a store plugin.");
            if (body.Length > 0) request.Content = new ByteArrayContent(body);
            foreach (var pair in args.GetProperty("headers").EnumerateArray())
            {
                var name = pair[0].GetString()!;
                if (name.Equals("Host", StringComparison.OrdinalIgnoreCase)) continue;   // the plugin may not name another site on an allowed server
                var value = pair[1].GetString() ?? "";
                if (!request.Headers.TryAddWithoutValidation(name, value)) request.Content?.Headers.TryAddWithoutValidation(name, value);
            }

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var headers = response.Headers.Concat(response.Content.Headers)
                .Select(h => new[] { h.Key, string.Join(", ", h.Value) }).ToArray();
            await pipe.WriteAsync(new { rid, result = new { status = (int)response.StatusCode, headers } });

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var buffer = new byte[ChunkBytes];
            var total = 0;
            int read;
            while ((read = await stream.ReadAsync(buffer, ct)) > 0)
            {
                if ((total += read) > MaxAnswerBytes) throw new HttpRequestException("The answer is too large for a store plugin.");
                await pipe.WriteAsync(new { rid, chunk = Convert.ToBase64String(buffer, 0, read) });
            }
            await pipe.WriteAsync(new { rid, end = true });
        }
    }
}
