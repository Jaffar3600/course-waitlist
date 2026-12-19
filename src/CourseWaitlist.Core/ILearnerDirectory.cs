namespace CourseWaitlist.Core;

/// <summary>Looks up learner records. Kept behind an interface so tests can change learner data.</summary>
public interface ILearnerDirectory
{
    Task<Learner?> FindAsync(string learnerId, CancellationToken cancellationToken = default);
}
