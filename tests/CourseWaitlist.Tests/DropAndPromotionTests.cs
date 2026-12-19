using CourseWaitlist.Core;

namespace CourseWaitlist.Tests;

public class DropAndPromotionTests
{
    [Fact]
    public async Task Drop_EnrolledLearnerWithEmptyWaitlist_OpensSeat()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b");
        await fixture.EnrollAllAsync("a");

        var drop = await fixture.Service.DropAsync("a");
        var enroll = await fixture.Service.EnrollAsync("b");

        Assert.Equal(DropOutcome.Dropped, drop.Outcome);
        Assert.Null(drop.PromotedLearnerId);
        Assert.Equal(EnrollmentOutcome.Enrolled, enroll.Outcome);
    }

    [Fact]
    public async Task Drop_PromotesEarliestWaitlistedLearner()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "c");
        await fixture.EnrollAllAsync("a", "b", "c");

        var result = await fixture.Service.DropAsync("a");

        Assert.Equal("b", result.PromotedLearnerId);
        var snapshot = await fixture.Service.GetSnapshotAsync();
        Assert.Equal(["b"], snapshot.EnrolledLearnerIds);
        Assert.Equal(["c"], snapshot.WaitlistedLearnerIds);
        await fixture.AssertInvariantsAsync();
    }

    [Fact]
    public async Task ConsecutiveDrops_PromoteInFifoOrder()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "c", "d");
        await fixture.EnrollAllAsync("a", "b", "c", "d");

        var first = await fixture.Service.DropAsync("a");
        var second = await fixture.Service.DropAsync("b");
        var third = await fixture.Service.DropAsync("c");

        Assert.Equal("b", first.PromotedLearnerId);
        Assert.Equal("c", second.PromotedLearnerId);
        Assert.Equal("d", third.PromotedLearnerId);
    }

    [Fact]
    public async Task Drop_IneligibleLearnerAtFront_IsSkippedAndRetainedInPlace()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "c");
        await fixture.EnrollAllAsync("a", "b", "c");
        fixture.Learners.AddOrUpdate(new Learner("b")); // front of the queue becomes ineligible

        var result = await fixture.Service.DropAsync("a");

        var snapshot = await fixture.Service.GetSnapshotAsync();
        Assert.Equal("c", result.PromotedLearnerId);
        Assert.Equal(["c"], snapshot.EnrolledLearnerIds);
        Assert.Equal(["b"], snapshot.WaitlistedLearnerIds);
    }

    [Fact]
    public async Task Drop_SkipPolicyIsAppliedConsistentlyAcrossDrops()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "c", "d");
        await fixture.EnrollAllAsync("a", "b", "c", "d");
        fixture.Learners.AddOrUpdate(new Learner("b"));

        var firstDrop = await fixture.Service.DropAsync("a");
        var secondDrop = await fixture.Service.DropAsync("c");

        Assert.Equal("c", firstDrop.PromotedLearnerId);
        Assert.Equal("d", secondDrop.PromotedLearnerId);
        Assert.Equal(["b"], (await fixture.Service.GetSnapshotAsync()).WaitlistedLearnerIds);
    }

    [Fact]
    public async Task Drop_RetainedLearnerWhoBecomesEligible_KeepsEarlierPlaceInQueue()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "c");
        await fixture.EnrollAllAsync("a", "b", "c");
        fixture.Learners.AddOrUpdate(new Learner("b"));
        await fixture.Service.DropAsync("a"); // c promoted, b retained
        await fixture.EnrollAllAsync("a");    // a re-joins behind b
        fixture.Learners.AddOrUpdate(new Learner("b", [RegistrationFixture.Prerequisite]));

        var result = await fixture.Service.DropAsync("c");

        Assert.Equal("b", result.PromotedLearnerId);
    }

    [Fact]
    public async Task Drop_AllWaitlistedLearnersIneligible_DropSucceedsAndSeatStaysOpen()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b");
        await fixture.EnrollAllAsync("a", "b");
        fixture.Learners.AddOrUpdate(new Learner("b"));

        var result = await fixture.Service.DropAsync("a");

        var snapshot = await fixture.Service.GetSnapshotAsync();
        Assert.Equal(DropOutcome.Dropped, result.Outcome);
        Assert.Null(result.PromotedLearnerId);
        Assert.Empty(snapshot.EnrolledLearnerIds);
        Assert.Equal(["b"], snapshot.WaitlistedLearnerIds);
    }

    [Fact]
    public async Task Drop_OpenSeatWithOnlyIneligibleWaiters_CanBeTakenByLaterEligibleLearner()
    {
        // Documents a known limitation: promotion only runs on a drop, so a later enrollee may take the open seat.
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "late");
        await fixture.EnrollAllAsync("a", "b");
        fixture.Learners.AddOrUpdate(new Learner("b"));
        await fixture.Service.DropAsync("a");

        var result = await fixture.Service.EnrollAsync("late");

        Assert.Equal(EnrollmentOutcome.Enrolled, result.Outcome);
    }

    [Fact]
    public async Task Drop_Twice_SecondDropIsRejectedAndPromotesNobodyElse()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "c");
        await fixture.EnrollAllAsync("a", "b", "c");
        await fixture.Service.DropAsync("a");

        var second = await fixture.Service.DropAsync("a");

        var snapshot = await fixture.Service.GetSnapshotAsync();
        Assert.Equal(DropOutcome.NotEnrolled, second.Outcome);
        Assert.Null(second.PromotedLearnerId);
        Assert.Equal(["b"], snapshot.EnrolledLearnerIds);
        Assert.Equal(["c"], snapshot.WaitlistedLearnerIds);
    }

    [Fact]
    public async Task Drop_LearnerNeverEnrolled_ReturnsNotEnrolledAndChangesNothing()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b");
        await fixture.EnrollAllAsync("a");

        var result = await fixture.Service.DropAsync("ghost");

        Assert.Equal(DropOutcome.NotEnrolled, result.Outcome);
        Assert.Equal(["a"], (await fixture.Service.GetSnapshotAsync()).EnrolledLearnerIds);
    }

    [Fact]
    public async Task Drop_WaitlistedLearner_IsNotTreatedAsEnrolledAndStaysWaitlisted()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b");
        await fixture.EnrollAllAsync("a", "b");

        var result = await fixture.Service.DropAsync("b");

        var snapshot = await fixture.Service.GetSnapshotAsync();
        Assert.Equal(DropOutcome.NotEnrolled, result.Outcome);
        Assert.Equal(["a"], snapshot.EnrolledLearnerIds);
        Assert.Equal(["b"], snapshot.WaitlistedLearnerIds);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Drop_BlankLearnerId_ReturnsInvalidRequest(string? learnerId)
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a");
        await fixture.EnrollAllAsync("a");

        var result = await fixture.Service.DropAsync(learnerId);

        Assert.Equal(DropOutcome.InvalidRequest, result.Outcome);
        Assert.Equal(["a"], (await fixture.Service.GetSnapshotAsync()).EnrolledLearnerIds);
    }

    [Fact]
    public async Task Drop_WhenWaitlistLookupFails_LeavesEnrollmentAndWaitlistUnchanged()
    {
        var offering = new CourseOffering("CS201", 1);
        var learners = new FlakyLearnerDirectory();
        learners.Inner.AddOrUpdate(new Learner("a"));
        learners.Inner.AddOrUpdate(new Learner("b"));
        var service = new RegistrationService(offering, learners);
        await service.EnrollAsync("a");
        await service.EnrollAsync("b");
        learners.FailLookups = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DropAsync("a"));

        var snapshot = await service.GetSnapshotAsync();
        Assert.Equal(["a"], snapshot.EnrolledLearnerIds);
        Assert.Equal(["b"], snapshot.WaitlistedLearnerIds);
    }

    private sealed class FlakyLearnerDirectory : ILearnerDirectory
    {
        public InMemoryLearnerDirectory Inner { get; } = new();

        public bool FailLookups { get; set; }

        public Task<Learner?> FindAsync(string learnerId, CancellationToken cancellationToken = default)
        {
            return FailLookups
                ? throw new InvalidOperationException("Directory unavailable.")
                : Inner.FindAsync(learnerId, cancellationToken);
        }
    }
}
