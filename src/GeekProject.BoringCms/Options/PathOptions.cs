namespace GeekProject.BoringCms.Options;

public static class PathOptions
{
    public static string NormalizeRoute(string value)
    {
        var normalized = "/" + value.Trim('/');
        return normalized == "/" ? normalized : normalized.TrimEnd('/');
    }

    public static string NormalizeRelative(string value) => value.Trim('/');
}
