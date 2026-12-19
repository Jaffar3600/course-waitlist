namespace CourseWaitlist.Core;

/// <summary>
/// One course offering: its capacity, enrolled learners and FIFO waitlist.
/// Enforces the capacity and uniqueness invariants. It performs no I/O and is not thread-safe;
/// <see cref="RegistrationService"/> serialises access to it.
/// </summary>
public sealed class CourseOffering
{
    private readonly List<string> _enrolled = [];
    private readonly List<string> _waitlist = [];
    private readonly HashSet<string> _prerequisites;

    public CourseOffering(string code, int capacity, IEnumerable<string>? prerequisiteCourseCodes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        Code = code;
        Capacity = capacity;
        _prerequisites = new HashSet<string>(
            prerequisiteCourseCodes ?? [],
            StringComparer.OrdinalIgnoreCase);
    }

    public string Code { get; }

    public int Capacity { get; }

    public bool IsFull => _enrolled.Count >= Capacity;

    public IReadOnlyList<string> EnrolledLearnerIds => _enrolled.ToArray();

    /// <summary>Waitlisted learners, earliest first.</summary>
    public IReadOnlyList<string> WaitlistedLearnerIds => _waitlist.ToArray();

    public bool IsEnrolled(string learnerId) => _enrolled.Contains(learnerId, StringComparer.Ordinal);

    public bool IsWaitlisted(string learnerId) => _waitlist.Contains(learnerId, StringComparer.Ordinal);

    /// <summary>1-based position on the waitlist, or null when the learner is not waitlisted.</summary>
    public int? WaitlistPositionOf(string learnerId)
    {
        var index = _waitlist.FindIndex(id => string.Equals(id, learnerId, StringComparison.Ordinal));
        return index < 0 ? null : index + 1;
    }

    /// <summary>Prerequisite rule: the learner must have completed every prerequisite course.</summary>
    public bool IsSatisfiedBy(Learner learner)
    {
        ArgumentNullException.ThrowIfNull(learner);
        return _prerequisites.All(learner.HasCompleted);
    }

    public void Enroll(string learnerId)
    {
        EnsureNotRegistered(learnerId);
        if (IsFull)
        {
            throw new InvalidOperationException("The offering is full.");
        }

        _enrolled.Add(learnerId);
    }

    public void AddToWaitlist(string learnerId)
    {
        EnsureNotRegistered(learnerId);
        if (!IsFull)
        {
            throw new InvalidOperationException("Seats are available; the learner must enroll instead of joining the waitlist.");
        }

        _waitlist.Add(learnerId);
    }

    public void Drop(string learnerId)
    {
        if (!_enrolled.Remove(learnerId))
        {
            throw new InvalidOperationException($"Learner '{learnerId}' is not enrolled.");
        }
    }

    /// <summary>Moves a waitlisted learner into a free seat.</summary>
    public void Promote(string learnerId)
    {
        if (IsFull)
        {
            throw new InvalidOperationException("No seat is available for promotion.");
        }

        if (!_waitlist.Remove(learnerId))
        {
            throw new InvalidOperationException($"Learner '{learnerId}' is not waitlisted.");
        }

        _enrolled.Add(learnerId);
    }

    private void EnsureNotRegistered(string learnerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(learnerId);
        if (IsEnrolled(learnerId) || IsWaitlisted(learnerId))
        {
            throw new InvalidOperationException($"Learner '{learnerId}' is already registered for this offering.");
        }
    }
}
