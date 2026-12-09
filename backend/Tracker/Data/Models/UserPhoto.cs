using System.Linq.Expressions;

namespace Tracker.Data.Models;

public sealed class UserPhoto
{
    public const int MaximumBytes = 3 * 1024 * 1024;
    public Guid UserId { get; private set; }
    public byte[] Bytes { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;

    private UserPhoto() { }

    internal static Expression<Func<User, bool>> VisibleTo(Guid viewerId, bool isAdmin) =>
        user => user.Photo != null && (isAdmin || user.Id == viewerId ||
            user.Memberships.Any(m => m.IsActive && !m.Project.IsArchived &&
                m.Project.Memberships.Any(viewer => viewer.UserId == viewerId && viewer.IsActive)));

    public static UserPhoto? FromBytes(byte[] bytes)
    {
        if (bytes.Length is 0 or > MaximumBytes) return null;

        ReadOnlySpan<byte> data = bytes;
        ReadOnlySpan<byte> pngHeader = [137, 80, 78, 71, 13, 10, 26, 10];
        if (data.StartsWith(pngHeader))
            return new UserPhoto { ContentType = "image/png", Bytes = bytes };

        ReadOnlySpan<byte> jpegHeader = [255, 216, 255];
        if (data.StartsWith(jpegHeader))
            return new UserPhoto { ContentType = "image/jpeg", Bytes = bytes };

        return null;
    }

    internal void ReplaceWith(UserPhoto photo)
    {
        Bytes = photo.Bytes;
        ContentType = photo.ContentType;
    }
}