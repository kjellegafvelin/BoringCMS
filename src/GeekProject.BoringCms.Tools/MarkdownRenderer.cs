using Markdig;

namespace GeekProject.BoringCms.Tools;

public sealed class MarkdownRenderer : IMarkdownRenderer
{
    private readonly MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    public string Render(string markdown) => Markdown.ToHtml(markdown, pipeline);
}
