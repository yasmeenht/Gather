using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Data;
using MasterpieceMVC.Data.Seeding;
using MasterpieceMVC.Middleware;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Email;
using MasterpieceMVC.Services.Health;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

if (args.Length > 0 && args[0] == LegacyHubPhotoCommand.Flag)
    return await LegacyHubPhotoCommand.RunAsync(args, Console.Out, Console.Error,
        Environment.GetEnvironmentVariable(LegacyHubPhotoCommand.ConnectionVariable));

var builder = WebApplication.CreateBuilder(args);

// Every POST, PUT and DELETE needs an antiforgery token.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add(new MasterpieceMVC.Helpers.DialogNeedsPage());
    MasterpieceMVC.Helpers.FormMessages.Use(options.ModelBindingMessageProvider);
    options.ModelMetadataDetailsProviders.Add(new MasterpieceMVC.Helpers.FormMessages());
});

builder.Services.AddScoped<MailQuota>();
builder.Services.AddScoped<WeeklyDigest>();
builder.Services.AddHostedService<WeeklyDigestWorker>();
builder.Services.AddScoped<RequestExpiry>();
builder.Services.AddHostedService<RequestExpiryWorker>();

builder.Services.AddDbContext<GatherDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Gather")
        ?? throw new InvalidOperationException("Connection string 'Gather' is missing.")));

builder.Services.AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        // The verification email carries a six-digit code, not a long link token.
        options.Tokens.EmailConfirmationTokenProvider = TokenOptions.DefaultEmailProvider;
        // Wrong verification codes count as failed attempts: five, then a ten-minute wait.
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddEntityFrameworkStores<GatherDbContext>()
    .AddSignInManager<GatherSignInManager>()
    .AddClaimsPrincipalFactory<GatherClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

// Re-check the signed-in user (security stamp and Status) every minute, so a suspended user's session ends.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.AddGatherHealth();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<ProfilePageService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Memories.PhotoService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Memories.AlbumService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Admin.AdminUserService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Admin.AdminRoomService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Admin.AdminPartnerModeration>();
builder.Services.AddScoped<MasterpieceMVC.Services.Admin.AdminPlaceService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Admin.ReportService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Admin.AdminDashboardService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Admin.SiteSettingsService>();
builder.Services.AddScoped<RoomQueryService>();
builder.Services.AddScoped<RoomService>();
builder.Services.AddSingleton<JitsiMeetings>();
builder.Services.AddScoped<PreferenceService>();
builder.Services.AddScoped<WishReader>();
builder.Services.AddScoped<WishService>();
builder.Services.AddScoped<PartnerApplicationService>();
builder.Services.AddScoped<SubscriptionService>();
builder.Services.AddScoped<HubService>();
builder.Services.AddScoped<RequestService>();
builder.Services.AddScoped<ConversationService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<EventProfileService>();
builder.Services.AddScoped<ListingService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<ReplanService>();
builder.Services.AddScoped<PortalService>();
builder.Services.AddScoped<InsightsService>();
builder.Services.AddScoped<PartnerCalendarService>();
builder.Services.AddScoped<PartnerSeatService>();
builder.Services.AddScoped<RequestListService>();
builder.Services.AddScoped<ViewCounter>();
builder.Services.AddScoped<CandidateService>();
builder.Services.AddScoped<RecommendationService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Tours.GuideChoiceService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Tours.TourService>();
// Event Studio. SignalR only says "look again"; every change and every check goes through the services.
builder.Services.AddSignalR();
builder.Services.AddSingleton<MasterpieceMVC.Services.Events.StudioSignal>();
builder.Services.AddScoped<MasterpieceMVC.Services.Events.StudioBasket>();
builder.Services.AddScoped<MasterpieceMVC.Services.Events.StudioService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Events.StudioViewService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Events.EventBriefService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Events.EventCoverage>();
builder.Services.AddOptions<AiOptions>().BindConfiguration("Ai")
    .Validate(options => options.AttemptSeconds > 0 && options.TotalSeconds > 0, "AI timeouts must be positive.");
builder.Services.AddOptions<MatchingOptions>().BindConfiguration("Matching").Validate(options => options.Scoring is 1 or 2, "Matching:Scoring must be 1 or 2.");
builder.Services.AddScoped<AiTextClient>();
builder.Services.AddSingleton<AiQuota>();
builder.Services.AddScoped<PlanSentenceReader>();
builder.Services.AddScoped<MemoryRecapWriter>();
builder.Services.AddScoped<MasterpieceMVC.Services.Memories.MemoriesPageService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Admin.ReportTriage>();
builder.Services.AddScoped<MasterpieceMVC.Services.Partners.DescribeSearch>();
builder.Services.AddScoped<MasterpieceMVC.Services.Admin.AiHealthService>();
builder.Services.AddScoped<PlanBriefService>();
builder.Services.AddScoped<CompromiseWriter>();
builder.Services.AddScoped<CompromiseService>();
builder.Services.AddScoped<MasterpieceMVC.Services.Partners.ListingDraftWriter>();
builder.Services.AddHttpClient<AiChatClient>(client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddScoped<VotingService>();
builder.Services.AddScoped<FinalPlanService>();
builder.Services.AddScoped<ProviderQueryService>();
// What the Razor pages need: room types and photos, the visible partners, and one service per page.
builder.Services.AddSingleton<DesignCatalog>();
builder.Services.AddScoped<ProviderCatalog>();
builder.Services.AddScoped<ProviderDetailsService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<RoomsPageService>();
builder.Services.AddScoped<DiscoveryService>();
builder.Services.AddScoped<PlanPageService>();
builder.Services.AddScoped<PreferencesPageService>();
builder.Services.AddScoped<FinalPlanPageService>();
builder.Services.AddScoped<ReservationPageService>();
builder.Services.AddScoped<VotingPageService>();
builder.Services.AddScoped<RecommendationsPageService>();
// Email and transport security (X05): Development captures mail in App_Data/mail; every other environment
// needs App:PublicOrigin and SMTP settings, or the app refuses to start.
builder.Services.AddGatherSecurity(builder.Configuration, builder.Environment);

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/error/403";
    // A form sent by gather-forms.js gets a status code here, so the script can open the login page itself.
    options.Events.OnRedirectToLogin = context => RedirectOrStatus(context, StatusCodes.Status401Unauthorized);
    options.Events.OnRedirectToAccessDenied = context => RedirectOrStatus(context, StatusCodes.Status403Forbidden);
});

static Task RedirectOrStatus(RedirectContext<CookieAuthenticationOptions> context, int status)
{
    if (context.Request.Headers.XRequestedWith == "XMLHttpRequest")
        context.Response.StatusCode = status;
    else
        context.Response.Redirect(context.RedirectUri);
    return Task.CompletedTask;
}

var app = builder.Build();
app.UseMiddleware<FinishStartedPages>();
app.UseGatherHeaders();
app.UseGatherHealth();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
    // Only the configured host, HTTPS for writes, HTTP GET/HEAD redirected to HTTPS.
    app.UseGatherTransport();
}

app.UseMiddleware<RequestLog>();
// Show the designed error page and keep the real status code.
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseWhen(context => PublicFiles.MayServe(context.Request.Path),
    branch => branch.UseStaticFiles());
app.UseRouting();
app.UseAuthentication();
// After authentication so a current admin can still work while the site is paused (X06).
app.UseMiddleware<MaintenanceMiddleware>();
app.UseAuthorization();

app.MapHub<MasterpieceMVC.Services.Events.StudioHub>("/live/studio");
app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

await AdminSeeder.SeedAsync(app.Services);

// dotnet run --project MasterpieceMVC -- --import-demo-providers : import, then exit without starting the server.
if (args.Contains(DemoProviderImporter.Flag))
{
    if (!app.Environment.IsDevelopment())
    {
        Console.Error.WriteLine("The demo provider import runs only in Development.");
        return 1;
    }
    await DemoProviderImporter.RunAsync(app.Services, app.Environment.ContentRootPath);
    return 0;
}

// dotnet run --project MasterpieceMVC -- --open-demo-partners : give the example partners Demo:Password, then exit.
if (args.Contains(DemoPartnerAccess.Flag))
{
    if (!app.Environment.IsDevelopment())
    {
        Console.Error.WriteLine("The example partners can be opened only in Development.");
        return 1;
    }
    await DemoPartnerAccess.RunAsync(app.Services);
    return 0;
}

// dotnet run --project MasterpieceMVC -- --seed-history : a year of invented history for the example partners (Development only, needs Demo:Password), then exit.
if (args.Contains(DemoHistory.Flag))
{
    if (!app.Environment.IsDevelopment())
    {
        Console.Error.WriteLine("The example history is only for Development.");
        return 1;
    }
    await DemoHistory.RunAsync(app.Services);
    return 0;
}

// dotnet run --project MasterpieceMVC -- --seed-demo : prepare the demo rooms (Development only, needs Demo:Password
// in user-secrets), then exit without starting the server. Never runs on a normal start.
if (args.Contains(DemoDataSeeder.Flag))
{
    await DemoDataSeeder.SeedAsync(app.Services, args);
    return 0;
}

app.Run();
return 0;
