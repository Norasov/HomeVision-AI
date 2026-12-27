using AutoMapper;
using HomeVision.Application.Mapping;
using Microsoft.Extensions.Logging.Abstractions;

namespace HomeVision.Application.Tests;

public class PlanProfileTests
{
    // API-12
    [Fact]
    public void AssertConfigurationIsValid_PlanProfile_HasNoUnmappedFields()
    {
        // Arrange
        var configuration = new MapperConfiguration(c => c.AddProfile<PlanProfile>(), NullLoggerFactory.Instance);

        // Act
        var exception = Record.Exception(configuration.AssertConfigurationIsValid);

        // Assert
        Assert.Null(exception);
    }
}
