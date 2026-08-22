using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace GeekProject.BoringCms.Tools;

public sealed class MarkdownRenderer : IMarkdownRenderer
{
    private readonly MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    public string Render(string markdown) => Render(markdown, static url => url);

    public string Render(string markdown, Func<string, string> resolveUrl)
    {
        var document = Markdown.Parse(markdown, pipeline);
        foreach (var link in document.Descendants<LinkInline>())
        {
            if (link.Url is not null)
            {
                link.Url = resolveUrl(link.Url);
            }
        }

        return document.ToHtml(pipeline);
    }
}
