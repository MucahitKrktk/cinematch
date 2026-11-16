using CineMatch.Application.People;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

/// <summary>Cast and crew pages. The person's titles are the catalog filtered by person (<c>GET /catalog?personId=</c>).</summary>
[ApiController]
[Route("api/v1/people/{id:guid}")]
[AllowAnonymous]
public sealed class PeopleController(IPersonService people) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PersonDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PersonDto> Get(Guid id, CancellationToken cancellationToken) => people.GetAsync(id, cancellationToken);
}
