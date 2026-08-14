using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GeekProject.BoringCms.Tools;

public sealed class SlugGenerator : ISlugGenerator
{
    public string Generate(string value)
    {
        value = value.Replace("c#", "csharp", StringComparison.OrdinalIgnoreCase)
            .Replace("c++", "cplusplus", StringComparison.OrdinalIgnoreCase);
        value = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var character in value)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : '-');
        }

        return Regex.Replace(builder.ToString(), "-+", "-").Trim('-');
    }
}
