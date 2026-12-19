using CourseWaitlist.Core;

namespace CourseWaitlist.Tests;

public class ConcurrencyTests
{
    private const int Iterations = 20;

    [Fact]
    public async Task ParallelEnrollments_NeverExceedCapacity_AndEveryoneElseIsWaitlistedOnce()
    {
        for (var i = 0; i < Iterations; i++)
        {
            // Arrange
            const int capacity = 10;
            const int learnerCount = 60;
            var fixture = new RegistrationFixture(capacity);
            var ids = Enumerable.Range(0, learnerCount).Select(n => $"learner-{n}").ToArray();
            fixture.AddEligible(ids);

            // Act
            var results = await RunConcurrentlyAsync(ids.Select(id => (Func<Task<EnrollmentResult>>)(() => fixture.Service.EnrollAsync(id))));

            // Assert
            var snapshot = await fixture.Service.GetSnapshotAsync();
            Assert.Equal(capacity, results.Count(r => r.Outcome == EnrollmentOutcome.Enrolled));
            Assert.Equal(learnerCount - capacity, results.Count(r => r.Outcome == EnrollmentOutcome.Waitlisted));
            Assert.Equal(capacity, snapshot.EnrolledLearnerIds.Count);
            Assert.Equal(learnerCount - capacity, snapshot.WaitlistedLearnerIds.Count);
            await fixture.AssertInvariantsAsync();
        }
    }

    [Fact]
    public async Task ParallelDuplicateEnrollments_ForOneLearner_CreateExactlyOneRecord()
    {
        for (var i = 0; i < Iterations; i++)
        {
            var fixture = new RegistrationFixture(capacity: 5);
            fixture.AddEligible("asha");

            var results = await RunConcurrentlyAsync(
                Enumerable.Repeat((Func<Task<EnrollmentResult>>)(() => fixture.Service.EnrollAsync("asha")), 25));

            Assert.Equal(1, results.Count(r => r.Outcome == EnrollmentOutcome.Enrolled));
            Assert.Equal(24, results.Count(r => r.Outcome == EnrollmentOutcome.AlreadyEnrolled));
            Assert.Equal(["asha"], (await fixture.Service.GetSnapshotAsync()).EnrolledLearnerIds);
        }
    }

    [Fact]
    public async Task ParallelDuplicateDrops_OpenOneSeat_AndPromoteOnlyOneLearner()
    {
        for (var i = 0; i < Iterations; i++)
        {
            var fixture = new RegistrationFixture(capacity: 1);
            fixture.AddEligible("a", "b", "c");
            await fixture.EnrollAllAsync("a", "b", "c");

            var results = await RunConcurrentlyAsync(
                Enumerable.Repeat((Func<Task<DropResult>>)(() => fixture.Service.DropAsync("a")), 10));

            var snapshot = await fixture.Service.GetSnapshotAsync();
            Assert.Equal(1, results.Count(r => r.Outcome == DropOutcome.Dropped));
            Assert.Equal(9, results.Count(r => r.Outcome == DropOutcome.NotEnrolled));
            Assert.Equal(["b"], snapshot.EnrolledLearnerIds);
            Assert.Equal(["c"], snapshot.WaitlistedLearnerIds);
        }
    }

    [Fact]
    public async Task ParallelDropsAndEnrollments_NeverLetNewcomersJumpTheWaitlist()
    {
        for (var i = 0; i < Iterations; i++)
        {
            // Arrange: 5 enrolled, 5 waitlisted, then 5 drops race 5 brand-new enrollments.
            var fixture = new RegistrationFixture(capacity: 5);
            string[] enrolled = ["e1", "e2", "e3", "e4", "e5"];
            string[] waitlisted = ["w1", "w2", "w3", "w4", "w5"];
            string[] newcomers = ["n1", "n2", "n3", "n4", "n5"];
            fixture.AddEligible([.. enrolled, .. waitlisted, .. newcomers]);
            await fixture.EnrollAllAsync([.. enrolled, .. waitlisted]);

            // Act
            var operations = enrolled
                .Select(id => (Func<Task<object>>)(async () => await fixture.Service.DropAsync(id)))
                .Concat(newcomers.Select(id => (Func<Task<object>>)(async () => await fixture.Service.EnrollAsync(id))));
            await RunConcurrentlyAsync(operations);

            // Assert: each drop promotes atomically, so the seat is never open for a newcomer.
            var snapshot = await fixture.Service.GetSnapshotAsync();
            Assert.Equal(waitlisted.OrderBy(x => x), snapshot.EnrolledLearnerIds.OrderBy(x => x));
            Assert.Equal(newcomers.OrderBy(x => x), snapshot.WaitlistedLearnerIds.OrderBy(x => x));
            await fixture.AssertInvariantsAsync();
        }
    }

    /// <summary>Starts every operation on a worker thread behind a shared gate to maximise contention.</summary>
    private static async Task<T[]> RunConcurrentlyAsync<T>(IEnumerable<Func<Task<T>>> operations)
    {
        var gate = new TaskCompletionSource();
        var tasks = operations
            .Select(operation => Task.Run(async () =>
            {
                await gate.Task;
                return await operation();
            }))
            .ToArray();

        gate.SetResult();
        return await Task.WhenAll(tasks);
    }
}
