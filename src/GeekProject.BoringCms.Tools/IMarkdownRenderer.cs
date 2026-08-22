namespace GeekProject.BoringCms.Tools;

public interface IMarkdownRenderer
{
    string Render(string markdown);

    string Render(string markdown, Func<string, string> resolveUrl) => Render(markdown);
}
