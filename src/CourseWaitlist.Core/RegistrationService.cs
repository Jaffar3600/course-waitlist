namespace CourseWaitlist.Core;

/// <summary>
/// Enrollment, drop and FIFO waitlist promotion for a single offering.
/// Every operation runs under one lock, so check-then-act steps are atomic.
/// </summary>
public sealed class RegistrationService
{
    private readonly CourseOffering _offering;
    private readonly ILearnerDirectory _learners;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public RegistrationService(CourseOffering offering, ILearnerDirectory learners)
    {
        _offering = offering ?? throw new ArgumentNullException(nameof(offering));
        _learners = learners ?? throw new ArgumentNullException(nameof(learners));
    }

    public async Task<EnrollmentResult> EnrollAsync(string? learnerId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(learnerId))
        {
            return new EnrollmentResult(EnrollmentOutcome.InvalidRequest, "A learner id is required.");
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_offering.IsEnrolled(learnerId))
            {
                return new EnrollmentResult(EnrollmentOutcome.AlreadyEnrolled, $"Learner '{learnerId}' is already enrolled.");
            }

            if (_offering.WaitlistPositionOf(learnerId) is { } existingPosition)
            {
                return new EnrollmentResult(
                    EnrollmentOutcome.AlreadyWaitlisted,
                    $"Learner '{learnerId}' is already on the waitlist at position {existingPosition}.",
                    existingPosition);
            }

            var learner = await _learners.FindAsync(learnerId, cancellationToken);
            if (learner is null)
            {
                return new EnrollmentResult(EnrollmentOutcome.UnknownLearner, $"Learner '{learnerId}' does not exist.");
            }

            if (!_offering.IsSatisfiedBy(learner))
            {
                return new EnrollmentResult(
                    EnrollmentOutcome.NotEligible,
                    $"Learner '{learnerId}' has not completed the prerequisites for {_offering.Code}.");
            }

            if (!_offering.IsFull)
            {
                _offering.Enroll(learnerId);
                return new EnrollmentResult(EnrollmentOutcome.Enrolled, $"Learner '{learnerId}' is enrolled in {_offering.Code}.");
            }

            _offering.AddToWaitlist(learnerId);
            var position = _offering.WaitlistPositionOf(learnerId)!.Value;
            return new EnrollmentResult(
                EnrollmentOutcome.Waitlisted,
                $"{_offering.Code} is full. Learner '{learnerId}' is on the waitlist at position {position}.",
                position);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DropResult> DropAsync(string? learnerId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(learnerId))
        {
            return new DropResult(DropOutcome.InvalidRequest, "A learner id is required.");
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_offering.IsEnrolled(learnerId))
            {
                return new DropResult(DropOutcome.NotEnrolled, $"Learner '{learnerId}' is not enrolled, so nothing was dropped.");
            }

            // Resolve the promotion candidate before mutating, so a lookup failure cannot leave a freed seat unfilled.
            var promotedLearnerId = await FindFirstEligibleWaitlistedLearnerAsync(cancellationToken);

            _offering.Drop(learnerId);
            if (promotedLearnerId is not null)
            {
                _offering.Promote(promotedLearnerId);
                return new DropResult(
                    DropOutcome.Dropped,
                    $"Learner '{learnerId}' dropped. Learner '{promotedLearnerId}' was promoted from the waitlist.",
                    promotedLearnerId);
            }

            return new DropResult(DropOutcome.Dropped, $"Learner '{learnerId}' dropped. No eligible waitlisted learner was available; the seat is open.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<OfferingSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return new OfferingSnapshot(
                _offering.Code,
                _offering.Capacity,
                _offering.EnrolledLearnerIds,
                _offering.WaitlistedLearnerIds);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Walks the waitlist in join order and returns the first learner who is eligible now.
    /// Ineligible learners are skipped but stay on the waitlist in their original position.
    /// </summary>
    private async Task<string?> FindFirstEligibleWaitlistedLearnerAsync(CancellationToken cancellationToken)
    {
        foreach (var waitlistedId in _offering.WaitlistedLearnerIds)
        {
            var learner = await _learners.FindAsync(waitlistedId, cancellationToken);
            if (learner is not null && _offering.IsSatisfiedBy(learner))
            {
                return waitlistedId;
            }
        }

        return null;
    }
}
