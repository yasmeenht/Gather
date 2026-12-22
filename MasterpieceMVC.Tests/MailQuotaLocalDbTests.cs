using System.Net;
using MasterpieceMVC.Services.Email;
using Microsoft.Extensions.Configuration;

namespace MasterpieceMVC.Tests;

[Collection(VotingLocalDbCollection.Name)]
public class MailQuotaLocalDbTests(VotingLocalDbFixture fixture)
{
    [Fact]
    public async Task ConcurrentRequestsAcrossContextsCannotBypassSharedRecipientLimit()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MailQuota:Enabled"] = "true",
            ["MailQuota:Invitation:WindowMinutes"] = "60",
            ["MailQuota:Invitation:Sender"] = "10",
            ["MailQuota:Invitation:Recipient"] = "2",
            ["MailQuota:Invitation:Ip"] = "10"
        }).Build();
        string address = $"recipient-{Guid.NewGuid():N}@example.test";
        var attempts = await Task.WhenAll(Enumerable.Range(1, 8).Select(async sender =>
        {
            await using var db = fixture.CreateContext();
            return await new MailQuota(db, config).TakeAsync("Invitation", sender, address, IPAddress.Loopback);
        }));
        Assert.Equal(2, attempts.Count(result => result));
    }
}
