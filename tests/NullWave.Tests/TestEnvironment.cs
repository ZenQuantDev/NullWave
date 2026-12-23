using System;
using System.IO;
using System.Runtime.CompilerServices;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

/// <summary>
/// Runs once when the test assembly loads, before any test. Points NullWave's data folder at a
/// throwaway temp folder so no test can ever touch the real library, backups or keys.
/// Requires the NULLWAVE_HOME override in NullWavePaths.cs.
/// </summary>
internal static class TestEnvironment
{
    [ModuleInitializer]
    internal static void Init()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nullwave-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        Environment.SetEnvironmentVariable("NULLWAVE_HOME", dir);
        // Linux: every KeyStoreService of a test would leave a key in the developer's own keyring. GitHub has none either.
        if (OperatingSystem.IsLinux()) Environment.SetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS", "disabled:");

        // Folders holding a test DLL or an open picture stay locked until that run exits, so a later run removes them.
        foreach (var pattern in new[] { "nw-roots-*", "nw-problems-*", "nw-kinds-*", "nw-show-*" })
            foreach (var old in Directory.GetDirectories(Path.GetTempPath(), pattern))
            {
                if (Directory.GetCreationTimeUtc(old) > DateTime.UtcNow.AddHours(-1)) continue;
                try { Directory.Delete(old, recursive: true); } catch { /* still in use */ }
            }

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        };
    }
}

public class TestEnvironmentGuardTests
{
    [Fact]
    public void The_real_keyring_is_out_of_reach_during_tests()
        => Assert.False(new NullWave.Services.Security.SecretServiceProtector().IsAvailable);

    [Fact]
    public void Data_folder_is_a_temp_folder_during_tests()
        => Assert.StartsWith(Path.GetTempPath(), NullWavePaths.DataDir, StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void Legacy_data_folder_is_also_redirected_during_tests()
        => Assert.StartsWith(Path.GetTempPath(), NullWavePaths.LegacyDataDir, StringComparison.OrdinalIgnoreCase);
}