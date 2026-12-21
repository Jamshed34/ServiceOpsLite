using ServiceOpsLite.Domain.Common;

namespace ServiceOpsLite.UnitTests.Domain;

public sealed class BaseEntityTests
{
    private sealed class TestEntity : BaseEntity;

    [Fact]
    public void NewEntity_ShouldHaveNonEmptyUniqueGuidId()
    {
        var first = new TestEntity();
        var second = new TestEntity();

        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(Guid.Empty, second.Id);
        Assert.NotEqual(first.Id, second.Id);
    }
}
