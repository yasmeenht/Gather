using MasterpieceMVC.Data;
using MasterpieceMVC.Data.Seeding;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MasterpieceMVC.Tests;

public class AdminSeederTests
{
    private const string Email = "admin@example.test";
    private const string Password = "test-only-password";

    [Fact]
    public async Task Existing_user_is_not_promoted()
    {
        using var users = new FakeUsers { ExistingUser = new ApplicationUser { Email = Email } };

        await SeedAsync(users);

        Assert.Equal(Email, users.LookupEmail);
        Assert.Empty(users.Created);
        Assert.Empty(users.Promoted);
    }

    [Fact]
    public async Task Free_email_creates_one_admin_with_configured_password()
    {
        using var users = new FakeUsers();

        await SeedAsync(users);

        var created = Assert.Single(users.Created);
        Assert.Equal(Email, created.User.Email);
        Assert.Equal(Password, created.Password);
        var promoted = Assert.Single(users.Promoted);
        Assert.Same(created.User, promoted.User);
        Assert.Equal(AppRoles.Admin, promoted.Role);
    }

    [Fact]
    public async Task Existing_admin_skips_bootstrap()
    {
        using var users = new FakeUsers { HasAdmin = true };

        await SeedAsync(users);

        Assert.Null(users.LookupEmail);
        Assert.Empty(users.Created);
        Assert.Empty(users.Promoted);
    }

    [Theory]
    [InlineData(null, Password)]
    [InlineData(Email, null)]
    public async Task Missing_settings_skip_bootstrap(string? email, string? password)
    {
        using var users = new FakeUsers();

        await SeedAsync(users, email, password);

        Assert.Null(users.LookupEmail);
        Assert.Empty(users.Created);
        Assert.Empty(users.Promoted);
    }

    private static async Task SeedAsync(FakeUsers users, string? email = Email, string? password = Password)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["AdminSeed:Email"] = email;
        config["AdminSeed:Password"] = password;
        using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(config)
            .AddSingleton<UserManager<ApplicationUser>>(users)
            .BuildServiceProvider();

        await AdminSeeder.SeedAsync(services);
    }

    // Record Identity calls without connecting to a database.
    private sealed class FakeUsers : UserManager<ApplicationUser>
    {
        public FakeUsers() : base(
            new UserStore<ApplicationUser, IdentityRole<int>, GatherDbContext, int>(
                new GatherDbContext(new DbContextOptionsBuilder<GatherDbContext>().Options)),
            null!, null!, null!, null!, null!, null!, null!, null!) { }

        public bool HasAdmin { get; init; }
        public ApplicationUser? ExistingUser { get; init; }
        public string? LookupEmail { get; private set; }
        public List<(ApplicationUser User, string Password)> Created { get; } = [];
        public List<(ApplicationUser User, string Role)> Promoted { get; } = [];

        public override Task<IList<ApplicationUser>> GetUsersInRoleAsync(string roleName)
        {
            Assert.Equal(AppRoles.Admin, roleName);
            return Task.FromResult<IList<ApplicationUser>>(HasAdmin ? [new ApplicationUser()] : []);
        }

        public override Task<ApplicationUser?> FindByEmailAsync(string email)
        {
            LookupEmail = email;
            return Task.FromResult(ExistingUser);
        }

        public override Task<IdentityResult> CreateAsync(ApplicationUser user, string password)
        {
            Created.Add((user, password));
            return Task.FromResult(IdentityResult.Success);
        }

        public override Task<IdentityResult> AddToRoleAsync(ApplicationUser user, string role)
        {
            Promoted.Add((user, role));
            return Task.FromResult(IdentityResult.Success);
        }
    }
}
