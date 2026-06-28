using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]
public class TransactionTests
{
    [Test]
    public void NewInstance_HasExpectedDefaults()
    {
        var before = DateTime.UtcNow;
        var transaction = new Transaction();
        var after = DateTime.UtcNow;

        Assert.Multiple(() =>
        {
            Assert.That(transaction.Id, Is.EqualTo(0));
            Assert.That(transaction.CustomerId, Is.EqualTo(0));
            Assert.That(transaction.ServiceOrProductId, Is.EqualTo(0));
            Assert.That(transaction.TransactionDate, Is.InRange(before, after));
            Assert.That(transaction.ValueAtTime, Is.EqualTo(0m));
            Assert.That(transaction.TierAtTime, Is.EqualTo(string.Empty));
        });
    }

    [Test]
    public void Properties_CanBeAssignedAndRead()
    {
        var date = new DateTime(2026, 4, 15, 10, 0, 0, DateTimeKind.Utc);

        var transaction = new Transaction
        {
            Id = 1,
            CustomerId = 5,
            ServiceOrProductId = 3,
            TransactionDate = date,
            ValueAtTime = 19.99m,
            TierAtTime = "Premium"
        };

        Assert.Multiple(() =>
        {
            Assert.That(transaction.Id, Is.EqualTo(1));
            Assert.That(transaction.CustomerId, Is.EqualTo(5));
            Assert.That(transaction.ServiceOrProductId, Is.EqualTo(3));
            Assert.That(transaction.TransactionDate, Is.EqualTo(date));
            Assert.That(transaction.ValueAtTime, Is.EqualTo(19.99m));
            Assert.That(transaction.TierAtTime, Is.EqualTo("Premium"));
        });
    }
}
