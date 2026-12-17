using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace NullWave.Services;

/// <summary>
/// A library backup and its settings in one password-protected file: PBKDF2-SHA256 makes the key, AES-256-GCM
/// encrypts and also rejects any change to the file. A forgotten password cannot be recovered.
/// Layout: magic, salt (16), nonce (12), tag (16), encrypted zip.
/// </summary>
// shortcut: held in memory whole, fine for tens of megabytes; chunk it if libraries with covers pass 1 GB.
public static class EncryptedBackup
{
    public const string Extension = ".nwbackup";
    public const int MinPasswordLength = 8;
    private const int Iterations = 600_000; // OWASP's figure for PBKDF2-SHA256
    private const int SaltSize = 16, NonceSize = 12, TagSize = 16;
    private static ReadOnlySpan<byte> Magic => "NWBK1"u8;

    /// <summary>Encrypts <paramref name="databaseFile"/> and the settings zip beside it, if any.</summary>
    public static void Create(string databaseFile, string targetPath, string password)
    {
        using var plain = new MemoryStream();
        using (var zip = new ZipArchive(plain, ZipArchiveMode.Create, leaveOpen: true))
        {
            zip.CreateEntryFromFile(databaseFile, "library.db");
            var settings = SettingsSnapshot.PathFor(databaseFile);
            if (File.Exists(settings)) zip.CreateEntryFromFile(settings, "library.settings.zip");
        }
        var data = plain.ToArray();

        var file = new byte[Magic.Length + SaltSize + NonceSize + TagSize + data.Length];
        Magic.CopyTo(file);
        var salt = file.AsSpan(Magic.Length, SaltSize);
        var nonce = file.AsSpan(Magic.Length + SaltSize, NonceSize);
        var tag = file.AsSpan(Magic.Length + SaltSize + NonceSize, TagSize);
        RandomNumberGenerator.Fill(salt);
        RandomNumberGenerator.Fill(nonce);
        using (var aes = new AesGcm(Key(password, salt), TagSize))
            aes.Encrypt(nonce, data, file.AsSpan(file.Length - data.Length), tag);

        // Written aside and swapped in, so a failure keeps an earlier backup of the same name.
        var temp = targetPath + ".tmp";
        try
        {
            File.WriteAllBytes(temp, file);
            File.Move(temp, targetPath, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    /// <summary>
    /// Unpacks into <paramref name="folder"/> and returns the database there, or null for a wrong password or a
    /// damaged file (the two cannot be told apart).
    /// </summary>
    public static string? Open(string backupFile, string password, string folder)
    {
        var file = File.ReadAllBytes(backupFile);
        var header = Magic.Length + SaltSize + NonceSize + TagSize;
        if (file.Length < header || !file.AsSpan(0, Magic.Length).SequenceEqual(Magic)) return null;

        var data = new byte[file.Length - header];
        try
        {
            using var aes = new AesGcm(Key(password, file.AsSpan(Magic.Length, SaltSize)), TagSize);
            aes.Decrypt(file.AsSpan(Magic.Length + SaltSize, NonceSize), file.AsSpan(header),
                file.AsSpan(Magic.Length + SaltSize + NonceSize, TagSize), data);
        }
        catch (AuthenticationTagMismatchException) { return null; }

        Directory.CreateDirectory(folder);
        using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
        // Only these two names, whatever else a zip might hold.
        foreach (var name in new[] { "library.db", "library.settings.zip" })
            zip.GetEntry(name)?.ExtractToFile(Path.Combine(folder, name), overwrite: true);
        var database = Path.Combine(folder, "library.db");
        return File.Exists(database) ? database : null;
    }

    private static byte[] Key(string password, ReadOnlySpan<byte> salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
}
