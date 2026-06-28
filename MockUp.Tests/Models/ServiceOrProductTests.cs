using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]
public class ServiceOrProductTests
{
    [Test]
    public void NewInstance_HasExpectedDefaults()
    {
        var item = new ServiceOrProduct();

        Assert.Multiple(() =>
        {
            Assert.That(item.Id, Is.EqualTo(0));
            Assert.That(item.Name, Is.EqualTo(string.Empty));
            Assert.That(item.Description, Is.EqualTo(string.Empty));
            Assert.That(item.Category, Is.EqualTo(string.Empty));
            Assert.That(item.Value, Is.EqualTo(0m));
            Assert.That(item.IsPremiumOnly, Is.False);
            Assert.That(item.IsAvailable, Is.True); // default true per model
        });
    }

    [Test]
    public void Properties_CanBeAssignedAndRead()
    {
        var item = new ServiceOrProduct
        {
            Id = 4,
            Name = "Voice Mock Interview Session",
            Description = "Practice answering questions out loud with live transcription",
            Category = "Practice",
            Value = 14.99m,
            IsPremiumOnly = true,
            IsAvailable = true
        };

        Assert.Multiple(() =>
        {
            Assert.That(item.Id, Is.EqualTo(4));
            Assert.That(item.Name, Is.EqualTo("Voice Mock Interview Session"));
            Assert.That(item.Description, Does.Contain("transcription"));
            Assert.That(item.Category, Is.EqualTo("Practice"));
            Assert.That(item.Value, Is.EqualTo(14.99m));
            Assert.That(item.IsPremiumOnly, Is.True);
            Assert.That(item.IsAvailable, Is.True);
        });
    }

    [Test]
    public void IsAvailable_CanBeSetToFalse()
    {
        // Admins should be able to deactivate items by toggling IsAvailable.
        var item = new ServiceOrProduct { IsAvailable = false };

        Assert.That(item.IsAvailable, Is.False);
    }
}
