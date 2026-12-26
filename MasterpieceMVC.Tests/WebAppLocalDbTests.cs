using System.Net;
using System.Text.RegularExpressions;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MasterpieceMVC.Tests;

/// <summary>The whole application through HTTP: routes, sign-in, forms, pages and database together.</summary>
public class WebAppLocalDbTests(WebAppFixture fixture) : IClassFixture<WebAppFixture>
{
    private const string Lina = "gather.demo.lina@example.test", Rami = "gather.demo.rami@example.test";
    private readonly GatherWebApp app = fixture.App;

    private ControllerActionDescriptor[] Actions => app.Services.GetRequiredService<IActionDescriptorCollectionProvider>()
        .ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToArray();
    private static bool NeedsSignIn(ControllerActionDescriptor action) =>
        action.EndpointMetadata.OfType<IAuthorizeData>().Any() && !action.EndpointMetadata.OfType<IAllowAnonymous>().Any();
    private static bool Accepts(ControllerActionDescriptor action, string method) =>
        action.EndpointMetadata.OfType<Microsoft.AspNetCore.Routing.HttpMethodMetadata>().Any(data => data.HttpMethods.Contains(method));
    private static string? Area(ControllerActionDescriptor action) => action.RouteValues.TryGetValue("area", out var area) ? area : null;
    private static string Address(ControllerActionDescriptor action) => action.AttributeRouteInfo?.Template is { } template
        ? "/" + Regex.Replace(template, @"\{[^}]+\}", "1")
        : (Area(action) is { } area ? "/" + area : "") + $"/{action.ControllerName}/{action.ActionName}/1";

    // ---------- every address ----------

    [Fact]
    public async Task EveryPageThatNeedsAnAccountSendsAVisitorToTheSignInPage()
    {
        var visitor = app.Visit();
        var pages = Actions.Where(action => NeedsSignIn(action) && Accepts(action, "GET")).ToArray();
        var open = new List<string>();
        foreach (var page in pages)
        {
            var answer = await visitor.GetAsync(Address(page));
            if (answer.StatusCode != HttpStatusCode.Redirect || answer.Headers.Location?.OriginalString.Contains("/Account/Login") != true)
                open.Add($"{Address(page)} {(int)answer.StatusCode}");
        }
        Assert.True(pages.Length > 80, $"Only {pages.Length} pages were found.");
        Assert.Empty(open);
    }

    [Fact]
    public async Task EveryAdministratorAddressIsRefusedToAMember()
    {
        var member = await app.SignInAsync(Lina);
        var actions = Actions.Where(action => Area(action) == "Admin").ToArray();
        var open = new List<string>();
        foreach (var action in actions)
        {
            var answer = Accepts(action, "GET") ? await member.GetAsync(Address(action)) : await member.PostWithoutTokenAsync(Address(action));
            if (answer.StatusCode != HttpStatusCode.Redirect || answer.Headers.Location?.OriginalString.Contains("/error/403") != true)
                open.Add($"{Address(action)} {(int)answer.StatusCode} {answer.Headers.Location}");
        }
        Assert.True(actions.Length > 40, $"Only {actions.Length} actions were found.");
        Assert.Empty(open);
    }

    [Fact]
    public async Task EveryFormIsRefusedWithoutItsToken()
    {
        var (member, admin, partner) = (await app.SignInAsync(Lina), await app.SignInAsync(GatherWebApp.Admin), await app.SignInAsync("restaurant-0@gather.demo"));
        var posts = Actions.Where(action => Accepts(action, "POST") && action.ControllerName != "Error").ToArray();
        var accepted = new List<string>();
        foreach (var post in posts)
        {
            var who = Area(post) == "Admin" ? admin : post.ControllerName == "Workspace" ? partner : member;
            var answer = await who.PostWithoutTokenAsync(Address(post));
            if (answer.StatusCode != HttpStatusCode.BadRequest) accepted.Add($"{Address(post)} {(int)answer.StatusCode} {answer.Headers.Location}");
        }
        Assert.True(posts.Length > 100, $"Only {posts.Length} forms were found.");
        Assert.Empty(accepted);
    }

    /// <summary>Two actions with the same address compile, but every request to them fails.</summary>
    [Fact]
    public void EveryAddressLeadsToOneAction()
    {
        var shared = Actions.SelectMany(action => new[] { "GET", "POST" }.Where(method => Accepts(action, method)).Select(method => $"{method} {Address(action).ToLowerInvariant()}"))
            .GroupBy(address => address).Where(group => group.Count() > 1).Select(group => group.Key);
        Assert.Empty(shared);
    }

    /// <summary>A new address must be added here on purpose before a stranger can open it.</summary>
    [Fact]
    public void OnlyTheseControllersHaveAddressesWithoutSignIn()
    {
        var open = Actions.Where(action => !NeedsSignIn(action)).Select(action => action.ControllerName).Distinct().Order();
        Assert.Equal(["Account", "Error", "Home", "HubPhotos", "OldAddresses", "Partners", "Pricing", "Providers"], open);
    }

    // ---------- pages of every role ----------

    [Theory]
    [InlineData(null, "/", "/Home/How", "/Home/Features", "/Home/Town", "/Pricing", "/Partners", "/Account/Login", "/Account/Register", "/Account/Forgot")]
    [InlineData(Lina, "/Dashboard", "/Rooms", "/Rooms/Create", "/Profile", "/Memories/Archive")]
    [InlineData(GatherWebApp.Admin, "/Admin", "/Admin/Users", "/Admin/Rooms", "/Admin/Places", "/Admin/Partners", "/Admin/Reports", "/Admin/Statistics", "/Admin/Settings")]
    [InlineData("restaurant-0@gather.demo", "/Workspace/Overview", "/Workspace/Requests", "/Workspace/Calendar", "/Workspace/Seats", "/Workspace/Menu", "/Workspace/Offers", "/Workspace/Insights", "/Workspace/Profile", "/Workspace/Notices")]
    [InlineData("provider-pottery@gather.demo", "/Workspace/Overview", "/Workspace/Requests", "/Workspace/Calendar", "/Workspace/Activities", "/Workspace/Sessions", "/Workspace/Insights")]
    [InlineData("guide1@gather.demo", "/Workspace/Overview", "/Workspace/Requests", "/Workspace/Calendar", "/Workspace/Tours", "/Workspace/TourDates", "/Workspace/Availability", "/Workspace/Insights")]
    [InlineData("events1@gather.demo", "/Workspace/Overview", "/Workspace/Requests", "/Workspace/Calendar", "/Workspace/Catalogue", "/Workspace/EventRules", "/Workspace/PastEvents", "/Workspace/Insights")]
    public async Task ThePagesOfARoleOpen(string? email, params string[] pages)
    {
        var who = email is null ? app.Visit() : await app.SignInAsync(email);
        foreach (var page in pages)
        {
            var answer = await who.GetAsync(page);
            Assert.True(answer.StatusCode == HttpStatusCode.OK, $"{page}: {(int)answer.StatusCode} {answer.Headers.Location}");
            Assert.Contains("script-src 'self'", string.Join("", answer.Headers.GetValues("Content-Security-Policy")));
            Assert.Contains("nosniff", answer.Headers.GetValues("X-Content-Type-Options"));
            var html = await answer.Content.ReadAsStringAsync();
            Assert.Contains("<html lang=\"en\"", html);
            Assert.Matches("<title>[^<]+</title>", html);
            Assert.DoesNotContain("onclick=", html);
            // For the keyboard and screen readers: see docs/accessibility.md.
            Assert.Contains("class=\"skipLink\"", html);
            Assert.True(System.Text.RegularExpressions.Regex.Count(html, "<main[ >]|role=\"main\"") == 1, page + ": one main area");
            Assert.True(System.Text.RegularExpressions.Regex.IsMatch(html, "<h1[ >]|aria-level=\"1\""), page + ": a main heading");
        }
    }

    // ---------- accounts ----------

    [Fact]
    public async Task ANewPersonSignsUpWithTheCodeFromTheEmail()
    {
        var (visitor, email) = (app.Visit(), $"nadia-{Guid.NewGuid():N}@example.test");
        var form = new Dictionary<string, string> { ["FullName"] = "Nadia Test", ["Email"] = email, ["Password"] = GatherWebApp.Password, ["ConfirmPassword"] = GatherWebApp.Password };
        var sent = await visitor.SendFormAsync("/Account/Register", form);
        Assert.Equal(HttpStatusCode.Redirect, sent.StatusCode);
        var verify = sent.Headers.Location!.OriginalString;
        Assert.Contains("/Account/Login", (await visitor.GetAsync("/Dashboard")).Headers.Location!.OriginalString);

        var code = Regex.Match(app.Mail.Sent.Last(mail => mail.To == email).Body, @"\d{6}").Value;
        async Task<HttpResponseMessage> Enter(string digits)
        {
            var token = Regex.Match(await visitor.ReadAsync(verify), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            var fields = digits.Select(digit => KeyValuePair.Create("Digits", digit.ToString())).Concat(
            [
                new("Email", email), new("FullName", "Nadia Test"), new("Password", GatherWebApp.Password), new("__RequestVerificationToken", token)
            ]);
            return await visitor.PostAsync("/Account/Verify", new FormUrlEncodedContent(fields));
        }
        Assert.Equal(HttpStatusCode.OK, (await Enter(code == "000000" ? "111111" : "000000")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Enter(code)).StatusCode);
        Assert.Contains("Nadia", await visitor.ReadAsync("/Dashboard"));
        Assert.DoesNotContain(app.Log.Lines, line => line.Text.Contains(email) || line.Text.Contains(code));
    }

    /// <summary>The buttons of the partner page lead to the form, also for somebody without an account.</summary>
    [Theory]
    [InlineData("restaurant")]
    [InlineData("activity")]
    [InlineData("guide")]
    [InlineData("events")]
    public async Task APartnerApplicationSurvivesSignUp(string type)
    {
        var (visitor, email) = (app.Visit(), $"partner-{Guid.NewGuid():N}@example.test");
        string Link(string html, string page) => WebUtility.HtmlDecode(Regex.Match(html, $"href=\"(/Account/{page}[^\"]*)\"").Groups[1].Value);

        Assert.Contains("<form id=\"chooseForm\" method=\"get\" action=\"/Partners/Choose\"", await visitor.ReadAsync("/Partners"));
        Assert.Contains($"name=\"type\" value=\"{type}\"", await visitor.ReadAsync("/Partners/Choose"));

        var asked = (await visitor.GetAsync($"/Partners/Apply?type={type}")).Headers.Location!;
        var login = await visitor.ReadAsync(asked.IsAbsoluteUri ? asked.PathAndQuery : asked.OriginalString);
        Assert.Contains("continue your partner application", login);
        var register = Link(login, "Register");
        Assert.Contains("returnUrl", register, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("returnUrl", Link(await visitor.ReadAsync(register), "Login"), StringComparison.OrdinalIgnoreCase);

        var back = $"/Partners/Apply?type={type}";
        var sent = await visitor.SendFormAsync(register, new()
        {
            ["FullName"] = "Partner Test", ["Email"] = email, ["Password"] = GatherWebApp.Password, ["ConfirmPassword"] = GatherWebApp.Password, ["returnUrl"] = back
        }, "/Account/Register");
        var verify = await visitor.ReadAsync(sent.Headers.Location!.OriginalString);
        Assert.Contains($"name=\"returnUrl\" value=\"{back}\"", WebUtility.HtmlDecode(verify));
        var token = Regex.Match(verify, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var code = Regex.Match(app.Mail.Sent.Last(mail => mail.To == email).Body, @"\d{6}").Value;
        var entered = await visitor.PostAsync("/Account/Verify", new FormUrlEncodedContent(code.Select(digit => KeyValuePair.Create("Digits", digit.ToString())).Concat(
        [
            new("Email", email), new("FullName", "Partner Test"), new("Password", GatherWebApp.Password), new("returnUrl", back), new("__RequestVerificationToken", token)
        ])));
        Assert.Equal(back, entered.Headers.Location!.OriginalString);
        Assert.Contains("id=\"applyForm\"", await visitor.ReadAsync(back));
    }

    [Theory]
    [InlineData("https://evil.example/", "/Dashboard")]
    [InlineData("//evil.example/", "/Dashboard")]
    [InlineData("/Rooms", "/Rooms")]
    public async Task SignInOnlyReturnsToAPageOfGather(string wanted, string expected)
    {
        var answer = await app.Visit().SendFormAsync("/Account/Login",
            new() { ["Email"] = Rami, ["Password"] = GatherWebApp.Password, ["returnUrl"] = wanted });
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.StartsWith(expected, answer.Headers.Location!.OriginalString);
    }

    // ---------- one Gather ----------

    [Fact]
    public async Task ARoomIsCreatedJoinedByLinkAndHiddenFromStrangers()
    {
        var (lina, rami, stranger) = (await app.SignInAsync(Lina), await app.SignInAsync(Rami), await app.SignInAsync("guide1@gather.demo"));
        var name = "Web test " + Guid.NewGuid().ToString("N")[..8];
        var day = DateTime.UtcNow.AddDays(20).ToString("yyyy-MM-dd");
        var made = await lina.SendFormAsync("/Rooms/Create", new() { ["Name"] = name, ["GatherType"] = "restaurant", ["City"] = "Amman", ["StartDate"] = day, ["EndDate"] = day, ["CoverColor"] = "#3347FF" });
        Assert.Equal(HttpStatusCode.Redirect, made.StatusCode);
        var room = await app.DataAsync(db => db.Rooms.AsNoTracking().SingleAsync(item => item.Name == name));

        Assert.Contains(name, await lina.ReadAsync($"/Rooms/Details/{room.Id}"));
        Assert.Equal(HttpStatusCode.NotFound, (await rami.GetAsync($"/Rooms/Details/{room.Id}")).StatusCode);

        Assert.Contains(name, await rami.ReadAsync($"/Rooms/Join?code={room.JoinCode}"));
        var joined = await rami.SendFormAsync($"/Rooms/Join?code={room.JoinCode}", new() { ["code"] = room.JoinCode }, "/Rooms/Join");
        Assert.Equal(HttpStatusCode.Redirect, joined.StatusCode);
        Assert.Contains(name, await rami.ReadAsync($"/Rooms/Details/{room.Id}"));

        foreach (var page in new[] { "Rooms/Details", "Preferences/Index", "Recommendations/Index", "Voting/Index", "FinalPlan/Index", "Rooms/Invite", "Memories/Gallery" })
            Assert.True((await stranger.GetAsync($"/{page}/{room.Id}")).StatusCode is HttpStatusCode.NotFound, page);
        Assert.DoesNotContain(app.Log.Lines, line => line.Text.Contains(room.JoinCode));
    }

    [Fact]
    public async Task APartnerReadsOneNotificationThenAll()
    {
        const string email = "restaurant-1@gather.demo";
        var partner = await app.SignInAsync(email);
        var ids = await app.DataAsync(async db =>
        {
            var mine = await db.Partners.SingleAsync(item => item.Owner.Email == email);
            var rows = new[] { "partner_notice", "partner_notice" }.Select(kind => new Notification { UserId = mine.OwnerId, PartnerId = mine.Id, Kind = kind, Title = "Test note", Detail = "Hello" }).ToArray();
            db.Notifications.AddRange(rows);
            await db.SaveChangesAsync();
            return rows.Select(row => row.Id).ToArray();
        });
        Task<bool> Read(int id) => app.DataAsync(db => db.Notifications.AnyAsync(row => row.Id == id && row.ReadAt != null));

        Assert.Equal(HttpStatusCode.Redirect, (await partner.SendFormAsync("/Workspace/Notices", [], $"/Workspace/ReadNotice/{ids[0]}")).StatusCode);
        Assert.True(await Read(ids[0]));
        Assert.False(await Read(ids[1]));
        Assert.Equal(HttpStatusCode.Redirect, (await partner.SendFormAsync("/Workspace/Notices", [], "/Workspace/ReadNotice")).StatusCode);
        Assert.True(await Read(ids[1]));
    }

    // ---------- health, errors and logs ----------

    [Fact]
    public async Task HealthAnswersOneWord()
    {
        var visitor = app.Visit();
        Assert.Equal("Healthy", await visitor.ReadAsync("/health/live"));
        Assert.Equal("Healthy", await visitor.ReadAsync("/health/ready"));
    }

    [Fact]
    public async Task AMissingPageKeepsItsStatusAndTheDesign()
    {
        var answer = await app.Visit().GetAsync("/no/such/page");
        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
        Assert.Contains("this page doesn’t exist", WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync()));
    }
}
