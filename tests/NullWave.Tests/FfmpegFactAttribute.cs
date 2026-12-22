using System;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

/// <summary>
/// A test that needs ffmpeg (and ffprobe). Without them it shows as Skipped with the reason,
/// instead of passing without testing anything.
/// </summary>
public sealed class FfmpegFactAttribute : FactAttribute
{
    internal static readonly Lazy<string?> Missing = new(() =>
        !ProcessRunner.CheckExistsAsync("ffmpeg", ["-version"], 10000).GetAwaiter().GetResult() ? "ffmpeg is not on PATH"
        : !ProcessRunner.CheckExistsAsync("ffprobe", ["-version"], 10000).GetAwaiter().GetResult() ? "ffprobe is not on PATH"
        : null);

    public FfmpegFactAttribute() => Skip = Missing.Value;
}

/// <summary>The same for a test with several inputs.</summary>
public sealed class FfmpegTheoryAttribute : TheoryAttribute
{
    public FfmpegTheoryAttribute() => Skip = FfmpegFactAttribute.Missing.Value;
}
