using CourseWaitlist.Core;

namespace CourseWaitlist.Tests;

public class EnrollmentTests
{
    [Fact]
    public async Task Enroll_WithSeatAvailable_EnrollsLearner()
    {
        // Arrange
        var fixture = new RegistrationFixture(capacity: 2);
        fixture.AddEligible("asha");

        // Act
        var result = await fixture.Service.EnrollAsync("asha");

        // Assert
        Assert.Equal(EnrollmentOutcome.Enrolled, result.Outcome);
        Assert.True(result.Succeeded);
        Assert.Equal(["asha"], (await fixture.Service.GetSnapshotAsync()).EnrolledLearnerIds);
    }

    [Fact]
    public async Task Enroll_OfferingWithoutPrerequisites_EnrollsAnyKnownLearner()
    {
        var offering = new CourseOffering("CS101", 1);
        var learners = new InMemoryLearnerDirectory();
        learners.AddOrUpdate(new Learner("asha"));
        var service = new RegistrationService(offering, learners);

        var result = await service.EnrollAsync("asha");

        Assert.Equal(EnrollmentOutcome.Enrolled, result.Outcome);
    }

    [Fact]
    public async Task Enroll_FillsExactCapacity_ThenNextLearnerIsWaitlisted()
    {
        var fixture = new RegistrationFixture(capacity: 2);
        fixture.AddEligible("a", "b", "c");

        var first = await fixture.Service.EnrollAsync("a");
        var second = await fixture.Service.EnrollAsync("b");
        var third = await fixture.Service.EnrollAsync("c");

        Assert.Equal(EnrollmentOutcome.Enrolled, first.Outcome);
        Assert.Equal(EnrollmentOutcome.Enrolled, second.Outcome);
        Assert.Equal(EnrollmentOutcome.Waitlisted, third.Outcome);
        await fixture.AssertInvariantsAsync();
    }

    [Fact]
    public async Task Enroll_WhenFull_AssignsWaitlistPositionsInJoinOrder()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "c");
        await fixture.EnrollAllAsync("a");

        var b = await fixture.Service.EnrollAsync("b");
        var c = await fixture.Service.EnrollAsync("c");

        Assert.Equal(1, b.WaitlistPosition);
        Assert.Equal(2, c.WaitlistPosition);
        Assert.Equal(["b", "c"], (await fixture.Service.GetSnapshotAsync()).WaitlistedLearnerIds);
    }

    [Fact]
    public async Task Enroll_Twice_ReturnsAlreadyEnrolledAndCreatesNoDuplicate()
    {
        var fixture = new RegistrationFixture(capacity: 2);
        fixture.AddEligible("asha");
        await fixture.EnrollAllAsync("asha");

        var result = await fixture.Service.EnrollAsync("asha");

        Assert.Equal(EnrollmentOutcome.AlreadyEnrolled, result.Outcome);
        Assert.False(result.Succeeded);
        Assert.Equal(["asha"], (await fixture.Service.GetSnapshotAsync()).EnrolledLearnerIds);
    }

    [Fact]
    public async Task Enroll_WhileAlreadyWaitlisted_ReturnsExistingPositionAndCreatesNoDuplicate()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "c");
        await fixture.EnrollAllAsync("a", "b", "c");

        var result = await fixture.Service.EnrollAsync("b");

        Assert.Equal(EnrollmentOutcome.AlreadyWaitlisted, result.Outcome);
        Assert.Equal(1, result.WaitlistPosition);
        Assert.Equal(["b", "c"], (await fixture.Service.GetSnapshotAsync()).WaitlistedLearnerIds);
    }

    [Fact]
    public async Task Enroll_IneligibleLearnerWithSeatAvailable_IsRejected()
    {
        var fixture = new RegistrationFixture(capacity: 2);
        fixture.AddIneligible("ben");

        var result = await fixture.Service.EnrollAsync("ben");

        Assert.Equal(EnrollmentOutcome.NotEligible, result.Outcome);
        var snapshot = await fixture.Service.GetSnapshotAsync();
        Assert.Empty(snapshot.EnrolledLearnerIds);
        Assert.Empty(snapshot.WaitlistedLearnerIds);
    }

    [Fact]
    public async Task Enroll_IneligibleLearnerWhenFull_IsRejectedAndNotWaitlisted()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a");
        fixture.AddIneligible("ben");
        await fixture.EnrollAllAsync("a");

        var result = await fixture.Service.EnrollAsync("ben");

        Assert.Equal(EnrollmentOutcome.NotEligible, result.Outcome);
        Assert.Empty((await fixture.Service.GetSnapshotAsync()).WaitlistedLearnerIds);
    }

    [Fact]
    public async Task Enroll_LearnerMissingOnePrerequisite_IsRejected()
    {
        var offering = new CourseOffering("CS301", 1, ["CS101", "CS201"]);
        var learners = new InMemoryLearnerDirectory();
        learners.AddOrUpdate(new Learner("asha", ["CS101"]));
        var service = new RegistrationService(offering, learners);

        var result = await service.EnrollAsync("asha");

        Assert.Equal(EnrollmentOutcome.NotEligible, result.Outcome);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Enroll_BlankLearnerId_ReturnsInvalidRequest(string? learnerId)
    {
        var fixture = new RegistrationFixture(capacity: 1);

        var result = await fixture.Service.EnrollAsync(learnerId);

        Assert.Equal(EnrollmentOutcome.InvalidRequest, result.Outcome);
        await fixture.AssertInvariantsAsync();
    }

    [Fact]
    public async Task Enroll_UnknownLearner_ReturnsUnknownLearnerAndChangesNothing()
    {
        var fixture = new RegistrationFixture(capacity: 1);

        var result = await fixture.Service.EnrollAsync("ghost");

        Assert.Equal(EnrollmentOutcome.UnknownLearner, result.Outcome);
        var snapshot = await fixture.Service.GetSnapshotAsync();
        Assert.Empty(snapshot.EnrolledLearnerIds);
        Assert.Empty(snapshot.WaitlistedLearnerIds);
    }
}
