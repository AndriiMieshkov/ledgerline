using System.Reflection;
using Ledgerline.Domain.Auditing;
using static Ledgerline.Domain.Tests.TestData;

namespace Ledgerline.Domain.Tests.Auditing;

public sealed class AuditEntryTests
{
    [Fact]
    public void Record_captures_who_did_what_to_which_entity()
    {
        var entry = AuditEntry.Record(Now, "user-1", "order.placed", "Order", "42", "request-1", """{"side":"Buy"}""");

        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.Equal(("user-1", "order.placed", "Order", "42"), (entry.Actor, entry.Action, entry.EntityType, entry.EntityId));
        Assert.Equal(Now, entry.OccurredAt);
    }

    [Theory]
    [InlineData("", "order.placed")]
    [InlineData("user-1", " ")]
    public void Record_requires_actor_and_action(string actor, string action)
    {
        Assert.ThrowsAny<ArgumentException>(() => AuditEntry.Record(Now, actor, action, "Order", "42", "request-1"));
    }

    [Fact]
    public void Entries_cannot_be_changed_after_creation()
    {
        var type = typeof(AuditEntry);

        Assert.All(type.GetProperties(), p => Assert.Null(p.SetMethod));
        Assert.All(type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic), f => Assert.True(f.IsInitOnly, f.Name));
        Assert.DoesNotContain(type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly),
            m => !m.IsSpecialName && m.ReturnType == typeof(void));
    }
}
