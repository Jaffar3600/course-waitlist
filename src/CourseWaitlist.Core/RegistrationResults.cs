namespace CourseWaitlist.Core;

public enum EnrollmentOutcome
{
    Enrolled,
    Waitlisted,
    AlreadyEnrolled,
    AlreadyWaitlisted,
    NotEligible,
    UnknownLearner,
    InvalidRequest,
}

public enum DropOutcome
{
    Dropped,
    NotEnrolled,
    InvalidRequest,
}

/// <param name="WaitlistPosition">1-based waitlist position; set for Waitlisted and AlreadyWaitlisted.</param>
public sealed record EnrollmentResult(EnrollmentOutcome Outcome, string Message, int? WaitlistPosition = null)
{
    /// <summary>True when the learner ended up with a seat or a new waitlist place.</summary>
    public bool Succeeded => Outcome is EnrollmentOutcome.Enrolled or EnrollmentOutcome.Waitlisted;
}

/// <param name="PromotedLearnerId">The learner promoted into the freed seat, or null if nobody was eligible.</param>
public sealed record DropResult(DropOutcome Outcome, string Message, string? PromotedLearnerId = null)
{
    public bool Succeeded => Outcome is DropOutcome.Dropped;
}

/// <summary>Point-in-time copy of the offering state.</summary>
public sealed record OfferingSnapshot(
    string Code,
    int Capacity,
    IReadOnlyList<string> EnrolledLearnerIds,
    IReadOnlyList<string> WaitlistedLearnerIds);
