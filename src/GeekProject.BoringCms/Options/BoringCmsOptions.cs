namespace GeekProject.BoringCms.Options;

public sealed class BoringCmsOptions
{
    public string DatabasePath { get; set; } = "site.db";
    public string WwwrootPath { get; set; } = "wwwroot";
    public bool IncludeDrafts { get; set; }
}
