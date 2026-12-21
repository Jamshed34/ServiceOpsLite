using Microsoft.Extensions.DependencyInjection;
using ServiceOpsLite.Application;

namespace ServiceOpsLite.UnitTests.Application;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void AddApplication_ShouldRegisterWithoutThrowing()
    {
        var services = new ServiceCollection();

        var result = services.AddApplication();

        Assert.Same(services, result);
    }
}
