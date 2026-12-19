using CourseWaitlist.Core;

namespace CourseWaitlist.Tests;

public class CourseOfferingTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_NonPositiveCapacity_Throws(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CourseOffering("CS201", capacity));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_BlankCode_Throws(string? code)
    {
        Assert.ThrowsAny<ArgumentException>(() => new CourseOffering(code!, 1));
    }

    [Fact]
    public void Enroll_BeyondCapacity_Throws()
    {
        var offering = new CourseOffering("CS201", 1);
        offering.Enroll("a");

        Assert.Throws<InvalidOperationException>(() => offering.Enroll("b"));
        Assert.Equal(["a"], offering.EnrolledLearnerIds);
    }

    [Fact]
    public void AddToWaitlist_WhileSeatsAvailable_Throws()
    {
        var offering = new CourseOffering("CS201", 1);

        Assert.Throws<InvalidOperationException>(() => offering.AddToWaitlist("a"));
    }

    [Fact]
    public void Registering_AlreadyRegisteredLearner_Throws()
    {
        var offering = new CourseOffering("CS201", 1);
        offering.Enroll("a");
        offering.AddToWaitlist("b");

        Assert.Throws<InvalidOperationException>(() => offering.Enroll("a"));
        Assert.Throws<InvalidOperationException>(() => offering.AddToWaitlist("a"));
        Assert.Throws<InvalidOperationException>(() => offering.AddToWaitlist("b"));
    }

    [Fact]
    public void Promote_WithoutFreeSeat_Throws()
    {
        var offering = new CourseOffering("CS201", 1);
        offering.Enroll("a");
        offering.AddToWaitlist("b");

        Assert.Throws<InvalidOperationException>(() => offering.Promote("b"));
        Assert.Equal(["b"], offering.WaitlistedLearnerIds);
    }

    [Fact]
    public void Promote_LearnerNotOnWaitlist_Throws()
    {
        var offering = new CourseOffering("CS201", 2);
        offering.Enroll("a");

        Assert.Throws<InvalidOperationException>(() => offering.Promote("ghost"));
    }

    [Fact]
    public void Drop_LearnerNotEnrolled_Throws()
    {
        var offering = new CourseOffering("CS201", 1);

        Assert.Throws<InvalidOperationException>(() => offering.Drop("ghost"));
    }

    [Fact]
    public void ExposedLists_AreSnapshots()
    {
        var offering = new CourseOffering("CS201", 2);
        offering.Enroll("a");
        var before = offering.EnrolledLearnerIds;

        offering.Enroll("b");

        Assert.Equal(["a"], before);
    }

    [Fact]
    public void IsSatisfiedBy_RequiresEveryPrerequisite_IgnoringCase()
    {
        var offering = new CourseOffering("CS301", 1, ["CS101", "CS201"]);

        Assert.True(offering.IsSatisfiedBy(new Learner("a", ["cs101", "CS201"])));
        Assert.False(offering.IsSatisfiedBy(new Learner("b", ["CS101"])));
        Assert.False(offering.IsSatisfiedBy(new Learner("c")));
    }

    [Fact]
    public void IsSatisfiedBy_NoPrerequisites_AcceptsEveryone()
    {
        var offering = new CourseOffering("CS101", 1);

        Assert.True(offering.IsSatisfiedBy(new Learner("a")));
    }
}
