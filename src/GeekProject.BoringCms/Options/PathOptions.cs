namespace GeekProject.BoringCms.Options;

internal static class PathOptions
{
    public static string NormalizeRoute(string value)
    {
        var normalized = "/" + value.Trim('/');
        return normalized == "/" ? normalized : normalized.TrimEnd('/');
    }

    public static string NormalizeRelative(string value) => value.Trim('/');
}
