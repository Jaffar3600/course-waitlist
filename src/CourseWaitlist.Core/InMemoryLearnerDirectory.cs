using System.Collections.Concurrent;

namespace CourseWaitlist.Core;

public sealed class InMemoryLearnerDirectory : ILearnerDirectory
{
    private readonly ConcurrentDictionary<string, Learner> _learners = new(StringComparer.Ordinal);

    /// <summary>Adds a learner or replaces the existing record with the same id.</summary>
    public void AddOrUpdate(Learner learner)
    {
        ArgumentNullException.ThrowIfNull(learner);
        _learners[learner.Id] = learner;
    }

    public Task<Learner?> FindAsync(string learnerId, CancellationToken cancellationToken = default)
    {
        _learners.TryGetValue(learnerId, out var learner);
        return Task.FromResult(learner);
    }
}
