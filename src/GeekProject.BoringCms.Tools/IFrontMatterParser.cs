namespace GeekProject.BoringCms.Tools;

public interface IFrontMatterParser
{
    MarkdownDocument Parse(string source);
}
