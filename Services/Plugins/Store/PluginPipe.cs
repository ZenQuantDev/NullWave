using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Services.Plugins.Store;

/// <summary>
/// The wire format between NullWave and a plugin host process: one JSON object per line, UTF-8, bounded in size.
/// Request {id, method, args}; reply {id, result} or {id, error}; log {log, level}.
/// </summary>
internal sealed class PluginPipe(Stream input, Stream output, int maxChars = PluginPipe.DefaultMaxChars)
{
    public const int DefaultMaxChars = 1024 * 1024;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly StreamReader _reader = new(input, new UTF8Encoding(false));
    private readonly char[] _chunk = new char[4096];
    private readonly StringBuilder _pending = new();
    private readonly SemaphoreSlim _writing = new(1, 1);

    /// <summary>The next message; null when the other side closed. Throws on an over-long or unreadable one.</summary>
    public async Task<JsonElement?> ReadAsync()
    {
        var searched = 0;
        while (true)
        {
            for (; searched < _pending.Length; searched++)
            {
                if (_pending[searched] != '\n') continue;
                if (searched > maxChars) throw new InvalidDataException("Message too large.");
                var line = _pending.ToString(0, searched);
                _pending.Remove(0, searched + 1);
                using var document = JsonDocument.Parse(line);
                return document.RootElement.Clone();
            }
            if (_pending.Length > maxChars) throw new InvalidDataException("Message too large.");
            var read = await _reader.ReadAsync(_chunk, 0, _chunk.Length);
            if (read == 0) return null;
            _pending.Append(_chunk, 0, read);
        }
    }

    /// <summary>Writes one message as a single line of JSON (refused if over the size limit); writers take turns so lines never mix.</summary>
    public async Task WriteAsync(object message)
    {
        // The serializer escapes newlines inside strings, so one message is always one line.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, Json);
        if (bytes.Length > maxChars) throw new InvalidDataException("Message too large.");
        await _writing.WaitAsync();
        try
        {
            await output.WriteAsync(bytes);
            output.WriteByte((byte)'\n');
            await output.FlushAsync();
        }
        finally
        {
            _writing.Release();
        }
    }
}
