using System.Reflection;
using ServiceOpsLite.Application.Common.Abstractions;
using ServiceOpsLite.Application.System;

namespace ServiceOpsLite.Api.Services;

internal sealed class SystemInfoService(
    IHostEnvironment environment,
    IDateTimeProvider dateTimeProvider) : ISystemInfoService
{
    public SystemInfoDto GetSystemInfo()
    {
        var version = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString()
            ?? "1.0.0";

        return new SystemInfoDto(
            Service: "ServiceOpsLite.Api",
            Version: version,
            Environment: environment.EnvironmentName,
            UtcTime: dateTimeProvider.UtcNow);
    }
}
