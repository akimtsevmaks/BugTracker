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
        
        return bytes switch
        {
            [137, 80, 78, 71, 13, 10, 26, 10, ..] =>
                new UserPhoto { ContentType = "image/png", Bytes = bytes },
            
            [255, 216, 255, ..] =>
                new UserPhoto { ContentType = "image/jpeg", Bytes = bytes },
            
            _ => null
        };
    }
}