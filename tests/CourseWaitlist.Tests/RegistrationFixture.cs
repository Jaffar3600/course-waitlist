using CourseWaitlist.Core;

namespace CourseWaitlist.Tests;

/// <summary>Builds a service over an in-memory directory. The offering requires <see cref="Prerequisite"/>.</summary>
internal sealed class RegistrationFixture
{
    public const string Prerequisite = "CS101";

    public RegistrationFixture(int capacity)
    {
        Offering = new CourseOffering("CS201", capacity, [Prerequisite]);
        Learners = new InMemoryLearnerDirectory();
        Service = new RegistrationService(Offering, Learners);
    }

    public CourseOffering Offering { get; }

    public InMemoryLearnerDirectory Learners { get; }

    public RegistrationService Service { get; }

    public void AddEligible(params string[] ids)
    {
        foreach (var id in ids)
        {
            Learners.AddOrUpdate(new Learner(id, [Prerequisite]));
        }
    }

    public void AddIneligible(params string[] ids)
    {
        foreach (var id in ids)
        {
            Learners.AddOrUpdate(new Learner(id));
        }
    }

    public async Task EnrollAllAsync(params string[] ids)
    {
        foreach (var id in ids)
        {
            await Service.EnrollAsync(id);
        }
    }

    /// <summary>Checks the invariants that must hold after every operation.</summary>
    public async Task AssertInvariantsAsync()
    {
        var snapshot = await Service.GetSnapshotAsync();

        Assert.True(snapshot.EnrolledLearnerIds.Count <= snapshot.Capacity, "Enrolled count exceeds capacity.");
        Assert.Equal(snapshot.EnrolledLearnerIds.Count, snapshot.EnrolledLearnerIds.Distinct().Count());
        Assert.Equal(snapshot.WaitlistedLearnerIds.Count, snapshot.WaitlistedLearnerIds.Distinct().Count());
        Assert.Empty(snapshot.EnrolledLearnerIds.Intersect(snapshot.WaitlistedLearnerIds));
    }
}
