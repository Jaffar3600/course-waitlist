namespace CourseWaitlist.Core;

/// <summary>A learner and the course codes they have completed.</summary>
public sealed class Learner
{
    private readonly HashSet<string> _completedCourseCodes;

    public Learner(string id, IEnumerable<string>? completedCourseCodes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        Id = id;
        _completedCourseCodes = new HashSet<string>(
            completedCourseCodes ?? [],
            StringComparer.OrdinalIgnoreCase);
    }

    public string Id { get; }

    public bool HasCompleted(string courseCode) => _completedCourseCodes.Contains(courseCode);
}
