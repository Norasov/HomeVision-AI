using AutoMapper;
using HomeVision.Application.Mapping;
using Microsoft.Extensions.Logging.Abstractions;

namespace HomeVision.Application.Tests;

public class MappingTests
{
    // API-12
    [Fact]
    public void AssertConfigurationIsValid_AllProfiles_HaveNoUnmappedFields()
    {
        // Arrange
        var configuration = new MapperConfiguration(
            c => c.AddMaps(typeof(PlanProfile).Assembly), NullLoggerFactory.Instance);

        // Act
        var exception = Record.Exception(configuration.AssertConfigurationIsValid);

        // Assert
        Assert.Null(exception);
    }
}
