using System.Text;
using YamlDotNet.Core;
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
            throw new CmsCompilationException("BCG002", "Front matter starts with '---' but has no closing '---'.", line: 1, column: 1);
        }

        var body = reader.ReadToEnd().TrimStart();
        using var yamlReader = new StringReader(yaml.ToString());
        var scanner = new Scanner(yamlReader);
        try
        {
            var values = deserializer.Deserialize<Dictionary<string, object?>>(new Parser(scanner))
                         ?? new Dictionary<string, object?>();
            var fields = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in values)
            {
                if (!fields.TryAdd(field.Key, field.Value))
                {
                    throw new CmsCompilationException("BCG002", $"Duplicate front matter field '{field.Key}'.");
                }
            }

            return new MarkdownDocument(fields, body);
        }
        catch (YamlException exception)
        {
            var mark = exception is SyntaxErrorException
                ? exception.Start == Mark.Empty && exception.End == Mark.Empty ? scanner.CurrentPosition : exception.End
                : exception.Start;
            var hasLocation = exception is SyntaxErrorException || exception.Start != Mark.Empty || exception.End != Mark.Empty;
            throw new CmsCompilationException("BCG001", $"Invalid YAML front matter: {exception.Message}", exception,
                line: hasLocation ? mark.Line + 1 : null,
                column: hasLocation ? mark.Column : null);
        }
    }
}
