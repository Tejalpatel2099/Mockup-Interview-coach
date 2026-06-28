using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]
public class CustomerTests
{
    [Test]
    public void Properties_RoundTripValues()
    {
        var deletedAt = new DateTime(2026, 5, 25, 12, 30, 0, DateTimeKind.Utc);
        var customer = new Customer
        {
            Id = 7,
            Email = "alice@example.com",
            Username = "alice",
            PasswordHash = "hash",
            FirstName = "Alice",
            LastName = "Anders",
            TierId = 3,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
            IsDeleted = true,
            DeletedAt = deletedAt
        };

        Assert.Multiple(() =>
        {
            Assert.That(customer.Id, Is.EqualTo(7));
            Assert.That(customer.Email, Is.EqualTo("alice@example.com"));
            Assert.That(customer.Username, Is.EqualTo("alice"));
            Assert.That(customer.PasswordHash, Is.EqualTo("hash"));
            Assert.That(customer.FirstName, Is.EqualTo("Alice"));
            Assert.That(customer.LastName, Is.EqualTo("Anders"));
            Assert.That(customer.TierId, Is.EqualTo(3));
            Assert.That(customer.CreatedAt, Is.EqualTo(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.That(customer.UpdatedAt, Is.EqualTo(new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)));
            Assert.That(customer.IsDeleted, Is.True);
            Assert.That(customer.DeletedAt, Is.EqualTo(deletedAt));
        });
    }
}
