using ServiceOpsLite.Application.Common.Abstractions;

namespace ServiceOpsLite.Infrastructure.Time;

internal sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
