using CineMatch.Api.Infrastructure;
using CineMatch.Application.Auth;
using CineMatch.Application.Catalog;
using CineMatch.Application.Onboarding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

[ApiController]
[Route("api/v1/onboarding")]
[Authorize]
public sealed class OnboardingController(IOnboardingService onboardingService) : ControllerBase
{
    [HttpGet("catalog")]
    [ProducesResponseType<IReadOnlyList<MediaSummaryDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<MediaSummaryDto>> Catalog(CancellationToken cancellationToken) =>
        onboardingService.GetCatalogAsync(cancellationToken);

    /// <summary>Stores the initial taste signals for the signed-in user and marks onboarding complete.</summary>
    [HttpPost("complete")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<UserDto> Complete(CompleteOnboardingRequest request, CancellationToken cancellationToken) =>
        onboardingService.CompleteAsync(User.GetRequiredUserId(), request, cancellationToken);
}
