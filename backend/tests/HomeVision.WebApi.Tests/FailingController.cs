using Asp.Versioning;
using HomeVision.WebApi.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace HomeVision.WebApi.Tests;

/// <summary>Тестовый метод для ПТ-08. В настоящем API его нет.</summary>
[ApiVersion("1.0")]
public class FailingController : ApiControllerBase
{
    public const string SecretText = "secret connection string";

    [HttpGet]
    public IActionResult Get() => throw new InvalidOperationException(SecretText);
}
