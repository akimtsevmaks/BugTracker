namespace Tracker.Data.Models;

internal static class WebAddress
{
    public static bool IsValid(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var address) &&
        (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps);
}