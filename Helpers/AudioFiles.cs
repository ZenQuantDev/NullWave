using System;
using System.IO;
using System.Linq;

namespace NullWave.Helpers;

/// <summary>The audio file types NullWave accepts: one list for adding, picking, browsing and library maintenance.</summary>
public static class AudioFiles
{
    public static readonly string[] Extensions = [".mp3", ".m4a", ".m4b", ".flac", ".wav", ".ogg", ".opus", ".aac", ".wma"];

    /// <summary>The same list as file-picker patterns.</summary>
    public static string[] Patterns => Extensions.Select(e => "*" + e).ToArray();

    public static bool IsAudio(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
