namespace GeekProject.BoringCms.Tools;

public sealed class CmsCompilationException(string code, string message, Exception? innerException = null,
    string? filePath = null, long? line = null, long? column = null) : Exception(message, innerException)
{
    public string Code { get; } = code;
    public string? FilePath { get; } = filePath;
    public long? Line { get; } = line;
    public long? Column { get; } = column;

    public CmsCompilationException WithFile(string filePath) => FilePath is not null ? this :
        new(Code, Message, this, Path.GetFullPath(filePath), Line, Column);
}