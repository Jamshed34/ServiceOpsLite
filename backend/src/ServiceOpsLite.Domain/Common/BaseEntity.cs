namespace ServiceOpsLite.Domain.Common;

/// <summary>
/// Base class for domain entities using UUID identifiers.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
}
