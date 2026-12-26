using MasterpieceMVC.Models.Dtos.Providers;

namespace MasterpieceMVC.Services.Partners;

/// <summary>Remembers for one request which partners and places were read, so two parts of a page never read the same one twice.</summary>
public class ProviderCatalog(ProviderQueryService providers)
{
    private readonly Dictionary<string, ProviderDto?> _found = [];
    private IReadOnlyList<ProviderDto>? _guides;

    /// <summary>The public partner or place; null when it is no longer public. With the ids of the whole list, all are read at once.</summary>
    public async Task<ProviderDto?> FindAsync(string id, IEnumerable<string> together, CancellationToken token)
    {
        if (_found.TryGetValue(id, out var known)) return known;
        var wanted = together.Append(id).Where(item => !_found.ContainsKey(item)).Distinct().ToList();
        foreach (var item in wanted) _found[item] = null;
        foreach (var provider in await providers.GetAsync(wanted, token)) _found[provider.Id] = provider;
        return _found[id];
    }

    public Task<ProviderDto?> FindAsync(string id, CancellationToken token) => FindAsync(id, [], token);

    public async Task<IReadOnlyList<ProviderDto>> GuidesAsync(CancellationToken token) => _guides ??= await providers.GuidesAsync(token);
}
