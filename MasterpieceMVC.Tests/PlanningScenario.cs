using System.Data.Common;
using System.Security.Claims;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Email;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace MasterpieceMVC.Tests;

// Private, in-memory database per test. No application connection strings, migrations or network calls.
internal sealed class PlanningScenario : IDisposable
{
    private static int nextRoomId = 100;
    public const int Manager = 1, Member = 2, Third = 3;
    public static readonly DateOnly Day = new(2030, 5, 10);
    public GatherDbContext Db { get; }
    public RoomQueryService Rooms { get; }
    public VotingService Voting { get; }
    public RoomService Membership { get; }
    public PreferenceService Preferences { get; }
    public RecommendationService Recommendations { get; }
    public Room Room { get; }

    public PlanningScenario(bool pending = false, int places = 3, IOptionRanker? ranker = null)
    {
        var options = new DbContextOptionsBuilder<GatherDbContext>().UseSqlite("Data Source=:memory:")
            .AddInterceptors(new SqliteSyntax()).Options;
        Db = new GatherDbContext(options);
        Db.Database.OpenConnection();
        CreateTables();
        Room = new Room { Id = Interlocked.Increment(ref nextRoomId), Name = "Test", JoinCode = "TESTCODE", GatherType = "tourism", Stage = "prefs",
            StartDate = Day, EndDate = Day, CreatedBy = Manager };
        for (int id = 1; id <= 3; id++)
        {
            bool invited = pending && id == Third;
            Room.RoomMembers.Add(new RoomMember
            {
                User = new ApplicationUser { Id = id, FullName = $"Member {id}", Email = $"member{id}@example.test", EmailConfirmed = true },
                Role = id == Manager ? "manager" : "member", Status = invited ? "invited" : "joined",
                JoinedAt = invited ? null : DateTime.UtcNow
            });
        }
        Db.Rooms.Add(Room);
        for (int i = 1; i <= places; i++)
            Db.Places.Add(new Place { Name = $"Place {i}", Kind = "destination", Category = "Park", Status = "live", PriceFrom = 5 });
        Db.SaveChanges();
        Db.ChangeTracker.Clear();
        Voting = new VotingService(Db);
        Rooms = new RoomQueryService(Db, new TestEnvironment(), Voting);
        Membership = new RoomService(Db, Rooms, Mail, Microsoft.Extensions.Logging.Abstractions.NullLogger<RoomService>.Instance);
        Preferences = new PreferenceService(Db, null!); // No free-text wishes or external classification.
        Recommendations = new RecommendationService(Db, new CandidateService(Db), Rooms, ranker ?? new RuleRanker());
    }

    // Links are built from this synthetic public origin; mail is captured in memory.
    public static readonly PublicLinks Links = new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["App:PublicOrigin"] = "https://gather.example.test" }).Build(),
        new TestEnvironment());
    public CapturedMail Mail { get; } = new();

    public sealed class CapturedMail : IEmailSender
    {
        public List<(string To, string Subject, string Body)> Sent { get; } = [];
        public Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            Sent.Add((to, subject, htmlBody));
            return Task.CompletedTask;
        }
    }

    /// <summary>A request of this signed-in user.</summary>
    public static DefaultHttpContext RequestOf(int userId) => new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim(ClaimTypes.Name, "Member " + userId)], "Test"))
    };

    /// <summary>The real MVC controller, used by this signed-in user, with this scenario's database and services.</summary>
    public T Page<T>(int userId) where T : Controller
    {
        var services = new ServiceCollection().AddLogging().AddMemoryCache().AddOptions().AddSingleton(new HttpClient());
        foreach (var type in typeof(RoomService).Assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false, IsGenericType: false }
            && type.Namespace?.StartsWith("MasterpieceMVC.Services") == true))
            services.AddTransient(type);
        services.AddSingleton(Db).AddSingleton(Rooms).AddSingleton(Voting).AddSingleton(Membership).AddSingleton(Preferences)
            .AddSingleton(Recommendations).AddSingleton(Links).AddSingleton<IEmailSender>(Mail)
            .AddSingleton<IOptionRanker>(new RuleRanker()).AddSingleton<IWebHostEnvironment>(new TestEnvironment());

        var context = RequestOf(userId);
        context.RequestServices = services.BuildServiceProvider();
        var controller = ActivatorUtilities.CreateInstance<T>(context.RequestServices);
        controller.ControllerContext = new ControllerContext { HttpContext = context };
        controller.Url = new UrlHelper(new ActionContext(context, new RouteData(), new ActionDescriptor()));
        controller.TempData = new TempDataDictionary(context, new NoTempData());
        return controller;
    }

    private sealed class NoTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    public static PreferencesViewModel Answer(bool submit = true, int budget = 25) => new()
    {
        Budget = budget, Submit = submit, Slots = [new SlotInput { Date = Day, FromHour = 10, ToHour = 20 }]
    };

    public async Task SubmitAsync(params int[] users)
    {
        foreach (var id in users)
        {
            var result = await Preferences.SaveAsync(Room.Id, id, Answer());
            Assert.Equal(RoomOutcome.Ok, result.Outcome);
            Db.ChangeTracker.Clear();
        }
    }

    // Mirror only the columns needed by EF. SQL Server constraints and row locks need separate SQL Server tests.
    private void CreateTables()
    {
        foreach (var table in Db.Model.GetRelationalModel().Tables)
        {
            using var command = Db.Database.GetDbConnection().CreateCommand();
            var columns = table.Columns.Select(c => c.Name switch
            {
                "id" => "id INTEGER PRIMARY KEY",
                "row_version" => "row_version BLOB DEFAULT X'01'",
                "created_at" or "opened_at" or "updated_at" or "cast_at" => $"[{c.Name}] DEFAULT CURRENT_TIMESTAMP",
                _ when c.DefaultValue is string text => $"[{c.Name}] DEFAULT '{text.Replace("'", "''")}'",
                _ when c.DefaultValue is bool flag => $"[{c.Name}] DEFAULT {(flag ? 1 : 0)}",
                _ when c.DefaultValue != null => $"[{c.Name}] DEFAULT {c.DefaultValue}",
                _ when c.DefaultValueSql != null => $"[{c.Name}] DEFAULT CURRENT_TIMESTAMP",
                _ => $"[{c.Name}]"
            });
            command.CommandText = $"CREATE TABLE [{table.Name}] ({string.Join(", ", columns)})";
            command.ExecuteNonQuery();
        }
    }

    private sealed class SqliteSyntax : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken token = default)
        {
            command.CommandText = command.CommandText.Replace(" WITH (UPDLOCK, ROWLOCK)", "")
                .Replace(" WITH (UPDLOCK,HOLDLOCK)", "").Replace(" WITH (HOLDLOCK)", "")
                .Replace(" WITH (UPDLOCK)", "");
            if (command.CommandText.StartsWith("SELECT TOP (1)"))
                command.CommandText = command.CommandText.Replace("SELECT TOP (1)", "SELECT").TrimEnd() + " LIMIT 1";
            return ValueTask.FromResult(result);
        }
    }

    internal sealed class TestEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = FindWebRoot();
        public string ApplicationName { get; set; } = "Tests";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    // The web root next to this test project's source folder, wherever the tests were built to.
    private static string FindWebRoot([System.Runtime.CompilerServices.CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "MasterpieceMVC", "wwwroot"));

    public void Dispose() => Db.Dispose();
}
