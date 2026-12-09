namespace Tracker.Data.Models;

public sealed class UserPhoto
{
    public const int MaximumBytes = 3 * 1024 * 1024;

    private UserPhoto() { }

    public Guid UserId { get; private set; }
    public byte[] Bytes { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;

    public static UserPhoto? FromBytes(byte[] bytes)
    {
        if (bytes.Length is 0 or > MaximumBytes) return null;

        ReadOnlySpan<byte> data = bytes;
        ReadOnlySpan<byte> pngHeader = [137, 80, 78, 71, 13, 10, 26, 10];
        ReadOnlySpan<byte> jpegHeader = [255, 216, 255];

        if (data.StartsWith(pngHeader))
            return new UserPhoto { ContentType = "image/png", Bytes = bytes };

        if (data.StartsWith(jpegHeader))
            return new UserPhoto { ContentType = "image/jpeg", Bytes = bytes };

        return null;
    }
}