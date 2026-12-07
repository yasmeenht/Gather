using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Services.Partners;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

/// <summary>Visible partners and live destinations for the member pages (providers-store.js).</summary>
[ApiController]
[Authorize]
[Route("api/providers")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ProvidersApiController(ProviderQueryService providers, EventProfileService events) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public Task<IReadOnlyList<ProviderDto>> Get(CancellationToken cancellationToken) =>
        providers.GetVisibleAsync(cancellationToken);

    [AllowAnonymous]
    [HttpGet("event-organizers")]
    public Task<IReadOnlyList<EventOrganizerCard>> EventOrganizers(CancellationToken token) => events.DirectoryAsync(token);

    [AllowAnonymous]
    [HttpGet("event-organizers/{partnerId:int}")]
    public async Task<IActionResult> EventOrganizer(int partnerId, CancellationToken token) =>
        await events.PublicAsync(partnerId, token) is { } profile ? Ok(profile) : NotFound();
}
