using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Text;
using NullWave.Helpers;
using NullWave.Services.Metadata;
using Xunit;

namespace NullWave.Tests;

/// <summary>A picture of a few hundred bytes can claim a size that fills the memory when it is unpacked. The claim is checked first.</summary>
public class PictureLimitTests
{
    private static byte[] Chunk(string type, byte[] data)
    {
        byte[] body = [.. Encoding.ASCII.GetBytes(type), .. data];
        var crc = uint.MaxValue;
        foreach (var b in body)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
        }
        byte[] length = new byte[4], sum = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        BinaryPrimitives.WriteUInt32BigEndian(sum, ~crc);
        return [.. length, .. body, .. sum];
    }

    /// <summary>A PNG that says it is this big but holds almost nothing.</summary>
    private static byte[] Claims(int width, int height)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; header[9] = 2;
        return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Chunk("IHDR", header), .. Chunk("IDAT", [0x78, 0x9C, 0x63, 0, 0])];
    }

    [Fact]
    public void A_picture_that_claims_a_huge_size_is_never_unpacked()
    {
        var bomb = Claims(12000, 12000);
        using var unpacked = ImageLoad.Upright(bomb);
        Assert.Null(unpacked);
        Assert.False(ThumbnailDownloader.IsPicture(bomb));
    }

    [Fact]
    public void An_ordinary_size_and_a_large_phone_photo_pass()
    {
        Assert.True(ThumbnailDownloader.IsPicture(Claims(640, 640)));
        Assert.True(ThumbnailDownloader.IsPicture(Claims(12000, 9000)));
    }
}
