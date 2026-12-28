using System.Net;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MasterpieceMVC.Tests;

/// <summary>What the manual QA round of December 2026 found, each as the same requests a browser sent.</summary>
public partial class WebAppLocalDbTests
{
    private const string Restaurant = "restaurant-0@gather.demo";

    /// <summary>A new personal account that shares no Gather with anybody.</summary>
    private async Task<Visitor> PersonAsync()
    {
        var email = $"person-{Guid.NewGuid():N}@example.test";
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var made = await users.CreateAsync(new ApplicationUser { FullName = "New Person", UserName = email, Email = email, EmailConfirmed = true }, GatherWebApp.Password);
        Assert.True(made.Succeeded, string.Join(" ", made.Errors.Select(error => error.Description)));
        return await app.SignInAsync(email);
    }

    private static Dictionary<string, string> NewRoom(string name) => new()
    {
        ["Name"] = name, ["GatherType"] = "restaurant", ["City"] = "Amman", ["CoverColor"] = "#3347FF",
        ["StartDate"] = DateTime.UtcNow.AddDays(20).ToString("yyyy-MM-dd"), ["EndDate"] = DateTime.UtcNow.AddDays(21).ToString("yyyy-MM-dd")
    };

    [Fact]
    public async Task ABusinessAccountGetsNoPersonalPages()
    {
        var partner = await app.SignInAsync(Restaurant);
        foreach (var page in new[] { "/Rooms", "/Rooms/Create", "/Profile", "/Memories/Archive" })
        {
            var answer = await partner.GetAsync(page);
            Assert.True(answer.StatusCode == HttpStatusCode.Forbidden, $"{page}: {(int)answer.StatusCode} {answer.Headers.Location}");
        }
        Assert.Contains("/Workspace", (await partner.GetAsync("/Dashboard")).Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await partner.GetAsync("/Workspace/Overview")).StatusCode);
    }

    [Fact]
    public async Task AnAdministratorHasNoProfileAndCannotApply()
    {
        var admin = await app.SignInAsync(GatherWebApp.Admin);
        foreach (var page in new[] { "/Profile", "/Rooms/Create", "/Partners/Apply" }) Assert.NotEqual(HttpStatusCode.OK, (await admin.GetAsync(page)).StatusCode);
    }

    [Fact]
    public async Task TheSameFormSentTwiceAtOnceMakesOneGather()
    {
        var person = await PersonAsync();
        var name = "Twice " + Guid.NewGuid().ToString("N")[..8];
        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => person.SendFormAsync("/Rooms/Create", NewRoom(name))));
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode));
        Assert.Single(answers.Select(answer => answer.Headers.Location!.OriginalString).Distinct());
        Assert.Equal(1, await app.DataAsync(db => db.Rooms.CountAsync(row => row.Name == name)));

        // Later the same name needs another one, also with other letters or spaces.
        await app.DataAsync(db => db.Rooms.Where(row => row.Name == name).ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, DateTime.UtcNow.AddHours(-1))));
        var again = await person.SendFormAsync("/Rooms/Create", NewRoom(" " + name.ToUpperInvariant() + " "));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Contains("You already have a Gather called", WebUtility.HtmlDecode(await again.Content.ReadAsStringAsync()));

        // A finished Gather gives its name back.
        await app.DataAsync(db => db.Rooms.Where(row => row.Name == name).ExecuteUpdateAsync(set => set.SetProperty(row => row.Stage, "done").SetProperty(row => row.CompletedAt, DateTime.UtcNow)));
        Assert.Equal(HttpStatusCode.Redirect, (await person.SendFormAsync("/Rooms/Create", NewRoom(name))).StatusCode);
    }

    [Fact]
    public async Task APinnedGatherStaysPinnedAndOnlyItsMembersCanPinIt()
    {
        var (person, stranger) = (await PersonAsync(), await PersonAsync());
        var name = "Pinned " + Guid.NewGuid().ToString("N")[..8];
        await person.SendFormAsync("/Rooms/Create", NewRoom(name));
        var id = await app.DataAsync(db => db.Rooms.Where(row => row.Name == name).Select(row => row.Id).SingleAsync());
        Task<HttpResponseMessage> Pin(Visitor who, bool on) => who.SendFormAsync("/Profile", new() { ["on"] = on ? "true" : "false" }, $"/Profile/Pin/{id}");
        Task<bool> Pinned() => app.DataAsync(db => db.RoomMembers.AnyAsync(row => row.RoomId == id && row.PinnedAt != null));

        Assert.Equal(HttpStatusCode.NotFound, (await Pin(person, true)).StatusCode);   // not finished yet
        await app.DataAsync(db => db.Rooms.Where(row => row.Id == id).ExecuteUpdateAsync(set => set.SetProperty(row => row.Stage, "done").SetProperty(row => row.CompletedAt, DateTime.UtcNow)));
        Assert.Equal(HttpStatusCode.NotFound, (await Pin(stranger, true)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Pin(person, true)).StatusCode);
        Assert.True(await Pinned());
        Assert.Contains(name, await person.ReadAsync("/Profile"));
        await Pin(person, false);
        Assert.False(await Pinned());
    }

    [Fact]
    public async Task ADialogOpenedAsAPageLeadsToItsPage()
    {
        var partner = await app.SignInAsync(Restaurant);
        Assert.Equal(HttpStatusCode.OK, (await partner.GetAsync("/Workspace/PublishChecklist")).StatusCode);   // the page itself asks for the piece
        var direct = await partner.NavigateAsync("/Workspace/PublishChecklist");
        Assert.Equal(HttpStatusCode.Redirect, direct.StatusCode);
        Assert.Equal("/Workspace/Preview", direct.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task ClosedSignUpsAreSaidBeforeTheForm()
    {
        await SetSignUpsAsync(false);
        try
        {
            var page = await app.Visit().ReadAsync("/Account/Register");
            Assert.DoesNotContain("name=\"Password\"", page);
        }
        finally { await SetSignUpsAsync(true); }
        Assert.Contains("name=\"Password\"", await app.Visit().ReadAsync("/Account/Register"));
    }

    private Task SetSignUpsAsync(bool open) => app.DataAsync(db => db.SiteSettings.ExecuteUpdateAsync(set => set.SetProperty(row => row.SignupsOpen, open)));
}
