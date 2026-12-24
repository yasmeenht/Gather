using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Models.Dtos.Rooms;

namespace MasterpieceMVC.Services.Partners;

/// <summary>The visible partners and places, loaded once per request, and how a saved option finds its own.</summary>
public class ProviderCatalog(ProviderQueryService providers)
{
    private IReadOnlyList<ProviderDto>? _all;

    public async Task<IReadOnlyList<ProviderDto>> AllAsync(CancellationToken token) =>
        _all ??= await providers.GetVisibleAsync(token);

    public async Task<ProviderDto?> FindAsync(string id, CancellationToken token) =>
        (await AllAsync(token)).FirstOrDefault(provider => provider.Id == id);

    /// <summary>The partner or place behind a saved option; null when it is no longer public.</summary>
    public async Task<ProviderDto?> FindAsync(RecommendationItemDto option, CancellationToken token)
    {
        var all = await AllAsync(token);
        return all.FirstOrDefault(provider => provider.Id == option.ProviderId || provider.Name == option.ProviderId)
            ?? all.FirstOrDefault(provider => provider.Id == option.Name || provider.Name == option.Name);
    }
}
