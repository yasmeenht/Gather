using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data;

/// <summary>
/// The Gather database. These classes own the schema: change a class or its configuration,
/// then add a migration. Identity provides Users, roles, claims, logins and tokens.
/// </summary>
public class GatherDbContext(DbContextOptions<GatherDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<int>, int>(options)
{
    // Accounts
    public DbSet<MailQuotaBucket> MailQuotaBuckets => Set<MailQuotaBucket>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<SavedPlace> SavedPlaces => Set<SavedPlace>();

    // Reference data
    public DbSet<City> Cities => Set<City>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<PreferenceOption> PreferenceOptions => Set<PreferenceOption>();
    public DbSet<OptionTag> OptionTags => Set<OptionTag>();

    // Places
    public DbSet<Place> Places => Set<Place>();
    public DbSet<GalleryPhoto> GalleryPhotos => Set<GalleryPhoto>();
    public DbSet<PlaceTag> PlaceTags => Set<PlaceTag>();

    // Rooms & preferences
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomMember> RoomMembers => Set<RoomMember>();
    public DbSet<Preference> Preferences => Set<Preference>();
    public DbSet<PreferenceSlot> PreferenceSlots => Set<PreferenceSlot>();
    public DbSet<PreferenceChoice> PreferenceChoices => Set<PreferenceChoice>();
    public DbSet<PreferenceWish> PreferenceWishes => Set<PreferenceWish>();

    // Matching & voting
    public DbSet<Recommendation> Recommendations => Set<Recommendation>();
    public DbSet<VoteRound> VoteRounds => Set<VoteRound>();
    public DbSet<VoteRoundOption> VoteRoundOptions => Set<VoteRoundOption>();
    public DbSet<Vote> Votes => Set<Vote>();

    // Partners
    public DbSet<PartnerApplication> PartnerApplications => Set<PartnerApplication>();
    public DbSet<ApplicationProof> ApplicationProofs => Set<ApplicationProof>();
    public DbSet<Partner> Partners => Set<Partner>();
    public DbSet<EventPackage> EventPackages => Set<EventPackage>();
    public DbSet<PartnerEvent> PartnerEvents => Set<PartnerEvent>();
    public DbSet<EventFeature> EventFeatures => Set<EventFeature>();
    public DbSet<EventSettings> EventSettings => Set<EventSettings>();
    public DbSet<EventStudio> EventStudios => Set<EventStudio>();
    public DbSet<EventProposal> EventProposals => Set<EventProposal>();
    public DbSet<PartnerSubscription> PartnerSubscriptions => Set<PartnerSubscription>();
    public DbSet<PartnerHour> PartnerHours => Set<PartnerHour>();
    public DbSet<PartnerClosedDay> PartnerClosedDays => Set<PartnerClosedDay>();
    public DbSet<PartnerSeatWindow> PartnerSeatWindows => Set<PartnerSeatWindow>();
    public DbSet<PartnerTag> PartnerTags => Set<PartnerTag>();
    public DbSet<PartnerDailyStat> PartnerDailyStats => Set<PartnerDailyStat>();

    // Listings
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<ListingTag> ListingTags => Set<ListingTag>();
    public DbSet<MenuCategory> MenuCategories => Set<MenuCategory>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<ActivitySession> ActivitySessions => Set<ActivitySession>();
    public DbSet<GroupOffer> GroupOffers => Set<GroupOffer>();
    public DbSet<GuidePlace> GuidePlaces => Set<GuidePlace>();
    public DbSet<TourPackage> TourPackages => Set<TourPackage>();
    public DbSet<TourStop> TourStops => Set<TourStop>();
    public DbSet<TourDeparture> TourDepartures => Set<TourDeparture>();
    public DbSet<PartnerService> PartnerServices => Set<PartnerService>();
    public DbSet<Promotion> Promotions => Set<Promotion>();

    // Requests & bookings
    public DbSet<PartnerRequest> PartnerRequests => Set<PartnerRequest>();
    public DbSet<RequestEvent> RequestEvents => Set<RequestEvent>();
    public DbSet<OfferItem> OfferItems => Set<OfferItem>();
    public DbSet<RequestMessage> RequestMessages => Set<RequestMessage>();
    public DbSet<SessionBooking> SessionBookings => Set<SessionBooking>();

    // Memories
    public DbSet<Album> Albums => Set<Album>();
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<PhotoTag> PhotoTags => Set<PhotoTag>();
    public DbSet<PhotoLike> PhotoLikes => Set<PhotoLike>();

    // Administration
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        KeepHistory();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        KeepHistory();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>The history of a request is only ever added to.</summary>
    private void KeepHistory()
    {
        if (ChangeTracker.Entries<RequestEvent>().Any(row => row.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Request history cannot be changed or deleted.");
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<IdentityRole<int>>(role =>
        {
            role.ToTable("roles");
            role.HasData(new IdentityRole<int> { Id = 1, Name = AppRoles.Admin, NormalizedName = "ADMIN", ConcurrencyStamp = "gather-admin-role" });
        });
        builder.Entity<IdentityUserRole<int>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<int>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<int>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<int>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<int>>().ToTable("role_claims");

        builder.Entity<MailQuotaBucket>(bucket =>
        {
            bucket.ToTable("mail_quota_buckets");
            bucket.HasKey(row => row.Key);
            bucket.Property(row => row.Key).HasMaxLength(80).IsUnicode(false);
            bucket.HasIndex(row => row.ExpiresAt);
        });
        builder.ApplyConfigurationsFromAssembly(typeof(GatherDbContext).Assembly);

        // C# uses PascalCase and the database uses snake_case: PasswordHash -> password_hash.
        foreach (var entity in builder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
                property.SetColumnName(ToSnakeCase(property.Name));
    }

    private static string ToSnakeCase(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + c : c.ToString())).ToLowerInvariant();
}
