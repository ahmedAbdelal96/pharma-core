namespace PharmaCore.Api.Common.Authentication;

public static class SessionActivity
{
    public const string HeaderName = "X-PharmaCore-Activity";
    public const string UserInteraction = "user";
    public const string Background = "background";

    public static bool IsQualifying(HttpRequest request)
    {
        if (!request.Headers.TryGetValue(HeaderName, out var value))
        {
            return false;
        }

        return string.Equals(value.ToString(), UserInteraction, StringComparison.Ordinal);
    }
}
