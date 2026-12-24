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
public class ProvidersApiController(ProviderQueryService providers) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public Task<IReadOnlyList<ProviderDto>> Get(CancellationToken cancellationToken) =>
        providers.GetVisibleAsync(cancellationToken);
}
