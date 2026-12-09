public sealed class CourseSettings
{
    public string Application { get; set; } = string.Empty;
    public int RetryCount { get; set; }
    public List<string> Features { get; set; } = new();
}
