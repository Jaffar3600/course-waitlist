using CourseWaitlist.Core;

// Demo of one offering: capacity 2, prerequisite CS101.
var offering = new CourseOffering("CS201", capacity: 2, prerequisiteCourseCodes: ["CS101"]);
var learners = new InMemoryLearnerDirectory();
foreach (var id in new[] { "asha", "chitra", "dev", "esha" })
{
    learners.AddOrUpdate(new Learner(id, ["CS101"]));
}

learners.AddOrUpdate(new Learner("ben")); // has not completed CS101

var service = new RegistrationService(offering, learners);

foreach (var id in new[] { "asha", "chitra", "ben", "dev", "esha", "dev" })
{
    Print($"enroll {id}", (await service.EnrollAsync(id)).Message);
}

Print("drop asha", (await service.DropAsync("asha")).Message);
Print("drop asha (again)", (await service.DropAsync("asha")).Message);
Print("drop chitra", (await service.DropAsync("chitra")).Message);

var snapshot = await service.GetSnapshotAsync();
Console.WriteLine();
Console.WriteLine($"Enrolled:   {string.Join(", ", snapshot.EnrolledLearnerIds)}");
Console.WriteLine($"Waitlisted: {(snapshot.WaitlistedLearnerIds.Count == 0 ? "(none)" : string.Join(", ", snapshot.WaitlistedLearnerIds))}");

static void Print(string action, string message) => Console.WriteLine($"{action,-18} -> {message}");
