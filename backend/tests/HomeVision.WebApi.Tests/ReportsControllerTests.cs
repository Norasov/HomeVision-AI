using System.Net;
using System.Net.Http.Json;
using HomeVision.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Quartz;

namespace HomeVision.WebApi.Tests;

public class ReportsControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Reports = "/api/v1/admin/reports";

    [Fact]
    public async Task GetReports_ByRole_IsOpenForManagerAndAdmin()
    {
        // Arrange
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IUsageReportService>().CreateAsync(new DateOnly(2026, 12, 26), CancellationToken.None);
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);
        var email = ApiFactory.CreateEmail();
        var customer = await factory.CreateUserClientAsync(email);
        var customerResponse = await customer.GetAsync(Reports);
        var id = new JsonWebToken(customer.DefaultRequestHeaders.Authorization!.Parameter).GetClaim(System.Security.Claims.ClaimTypes.NameIdentifier).Value;
        await admin.PutAsJsonAsync($"/api/v1/admin/users/{id}/roles", new { roles = new[] { "Manager" } });
        var manager = await factory.LoginAsync(email);

        // Act
        var forManager = await manager.GetAsync(Reports);
        var forAdmin = await admin.GetAsync(Reports);
        var usersForManager = await manager.GetAsync("/api/v1/admin/users");
        var forGuest = await factory.CreateClient().GetAsync(Reports);

        // Assert
        var body = await JsonAssert.GenericResponseAsync(forManager, HttpStatusCode.OK);
        Assert.Equal("2026-12-26", Assert.Single(body["data"]!.AsArray())!["date"]!.GetValue<string>());
        Assert.Equal(1, body["totalRecords"]!.GetValue<int>());
        await JsonAssert.GenericResponseAsync(forAdmin, HttpStatusCode.OK);
        await JsonAssert.GenericResponseAsync(usersForManager, HttpStatusCode.Forbidden);
        await JsonAssert.GenericResponseAsync(customerResponse, HttpStatusCode.Forbidden);
        await JsonAssert.GenericResponseAsync(forGuest, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetToday_ByRole_IsClosedForCustomer()
    {
        // Arrange
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);
        var customer = await factory.CreateUserClientAsync(ApiFactory.CreateEmail());

        // Act
        var forAdmin = await admin.GetAsync(Reports + "/today");
        var forCustomer = await customer.GetAsync(Reports + "/today");

        // Assert
        var body = await JsonAssert.GenericResponseAsync(forAdmin, HttpStatusCode.OK);
        Assert.Equal(DateTime.UtcNow.ToString("yyyy-MM-dd"), body["data"]!["date"]!.GetValue<string>());
        await JsonAssert.GenericResponseAsync(forCustomer, HttpStatusCode.Forbidden);
    }

    // Раздел 9.2 ТЗ, Ф-05
    [Theory]
    [InlineData("CleanupDraftsJob", 1, 30)]
    [InlineData("CleanupRunsJob", 2, 0)]
    [InlineData("UsageReportJob", 2, 30)]
    public async Task Schedule_NightJob_StartsOnceADayInUtc(string name, int hour, int minute)
    {
        // Arrange
        var scheduler = await factory.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();

        // Act
        var job = await scheduler.GetJobDetail(new JobKey(name));
        var trigger = await scheduler.GetTrigger(new TriggerKey(name));

        // Assert
        Assert.True(job!.ConcurrentExecutionDisallowed);
        var next = trigger!.NextFireTimeUtc!.Value;
        Assert.Equal(new TimeSpan(hour, minute, 0), next.UtcDateTime.TimeOfDay);
        Assert.Equal(next.AddDays(1), trigger.GetFireTimeAfter(next));
    }
}
