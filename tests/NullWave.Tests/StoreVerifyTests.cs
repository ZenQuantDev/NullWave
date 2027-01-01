using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using NullWave.Services.Plugins.Store;
using NullWave.StoreSign;
using Xunit;

namespace NullWave.Tests;

/// <summary>verify-index is what the plugin index repository's CI runs; it must accept what the app accepts and refuse what it refuses.</summary>
public sealed class StoreVerifyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-verify-" + Guid.NewGuid().ToString("N"));
    private readonly (string Private, string Public) _key = StoreSignature.GenerateKeyPair(); // throwaway

    public StoreVerifyTests() => Directory.CreateDirectory(_root);
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private int Verify(string json, string[] options, bool sign, out string error)
    {
        var path = Path.Combine(_root, "plugins.json");
        File.WriteAllText(path, json);
        if (sign) File.WriteAllText(path + ".sig", StoreSignature.Sign(File.ReadAllBytes(path), _key.Private));
        else if (File.Exists(path + ".sig")) File.Delete(path + ".sig");
        var err = new StringWriter();
        var code = StoreSignTool.Run(["verify-index", path, "--public-key", _key.Public, .. options], null, new StringWriter(), err);
        error = err.ToString();
        return code;
    }

    private string Entry(string id = "my-radio", string kinds = "\"Radio\"", bool signed = true)
    {
        var hash = SHA256.HashData(new byte[] { 1, 2, 3 });
        var sig = signed ? StoreSignature.Sign(hash, _key.Private) : "TBD";
        return $$"""
            {"id":"{{id}}","name":"N","author":"A","version":"1.0.0","description":"D","kinds":[{{kinds}}],"allowedDomains":["example.com"],
             "downloadUrl":"https://github.com/ZenQuantDev/NullWave-plugins/releases/download/x/x.zip",
             "sha256":"{{Convert.ToHexString(hash)}}","signature":"{{sig}}"}
            """;
    }

    private static string Index(params string[] entries) => "{\"formatVersion\":1,\"serial\":1,\"plugins\":[" + string.Join(",", entries) + "]}";

    [Fact]
    public void Empty_signed_index_passes() => Assert.Equal(0, Verify(Index(), [], true, out _));

    [Fact]
    public void Signed_entry_passes() => Assert.Equal(0, Verify(Index(Entry()), [], true, out _));

    [Fact]
    public void Missing_or_wrong_index_signature_fails_unless_pending_allowed()
    {
        Assert.Equal(1, Verify(Index(), [], false, out var error));
        Assert.Contains("missing", error);
        Assert.Equal(0, Verify(Index(), ["--allow-pending"], false, out _));

        var path = Path.Combine(_root, "plugins.json");
        Verify(Index(), [], true, out _);
        File.WriteAllText(path, Index(Entry()));   // edited after signing
        var err = new StringWriter();
        Assert.Equal(1, StoreSignTool.Run(["verify-index", path, "--public-key", _key.Public], null, new StringWriter(), err));
        Assert.Contains("does not match", err.ToString());
    }

    [Fact]
    public void Entry_signed_by_another_key_fails()
    {
        var hash = SHA256.HashData(new byte[] { 1, 2, 3 });
        var forged = Entry().Replace(StoreSignature.Sign(hash, _key.Private), StoreSignature.Sign(hash, StoreSignature.GenerateKeyPair().PrivateKey));
        Assert.Equal(1, Verify(Index(forged), [], true, out var error));
        Assert.Contains("package signature", error);
    }

    [Fact]
    public void Pending_entry_needs_allow_pending()
    {
        Assert.Equal(1, Verify(Index(Entry(signed: false)), [], true, out var error));
        Assert.Contains("not signed", error);
        Assert.Equal(0, Verify(Index(Entry(signed: false)), ["--allow-pending"], true, out _));
    }

    [Theory]
    [InlineData("Bad_Id")]
    [InlineData("-lead")]
    [InlineData("trail.")]
    public void Invalid_ids_fail(string id) => Assert.Equal(1, Verify(Index(Entry(id)), [], true, out _));

    [Fact]
    public void A_kind_without_its_own_process_is_refused() =>
        Assert.Equal(1, Verify(Index(Entry(kinds: "\"Download\"")), [], true, out _));

    [Theory]
    [InlineData("")]
    [InlineData("\"allowedDomains\":\"example.com\",")]
    [InlineData("\"allowedDomains\":[\"\"],")]
    public void The_websites_of_a_plugin_must_be_listed(string replacement)
    {
        var entry = Entry(signed: false).Replace("\"allowedDomains\":[\"example.com\"],", replacement);
        Assert.Equal(1, Verify(Index(entry), ["--allow-pending"], true, out var error));
        Assert.Contains("allowedDomains", error);
    }

    [Fact]
    public void Duplicate_id_and_version_fails() => Assert.Equal(1, Verify(Index(Entry(), Entry()), [], true, out _));

    [Fact]
    public void Id_pattern_matches_the_one_in_the_app()
    {
        var field = typeof(PluginStore).GetField("ValidId", BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.Equal(((Regex)field.GetValue(null)!).ToString(), StoreVerify.ValidId.ToString());
    }

    [Fact]
    public void Limits_match_the_app()
    {
        Assert.Equal(PluginStore.MaxIndexBytes, StoreVerify.MaxIndexBytes);
        Assert.Equal(PluginStore.MaxPackageBytes, StoreVerify.MaxPackageBytes);
        Assert.Equal(PluginStoreClient.PackagePrefix, StoreVerify.PackagePrefix);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("\"1\"")]
    public void Bad_serial_fails_even_while_pending(string serial) =>
        Assert.Equal(1, Verify(Index().Replace("\"serial\":1", "\"serial\":" + serial), ["--allow-pending"], true, out _));

    [Fact]
    public void Signed_list_needs_a_serial()
    {
        var without = Index().Replace("\"serial\":1,", "");
        Assert.Equal(1, Verify(without, [], true, out var error));
        Assert.Contains("serial", error);
        Assert.Equal(0, Verify(without, ["--allow-pending"], false, out _));
    }

    [Fact]
    public void Package_outside_the_plugin_repository_fails()
    {
        Assert.Equal(1, Verify(Index(Entry().Replace("ZenQuantDev", "someone-else")), [], true, out var error));
        Assert.Contains("downloadUrl", error);
    }
}
