using Asp.Versioning;
using HomeVision.Application.Responses;
using HomeVision.Application.Services;
using HomeVision.WebApi.Extensions;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace HomeVision.WebApi.Controllers.V1;

[ApiVersion("1.0")]
public class TagsController(IListingCatalogService catalog) : ApiControllerBase
{
    /// <summary>Метки открытых публикаций по алфавиту.</summary>
    [HttpGet]
    [EnableCors(WebApiRegistration.PublicReadPolicy)]
    public async Task<ActionResult<GenericResponse<List<string>>>> GetAll(CancellationToken cancellationToken) =>
        ToResponse(await catalog.GetTagsAsync(cancellationToken));
}
