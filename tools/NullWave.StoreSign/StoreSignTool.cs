using System;
using System.IO;
using System.Security.Cryptography;
using NullWave.Services.Plugins.Store;

namespace NullWave.StoreSign;

/// <summary>keygen, sign-package, sign-index. The private key comes from a file or NULLWAVE_STORE_KEY, never argv.</summary>
public static class StoreSignTool
{
    private const string Usage = """
        keygen --out <key-file outside any git repository>
        sign-package <plugin.zip> [--key-file <file>]     prints sha256 and signature for the index entry
        sign-index <plugins.json> [--key-file <file>]     writes <plugins.json>.sig
        verify-index <plugins.json> [--public-key <base64>] [--allow-pending] [--download]
                                                          checks the list, signatures and (with --download) package hashes, no private key needed
        Without --key-file the key is read from NULLWAVE_STORE_KEY.
        """;

    public static int Run(string[] args, string? envKey, TextWriter output, TextWriter error)
    {
        try
        {
            switch (args)
            {
                case ["keygen", "--out", var file]:
                    return KeyGen(file, output);
                case ["sign-package", var zip, .. var rest]:
                    var hash = SHA256.HashData(File.ReadAllBytes(zip));
                    var signature = StoreSignature.Sign(hash, Key(rest, envKey));
                    output.WriteLine($"\"sha256\": \"{Convert.ToHexString(hash).ToLowerInvariant()}\",");
                    output.WriteLine($"\"signature\": \"{signature}\"");
                    return 0;
                case ["sign-index", var index, .. var rest]:
                    File.WriteAllText(index + ".sig", StoreSignature.Sign(File.ReadAllBytes(index), Key(rest, envKey)));
                    output.WriteLine($"Wrote {index}.sig");
                    return 0;
                case ["verify-index", var verify, .. var verifyOptions]:
                    return StoreVerify.Run(verify, verifyOptions, output, error);
                default:
                    error.WriteLine(Usage);
                    return 2;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
        {
            error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static string Key(string[] rest, string? envKey) => rest switch
    {
        ["--key-file", var file] => File.ReadAllText(file).Trim(),
        [] when !string.IsNullOrWhiteSpace(envKey) => envKey.Trim(),
        [] => throw new InvalidOperationException("No key: use --key-file or set NULLWAVE_STORE_KEY."),
        // Not echoed: the unknown argument may be the key itself.
        _ => throw new InvalidOperationException("Unknown arguments. A key is never passed on the command line."),
    };

    private static int KeyGen(string file, TextWriter output)
    {
        var path = Path.GetFullPath(file);
        for (var dir = Path.GetDirectoryName(path); dir != null; dir = Path.GetDirectoryName(dir))
            if (Path.Exists(Path.Combine(dir, ".git")))
                throw new InvalidOperationException("Refusing to write a private key inside a git repository.");

        var (privateKey, publicKey) = StoreSignature.GenerateKeyPair();
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var writer = new StreamWriter(path, options))
            writer.Write(privateKey);
        output.WriteLine($"Private key written to {path}. Keep it secret and back it up.");
        output.WriteLine($"Public key (put it in StoreSignature.PublicKey): {publicKey}");
        return 0;
    }
}
