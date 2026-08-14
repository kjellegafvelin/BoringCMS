using System.Text;
using YamlDotNet.Serialization;

namespace GeekProject.BoringCms.Tools;

public sealed class FrontMatterParser : IFrontMatterParser
{
    private readonly IDeserializer deserializer = new DeserializerBuilder().Build();

    public MarkdownDocument Parse(string source)
    {
        source = source.TrimStart('\uFEFF');
        if (!source.StartsWith("---", StringComparison.Ordinal))
        {
            return new MarkdownDocument(new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase), source);
        }

        using var reader = new StringReader(source);
        reader.ReadLine();
        var yaml = new StringBuilder();
        string? line;
        while ((line = reader.ReadLine()) is not null && line.Trim() != "---")
        {
            yaml.AppendLine(line);
        }

        if (line is null)
        {
            throw new InvalidDataException("Front matter starts with '---' but has no closing '---'.");
        }

        var body = reader.ReadToEnd().TrimStart();
        var values = deserializer.Deserialize<Dictionary<string, object?>>(yaml.ToString())
                     ?? new Dictionary<string, object?>();
        return new MarkdownDocument(new Dictionary<string, object?>(values, StringComparer.OrdinalIgnoreCase), body);
    }
}
