namespace ServiceOpsLite.Application.Common.Abstractions;

/// <summary>
/// Provides current UTC timestamps for application services.
/// </summary>
public interface IDateTimeProvider
{
    DateTimeOffset UtcNow { get; }
}
