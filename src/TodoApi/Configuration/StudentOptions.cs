namespace TodoApi.Configuration;

/// <summary>
/// Who runs this instance. Bound from the "Student" section; in Docker it comes from the
/// Student__Name / Student__Id environment variables, so personal data is not committed.
/// </summary>
public sealed class StudentOptions
{
    public const string SectionName = "Student";

    public string Name { get; set; } = "Unknown";

    public string Id { get; set; } = "Unknown";
}
