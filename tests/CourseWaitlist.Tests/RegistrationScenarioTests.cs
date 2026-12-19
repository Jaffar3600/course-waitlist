using CourseWaitlist.Core;

namespace CourseWaitlist.Tests;

/// <summary>Exercises the service and in-memory directory together, with no test doubles.</summary>
public class RegistrationScenarioTests
{
    [Fact]
    public async Task FullScenario_FillWaitlistDropAndPromote_EndsInExpectedState()
    {
        // Arrange
        var fixture = new RegistrationFixture(capacity: 2);
        fixture.AddEligible("asha", "chitra", "dev", "esha");
        fixture.AddIneligible("ben");

        // Act
        var enrollments = new[]
        {
            await fixture.Service.EnrollAsync("asha"),
            await fixture.Service.EnrollAsync("chitra"),
            await fixture.Service.EnrollAsync("ben"),
            await fixture.Service.EnrollAsync("dev"),
            await fixture.Service.EnrollAsync("esha"),
            await fixture.Service.EnrollAsync("dev"),
        };
        var firstDrop = await fixture.Service.DropAsync("asha");
        var repeatedDrop = await fixture.Service.DropAsync("asha");
        var secondDrop = await fixture.Service.DropAsync("chitra");

        // Assert
        Assert.Equal(
            [
                EnrollmentOutcome.Enrolled,
                EnrollmentOutcome.Enrolled,
                EnrollmentOutcome.NotEligible,
                EnrollmentOutcome.Waitlisted,
                EnrollmentOutcome.Waitlisted,
                EnrollmentOutcome.AlreadyWaitlisted,
            ],
            enrollments.Select(r => r.Outcome));
        Assert.Equal("dev", firstDrop.PromotedLearnerId);
        Assert.Equal(DropOutcome.NotEnrolled, repeatedDrop.Outcome);
        Assert.Equal("esha", secondDrop.PromotedLearnerId);

        var snapshot = await fixture.Service.GetSnapshotAsync();
        Assert.Equal(["dev", "esha"], snapshot.EnrolledLearnerIds);
        Assert.Empty(snapshot.WaitlistedLearnerIds);
        await fixture.AssertInvariantsAsync();
    }

    [Fact]
    public async Task Promotion_RechecksEligibility_WhenLearnerDataChangesAfterJoiningWaitlist()
    {
        var fixture = new RegistrationFixture(capacity: 1);
        fixture.AddEligible("a", "b", "c");
        await fixture.EnrollAllAsync("a", "b", "c");

        // b's completion record is revoked while waiting.
        fixture.Learners.AddOrUpdate(new Learner("b"));
        var result = await fixture.Service.DropAsync("a");

        Assert.Equal("c", result.PromotedLearnerId);
        Assert.DoesNotContain("b", (await fixture.Service.GetSnapshotAsync()).EnrolledLearnerIds);
    }
}
