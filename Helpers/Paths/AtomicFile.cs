using System.IO;
using System.Text;

namespace NullWave.Helpers;

/// <summary>Writes a small file beside the old one and then puts it in its place, so a crash never leaves half a file.</summary>
public static class AtomicFile
{
    /// <param name="flush">Waits until the text is on the disk, or a power cut after the move can leave an empty file.
    /// False for files that are written very often or can be made again.</param>
    public static void Write(string path, string text, bool flush = true) => Write(path, Encoding.UTF8.GetBytes(text), flush);

    /// <inheritdoc cref="Write(string, string, bool)"/>
    public static void Write(string path, byte[] content, bool flush = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        try
        {
            using (var file = File.Create(temp))
            {
                file.Write(content);
                if (flush) file.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
        }
        catch { PathHelper.TryDelete(temp); throw; }
    }
}
