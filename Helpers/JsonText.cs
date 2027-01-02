using System.Text.Json;

namespace NullWave.Helpers;

/// <summary>How NullWave writes JSON files that people may read.</summary>
internal static class JsonText
{
    /// <summary>Easy to read JSON. Shared, because .NET compiles the code for a type again for every new options object: each saved setting cost 45 methods.</summary>
    public static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
}
