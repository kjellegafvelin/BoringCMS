namespace GeekProject.BoringCms.Tools;

public sealed record MarkdownDocument(IReadOnlyDictionary<string, object?> FrontMatter, string Body);
