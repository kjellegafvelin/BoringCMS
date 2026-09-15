using System.Globalization;

namespace GeekProject.BoringCms.Tools;

public static class CmsDiagnosticFormatter
{
    public static string Format(CmsCompilationException exception)
    {
        var file = exception.FilePath;
        var hasFile = file is not null && !file.Any(char.IsControl);
        var origin = hasFile ? file! : "BoringCms";
        if (hasFile && exception.Line is > 0)
        {
            origin += "(" + exception.Line.Value.ToString(CultureInfo.InvariantCulture);
            if (exception.Column is > 0)
            {
                origin += "," + exception.Column.Value.ToString(CultureInfo.InvariantCulture);
            }

            origin += ")";
        }

        var message = !hasFile && file is not null ? $"{file}: {exception.Message}" : exception.Message;
        return $"{origin}: error {exception.Code}: {SingleLine(message)}";
    }

    private static string SingleLine(string value) => new(value.Select(character =>
        char.IsControl(character) || character is '\u2028' or '\u2029' ? ' ' : character).ToArray());
}