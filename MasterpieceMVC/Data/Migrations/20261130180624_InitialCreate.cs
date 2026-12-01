using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cities",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    region = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cities", x => x.id);
                    table.CheckConstraint("CK_cities_region", "[region] IN ('north', 'central', 'south')");
                });

            migrationBuilder.CreateTable(
                name: "preference_options",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    gather_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    question = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    allows_many = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    label = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    sort_order = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_preference_options", x => x.id);
                    table.CheckConstraint("CK_preference_options_gather_type", "[gather_type] IN ('restaurant', 'activity', 'tourism', 'other')");
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    normalized_name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    concurrency_stamp = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tags",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    is_system = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tags", x => x.id);
                    table.CheckConstraint("CK_tags_kind", "[kind] IN ('cuisine', 'dietary', 'atmosphere', 'setting', 'activity', 'intensity', 'theme', 'language', 'occasion', 'expertise', 'detail')");
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    full_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    handle = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "active"),
                    city_id = table.Column<int>(type: "int", nullable: true),
                    bio = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    avatar_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    interests = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    push_enabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    email_my_turn = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    show_in_suggestions = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    plan_code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "free"),
                    plus_until = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    plus_interest_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    user_name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    normalized_user_name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    normalized_email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    email_confirmed = table.Column<bool>(type: "bit", nullable: false),
                    password_hash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    security_stamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    concurrency_stamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    phone_number = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    phone_number_confirmed = table.Column<bool>(type: "bit", nullable: false),
                    two_factor_enabled = table.Column<bool>(type: "bit", nullable: false),
                    lockout_end = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    lockout_enabled = table.Column<bool>(type: "bit", nullable: false),
                    access_failed_count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                    table.CheckConstraint("CK_users_interests_json", "ISJSON(interests) = 1");
                    table.CheckConstraint("CK_users_plan_code", "[plan_code] IN ('free', 'plus')");
                    table.CheckConstraint("CK_users_status", "[status] IN ('active', 'inactive', 'suspended')");
                    table.ForeignKey(
                        name: "FK_users_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "role_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    role_id = table.Column<int>(type: "int", nullable: false),
                    claim_type = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    claim_value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_claims", x => x.id);
                    table.ForeignKey(
                        name: "FK_role_claims_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "option_tags",
                columns: table => new
                {
                    option_id = table.Column<int>(type: "int", nullable: false),
                    tag_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_option_tags", x => new { x.option_id, x.tag_id });
                    table.ForeignKey(
                        name: "FK_option_tags_option_id",
                        column: x => x.option_id,
                        principalTable: "preference_options",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_option_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "tags",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "partner_applications",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: true),
                    partner_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                    owner_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    business_name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    phone = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    whatsapp = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    city_id = table.Column<int>(type: "int", nullable: false),
                    area = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    street_address = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    map_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    price_range = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    group_size = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    answers = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    consented_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    submitted_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    decision_reason = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    reviewed_by = table.Column<int>(type: "int", nullable: true),
                    reviewed_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partner_applications", x => x.id);
                    table.CheckConstraint("CK_partner_applications_answers_json", "ISJSON(answers) = 1");
                    table.CheckConstraint("CK_partner_applications_business_location", "partner_type = 'guide' OR (area IS NOT NULL AND map_url IS NOT NULL)");
                    table.CheckConstraint("CK_partner_applications_decided", "status = 'pending' OR (reviewed_by IS NOT NULL AND reviewed_at IS NOT NULL)");
                    table.CheckConstraint("CK_partner_applications_group_size", "[group_size] IN ('up_to_6', '7_to_15', '16_plus')");
                    table.CheckConstraint("CK_partner_applications_guide_whatsapp", "partner_type <> 'guide' OR whatsapp IS NOT NULL");
                    table.CheckConstraint("CK_partner_applications_partner_type", "[partner_type] IN ('restaurant', 'activity', 'guide', 'events')");
                    table.CheckConstraint("CK_partner_applications_price_range", "[price_range] IN ('low', 'medium', 'high')");
                    table.CheckConstraint("CK_partner_applications_reject_reason", "status <> 'rejected' OR decision_reason IS NOT NULL");
                    table.CheckConstraint("CK_partner_applications_status", "[status] IN ('pending', 'approved', 'rejected')");
                    table.ForeignKey(
                        name: "FK_partner_applications_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partner_applications_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partner_applications_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "places",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "venue"),
                    category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    city_id = table.Column<int>(type: "int", nullable: true),
                    area = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: false),
                    latitude = table.Column<decimal>(type: "decimal(9,6)", nullable: true),
                    longitude = table.Column<decimal>(type: "decimal(9,6)", nullable: true),
                    price_label = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    price_from = table.Column<decimal>(type: "decimal(10,2)", nullable: true),
                    website_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    reservation_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    rating = table.Column<decimal>(type: "decimal(2,1)", nullable: true),
                    rating_count = table.Column<int>(type: "int", nullable: true),
                    town_section = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "review"),
                    added_by = table.Column<int>(type: "int", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_places", x => x.id);
                    table.CheckConstraint("CK_places_kind", "[kind] IN ('destination', 'venue')");
                    table.CheckConstraint("CK_places_pin", "latitude BETWEEN -90 AND 90 AND longitude BETWEEN -180 AND 180");
                    table.CheckConstraint("CK_places_rating", "rating BETWEEN 0 AND 5");
                    table.CheckConstraint("CK_places_status", "[status] IN ('review', 'live', 'hidden')");
                    table.CheckConstraint("CK_places_town_section", "[town_section] IN ('local_favorites', 'things_to_do', 'cultural_spots', 'meeting_places')");
                    table.ForeignKey(
                        name: "FK_places_added_by",
                        column: x => x.added_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_places_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "rooms",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    join_code = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false),
                    created_by = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    gather_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    note = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: true),
                    cover_color = table.Column<string>(type: "char(7)", maxLength: 7, nullable: false, defaultValue: "#3347FF"),
                    city_id = table.Column<int>(type: "int", nullable: true),
                    region = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    area = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    stage = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "setup"),
                    moderation = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "active"),
                    wants_guide = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    occasion_id = table.Column<int>(type: "int", nullable: true),
                    event_budget = table.Column<decimal>(type: "decimal(10,2)", nullable: true),
                    guest_count = table.Column<short>(type: "smallint", nullable: true),
                    planning_stage = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    support = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    meeting_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    meeting_link = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    meeting_by = table.Column<int>(type: "int", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    completed_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rooms", x => x.id);
                    table.CheckConstraint("CK_rooms_dates", "end_date >= start_date");
                    table.CheckConstraint("CK_rooms_done", "stage <> 'done' OR completed_at IS NOT NULL");
                    table.CheckConstraint("CK_rooms_event_brief", "(occasion_id IS NULL AND event_budget IS NULL) OR (gather_type = 'other' AND occasion_id IS NOT NULL AND event_budget IS NOT NULL)");
                    table.CheckConstraint("CK_rooms_event_values", "event_budget > 0 AND guest_count BETWEEN 1 AND 100");
                    table.CheckConstraint("CK_rooms_gather_type", "[gather_type] IN ('restaurant', 'activity', 'tourism', 'other')");
                    table.CheckConstraint("CK_rooms_meeting", "(meeting_at IS NULL AND meeting_link IS NULL AND meeting_by IS NULL) OR (meeting_at IS NOT NULL AND meeting_by IS NOT NULL AND meeting_link IS NOT NULL AND meeting_link LIKE 'https://%')");
                    table.CheckConstraint("CK_rooms_moderation", "[moderation] IN ('active', 'suspended')");
                    table.CheckConstraint("CK_rooms_planning_stage", "[planning_stage] IN ('scratch', 'venue_chosen', 'finishing')");
                    table.CheckConstraint("CK_rooms_region", "[region] IN ('north', 'central', 'south')");
                    table.CheckConstraint("CK_rooms_stage", "[stage] IN ('setup', 'prefs', 'recs', 'vote', 'final', 'done')");
                    table.CheckConstraint("CK_rooms_support", "[support] IN ('full', 'venue_setup', 'decorations', 'space_only')");
                    table.ForeignKey(
                        name: "FK_rooms_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_rooms_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_rooms_meeting_by",
                        column: x => x.meeting_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_rooms_occasion_id",
                        column: x => x.occasion_id,
                        principalTable: "tags",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "site_settings",
                columns: table => new
                {
                    settings_id = table.Column<byte>(type: "tinyint", nullable: false),
                    site_name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false, defaultValue: "Gather"),
                    contact_email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    logo_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    primary_color = table.Column<string>(type: "char(7)", maxLength: 7, nullable: false, defaultValue: "#3347FF"),
                    secondary_color = table.Column<string>(type: "char(7)", maxLength: 7, nullable: false, defaultValue: "#FFE17A"),
                    hero_title = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    hero_description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    hero_image_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    section_text = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    feature_text = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    free_room_limit = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)2),
                    plus_price = table.Column<decimal>(type: "decimal(10,2)", nullable: true),
                    max_participants = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)20),
                    maintenance_mode = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    signups_open = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    require_verification = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    galleries_on = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    meetings_on = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    review_new_places = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    photo_reporting_on = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    sealed_voting = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    weekly_digest = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    updated_by = table.Column<int>(type: "int", nullable: true),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_site_settings", x => x.settings_id);
                    table.CheckConstraint("CK_site_settings_participants", "max_participants >= 2");
                    table.CheckConstraint("CK_site_settings_plans", "free_room_limit >= 0 AND (plus_price IS NULL OR plus_price >= 0)");
                    table.CheckConstraint("CK_site_settings_single_row", "settings_id = 1");
                    table.ForeignKey(
                        name: "FK_site_settings_updated_by",
                        column: x => x.updated_by,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "user_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    claim_type = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    claim_value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_claims", x => x.id);
                    table.ForeignKey(
                        name: "FK_user_claims_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_logins",
                columns: table => new
                {
                    login_provider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    provider_key = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    provider_display_name = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    user_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_logins", x => new { x.login_provider, x.provider_key });
                    table.ForeignKey(
                        name: "FK_user_logins_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_roles",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    role_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_roles", x => new { x.user_id, x.role_id });
                    table.ForeignKey(
                        name: "FK_user_roles_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_roles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_tokens",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    login_provider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_tokens", x => new { x.user_id, x.login_provider, x.name });
                    table.ForeignKey(
                        name: "FK_user_tokens_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "application_proofs",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    application_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    text_value = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    file_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    file_path = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    size_bytes = table.Column<int>(type: "int", nullable: true),
                    uploaded_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_application_proofs", x => x.id);
                    table.CheckConstraint("CK_application_proofs_has_value", "text_value IS NOT NULL OR file_path IS NOT NULL");
                    table.CheckConstraint("CK_application_proofs_kind", "[kind] IN ('registration', 'permit', 'license', 'insurance', 'authority', 'portfolio')");
                    table.CheckConstraint("CK_application_proofs_size", "size_bytes BETWEEN 1 AND 1048576");
                    table.ForeignKey(
                        name: "FK_application_proofs_application_id",
                        column: x => x.application_id,
                        principalTable: "partner_applications",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "partners",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    application_id = table.Column<int>(type: "int", nullable: false),
                    owner_id = table.Column<int>(type: "int", nullable: false),
                    partner_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "active"),
                    suspension_reason = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    is_published = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    setup_step = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    setup_done_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    tagline = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    price_range = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    city_id = table.Column<int>(type: "int", nullable: false),
                    area = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    street_address = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    landmark = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    map_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    latitude = table.Column<decimal>(type: "decimal(9,6)", nullable: true),
                    longitude = table.Column<decimal>(type: "decimal(9,6)", nullable: true),
                    email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    phone = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    whatsapp = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    experience_years = table.Column<byte>(type: "tinyint", nullable: true),
                    min_group = table.Column<short>(type: "smallint", nullable: true),
                    max_group = table.Column<short>(type: "smallint", nullable: true),
                    total_seats = table.Column<short>(type: "smallint", nullable: true),
                    email_alerts = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    auto_reply = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    show_prices = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    accept_groups = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    booking_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partners", x => x.id);
                    table.CheckConstraint("CK_partners_group", "min_group >= 1 AND max_group >= min_group");
                    table.CheckConstraint("CK_partners_partner_type", "[partner_type] IN ('restaurant', 'activity', 'guide', 'events')");
                    table.CheckConstraint("CK_partners_pin", "latitude BETWEEN -90 AND 90 AND longitude BETWEEN -180 AND 180");
                    table.CheckConstraint("CK_partners_price_range", "[price_range] IN ('low', 'medium', 'high')");
                    table.CheckConstraint("CK_partners_publish_ready", "is_published = 0 OR setup_done_at IS NOT NULL");
                    table.CheckConstraint("CK_partners_seats", "total_seats >= max_group");
                    table.CheckConstraint("CK_partners_status", "[status] IN ('active', 'suspended')");
                    table.CheckConstraint("CK_partners_suspended_hidden", "status = 'active' OR is_published = 0");
                    table.CheckConstraint("CK_partners_suspended_reason", "status = 'active' OR suspension_reason IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_partners_application_id",
                        column: x => x.application_id,
                        principalTable: "partner_applications",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partners_city_id",
                        column: x => x.city_id,
                        principalTable: "cities",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partners_owner_id",
                        column: x => x.owner_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "place_tags",
                columns: table => new
                {
                    place_id = table.Column<int>(type: "int", nullable: false),
                    tag_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_place_tags", x => new { x.place_id, x.tag_id });
                    table.ForeignKey(
                        name: "FK_place_tags_place_id",
                        column: x => x.place_id,
                        principalTable: "places",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_place_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "tags",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "saved_places",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    place_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_saved_places", x => new { x.user_id, x.place_id });
                    table.ForeignKey(
                        name: "FK_saved_places_place_id",
                        column: x => x.place_id,
                        principalTable: "places",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_saved_places_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "albums",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    room_id = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    sticky_note = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: true),
                    theme = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "scrapbook"),
                    layout = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "scrap"),
                    background = table.Column<string>(type: "char(7)", maxLength: 7, nullable: false, defaultValue: "#F5EEDF"),
                    accent = table.Column<string>(type: "char(7)", maxLength: 7, nullable: false, defaultValue: "#FF6A4D"),
                    texture = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "paper"),
                    frame = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "pola"),
                    show_tape = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    show_pins = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    show_doodles = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    show_extras = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_albums", x => x.id);
                    table.CheckConstraint("CK_albums_frame", "[frame] IN ('pola', 'print', 'bare')");
                    table.CheckConstraint("CK_albums_layout", "[layout] IN ('scrap', 'collage', 'polaroid', 'wall')");
                    table.CheckConstraint("CK_albums_texture", "[texture] IN ('paper', 'dots', 'grid', 'lines', 'stars', 'none')");
                    table.CheckConstraint("CK_albums_theme", "[theme] IN ('scrapbook', 'sunny', 'lilac', 'midnight', 'garden', 'cobalt')");
                    table.ForeignKey(
                        name: "FK_albums_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "room_members",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    room_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: true),
                    email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    role = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "member"),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "invited"),
                    invited_by = table.Column<int>(type: "int", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    joined_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_room_members", x => x.id);
                    table.UniqueConstraint("UQ_room_members_id_room_id", x => new { x.id, x.room_id });
                    table.CheckConstraint("CK_room_members_joined", "status <> 'joined' OR (joined_at IS NOT NULL AND user_id IS NOT NULL)");
                    table.CheckConstraint("CK_room_members_role", "[role] IN ('manager', 'member')");
                    table.CheckConstraint("CK_room_members_status", "[status] IN ('invited', 'joined', 'declined', 'revoked')");
                    table.CheckConstraint("CK_room_members_who", "user_id IS NOT NULL OR email IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_room_members_invited_by",
                        column: x => x.invited_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_room_members_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_room_members_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "vote_rounds",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    room_id = table.Column<int>(type: "int", nullable: false),
                    round_no = table.Column<byte>(type: "tinyint", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "open"),
                    opened_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    closed_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vote_rounds", x => x.id);
                    table.UniqueConstraint("UQ_vote_rounds_id_room_id", x => new { x.id, x.room_id });
                    table.CheckConstraint("CK_vote_rounds_status", "[status] IN ('open', 'tied', 'decided', 'reset')");
                    table.ForeignKey(
                        name: "FK_vote_rounds_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "gallery_photos",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    place_id = table.Column<int>(type: "int", nullable: true),
                    partner_id = table.Column<int>(type: "int", nullable: true),
                    url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    scene = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    palette = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    caption = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    is_cover = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    sort_order = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gallery_photos", x => x.id);
                    table.CheckConstraint("CK_gallery_photos_has_image", "url IS NOT NULL OR scene IS NOT NULL");
                    table.CheckConstraint("CK_gallery_photos_one_owner", "(place_id IS NULL AND partner_id IS NOT NULL) OR (place_id IS NOT NULL AND partner_id IS NULL)");
                    table.ForeignKey(
                        name: "FK_gallery_photos_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_gallery_photos_place_id",
                        column: x => x.place_id,
                        principalTable: "places",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "listings",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    moderation = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "visible"),
                    hidden_reason = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    moderated_by = table.Column<int>(type: "int", nullable: true),
                    review_requested_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_listings", x => x.id);
                    table.UniqueConstraint("UQ_listings_id_partner_id", x => new { x.id, x.partner_id });
                    table.CheckConstraint("CK_listings_kind", "[kind] IN ('menu_item', 'activity', 'offer', 'guide_place', 'service')");
                    table.CheckConstraint("CK_listings_moderation", "[moderation] IN ('visible', 'hidden')");
                    table.CheckConstraint("CK_listings_reason", "moderation = 'visible' OR hidden_reason IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_listings_moderated_by",
                        column: x => x.moderated_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_listings_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "menu_categories",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    sort_order = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_menu_categories", x => x.id);
                    table.UniqueConstraint("UQ_menu_categories_id_partner_id", x => new { x.id, x.partner_id });
                    table.ForeignKey(
                        name: "FK_menu_categories_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "partner_daily_stats",
                columns: table => new
                {
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    stat_date = table.Column<DateOnly>(type: "date", nullable: false),
                    profile_views = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    listing_opens = table.Column<int>(type: "int", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partner_daily_stats", x => new { x.partner_id, x.stat_date });
                    table.ForeignKey(
                        name: "FK_partner_daily_stats_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "partner_hours",
                columns: table => new
                {
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    weekday = table.Column<byte>(type: "tinyint", nullable: false),
                    is_closed = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    opens_at = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    closes_at = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    rooftop_opens_at = table.Column<TimeOnly>(type: "time(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partner_hours", x => new { x.partner_id, x.weekday });
                    table.CheckConstraint("CK_partner_hours_open_times", "is_closed = 1 OR (opens_at IS NOT NULL AND closes_at IS NOT NULL AND opens_at <> closes_at)");
                    table.CheckConstraint("CK_partner_hours_weekday", "weekday BETWEEN 0 AND 6");
                    table.ForeignKey(
                        name: "FK_partner_hours_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "partner_tags",
                columns: table => new
                {
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    tag_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partner_tags", x => new { x.partner_id, x.tag_id });
                    table.ForeignKey(
                        name: "FK_partner_tags_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partner_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "tags",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "photos",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    album_id = table.Column<int>(type: "int", nullable: true),
                    source_photo_id = table.Column<int>(type: "int", nullable: true),
                    url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    caption = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    location = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    aspect_ratio = table.Column<decimal>(type: "decimal(5,3)", nullable: true),
                    rotation = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    size = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "m"),
                    look = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "none"),
                    sort_order = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    removed_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_photos", x => x.id);
                    table.CheckConstraint("CK_photos_look", "[look] IN ('none', 'warm', 'fade', 'bw', 'pop')");
                    table.CheckConstraint("CK_photos_shared", "source_photo_id IS NULL OR album_id IS NOT NULL");
                    table.CheckConstraint("CK_photos_size", "[size] IN ('s', 'm', 'l')");
                    table.CheckConstraint("CK_photos_tilt", "rotation BETWEEN -14 AND 14");
                    table.ForeignKey(
                        name: "FK_photos_album_id",
                        column: x => x.album_id,
                        principalTable: "albums",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_photos_source_photo_id",
                        column: x => x.source_photo_id,
                        principalTable: "photos",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_photos_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "preferences",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    member_id = table.Column<int>(type: "int", nullable: false),
                    budget = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    area = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    region = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    max_distance = table.Column<short>(type: "smallint", nullable: true),
                    distance_unit = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "km"),
                    details = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    limits = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    wants_guide = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    submitted_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_preferences", x => x.id);
                    table.CheckConstraint("CK_preferences_budget", "budget > 0");
                    table.CheckConstraint("CK_preferences_distance", "max_distance > 0");
                    table.CheckConstraint("CK_preferences_distance_unit", "[distance_unit] IN ('km', 'minutes')");
                    table.CheckConstraint("CK_preferences_limits_json", "ISJSON(limits) = 1");
                    table.CheckConstraint("CK_preferences_region", "[region] IN ('north', 'central', 'south')");
                    table.ForeignKey(
                        name: "FK_preferences_member_id",
                        column: x => x.member_id,
                        principalTable: "room_members",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "activities",
                columns: table => new
                {
                    listing_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    price = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    duration_minutes = table.Column<short>(type: "smallint", nullable: false),
                    min_group = table.Column<short>(type: "smallint", nullable: false),
                    max_group = table.Column<short>(type: "smallint", nullable: false),
                    min_age = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    visit_mode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "ask_first"),
                    photo_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "active")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activities", x => x.listing_id);
                    table.CheckConstraint("CK_activities_status", "[status] IN ('active', 'paused')");
                    table.CheckConstraint("CK_activities_values", "price >= 0 AND duration_minutes > 0 AND min_group >= 1 AND max_group >= min_group");
                    table.CheckConstraint("CK_activities_visit_mode", "[visit_mode] IN ('walk_in', 'ask_first', 'scheduled')");
                    table.ForeignKey(
                        name: "FK_activities_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "guide_places",
                columns: table => new
                {
                    listing_id = table.Column<int>(type: "int", nullable: false),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    place_id = table.Column<int>(type: "int", nullable: false),
                    rate = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    rate_unit = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "session"),
                    duration_hours = table.Column<decimal>(type: "decimal(4,1)", nullable: true),
                    notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    offer_text = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guide_places", x => x.listing_id);
                    table.CheckConstraint("CK_guide_places_rate_unit", "[rate_unit] IN ('hour', 'session', 'group')");
                    table.CheckConstraint("CK_guide_places_values", "rate > 0 AND duration_hours > 0");
                    table.ForeignKey(
                        name: "FK_guide_places_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_guide_places_listing_id_partner_id",
                        columns: x => new { x.listing_id, x.partner_id },
                        principalTable: "listings",
                        principalColumns: new[] { "id", "partner_id" });
                    table.ForeignKey(
                        name: "FK_guide_places_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_guide_places_place_id",
                        column: x => x.place_id,
                        principalTable: "places",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "listing_tags",
                columns: table => new
                {
                    listing_id = table.Column<int>(type: "int", nullable: false),
                    tag_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_listing_tags", x => new { x.listing_id, x.tag_id });
                    table.ForeignKey(
                        name: "FK_listing_tags_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_listing_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "tags",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "partner_services",
                columns: table => new
                {
                    listing_id = table.Column<int>(type: "int", nullable: false),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    coverage_area = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    scope = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    pricing = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    availability = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    is_active = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partner_services", x => x.listing_id);
                    table.ForeignKey(
                        name: "FK_partner_services_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partner_services_listing_id_partner_id",
                        columns: x => new { x.listing_id, x.partner_id },
                        principalTable: "listings",
                        principalColumns: new[] { "id", "partner_id" });
                    table.ForeignKey(
                        name: "FK_partner_services_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "promotions",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    listing_id = table.Column<int>(type: "int", nullable: false),
                    days = table.Column<short>(type: "smallint", nullable: false),
                    placement = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    price = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                    reason = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    reviewed_by = table.Column<int>(type: "int", nullable: true),
                    starts_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    ends_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_promotions", x => x.id);
                    table.CheckConstraint("CK_promotions_days", "days IN (7, 14, 30) AND price >= 0");
                    table.CheckConstraint("CK_promotions_placement", "[placement] IN ('group_plans', 'home_spotlight')");
                    table.CheckConstraint("CK_promotions_reason", "status NOT IN ('rejected', 'ended') OR reason IS NOT NULL");
                    table.CheckConstraint("CK_promotions_status", "[status] IN ('pending', 'approved', 'rejected', 'ended')");
                    table.ForeignKey(
                        name: "FK_promotions_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_promotions_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "menu_items",
                columns: table => new
                {
                    listing_id = table.Column<int>(type: "int", nullable: false),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    category_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    price = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    photo_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    is_popular = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    is_sold_out = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_menu_items", x => x.listing_id);
                    table.UniqueConstraint("UQ_menu_items_listing_id_partner_id", x => new { x.listing_id, x.partner_id });
                    table.CheckConstraint("CK_menu_items_price", "price > 0");
                    table.ForeignKey(
                        name: "FK_menu_items_category_id",
                        column: x => x.category_id,
                        principalTable: "menu_categories",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_menu_items_category_id_partner_id",
                        columns: x => new { x.category_id, x.partner_id },
                        principalTable: "menu_categories",
                        principalColumns: new[] { "id", "partner_id" });
                    table.ForeignKey(
                        name: "FK_menu_items_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_menu_items_listing_id_partner_id",
                        columns: x => new { x.listing_id, x.partner_id },
                        principalTable: "listings",
                        principalColumns: new[] { "id", "partner_id" });
                    table.ForeignKey(
                        name: "FK_menu_items_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "photo_likes",
                columns: table => new
                {
                    photo_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_photo_likes", x => new { x.photo_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_photo_likes_photo_id",
                        column: x => x.photo_id,
                        principalTable: "photos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_photo_likes_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "photo_tags",
                columns: table => new
                {
                    photo_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_photo_tags", x => new { x.photo_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_photo_tags_photo_id",
                        column: x => x.photo_id,
                        principalTable: "photos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_photo_tags_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "reports",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    reporter_id = table.Column<int>(type: "int", nullable: false),
                    photo_id = table.Column<int>(type: "int", nullable: true),
                    room_id = table.Column<int>(type: "int", nullable: true),
                    listing_id = table.Column<int>(type: "int", nullable: true),
                    reason = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    context = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "open"),
                    reviewed_by = table.Column<int>(type: "int", nullable: true),
                    reviewed_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reports", x => x.id);
                    table.CheckConstraint("CK_reports_one_target", "(CASE WHEN photo_id IS NULL THEN 0 ELSE 1 END + CASE WHEN room_id IS NULL THEN 0 ELSE 1 END + CASE WHEN listing_id IS NULL THEN 0 ELSE 1 END) = 1");
                    table.CheckConstraint("CK_reports_reason", "[reason] IN ('no_permission', 'inappropriate', 'harassment', 'spam', 'other')");
                    table.CheckConstraint("CK_reports_reviewed", "status = 'open' OR (reviewed_by IS NOT NULL AND reviewed_at IS NOT NULL)");
                    table.CheckConstraint("CK_reports_status", "[status] IN ('open', 'dismissed', 'removed')");
                    table.ForeignKey(
                        name: "FK_reports_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_reports_photo_id",
                        column: x => x.photo_id,
                        principalTable: "photos",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_reports_reporter_id",
                        column: x => x.reporter_id,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_reports_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_reports_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "preference_choices",
                columns: table => new
                {
                    preference_id = table.Column<int>(type: "int", nullable: false),
                    option_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_preference_choices", x => new { x.preference_id, x.option_id });
                    table.ForeignKey(
                        name: "FK_preference_choices_option_id",
                        column: x => x.option_id,
                        principalTable: "preference_options",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_preference_choices_preference_id",
                        column: x => x.preference_id,
                        principalTable: "preferences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "preference_slots",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    preference_id = table.Column<int>(type: "int", nullable: false),
                    available_on = table.Column<DateOnly>(type: "date", nullable: false),
                    from_hour = table.Column<byte>(type: "tinyint", nullable: false),
                    to_hour = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_preference_slots", x => x.id);
                    table.CheckConstraint("CK_preference_slots_hours", "from_hour >= 9 AND to_hour <= 24 AND to_hour > from_hour");
                    table.ForeignKey(
                        name: "FK_preference_slots_preference_id",
                        column: x => x.preference_id,
                        principalTable: "preferences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "activity_sessions",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    activity_id = table.Column<int>(type: "int", nullable: false),
                    session_date = table.Column<DateOnly>(type: "date", nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    capacity = table.Column<short>(type: "smallint", nullable: false),
                    seats_booked = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "open"),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_sessions", x => x.id);
                    table.CheckConstraint("CK_activity_sessions_seats", "capacity >= 1 AND seats_booked BETWEEN 0 AND capacity");
                    table.CheckConstraint("CK_activity_sessions_status", "[status] IN ('open', 'cancelled')");
                    table.ForeignKey(
                        name: "FK_activity_sessions_activity_id",
                        column: x => x.activity_id,
                        principalTable: "activities",
                        principalColumn: "listing_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "group_offers",
                columns: table => new
                {
                    listing_id = table.Column<int>(type: "int", nullable: false),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    menu_item_id = table.Column<int>(type: "int", nullable: true),
                    title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    percent_off = table.Column<byte>(type: "tinyint", nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    ends_on = table.Column<DateOnly>(type: "date", nullable: false),
                    ended_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_group_offers", x => x.listing_id);
                    table.CheckConstraint("CK_group_offers_dates", "ends_on >= starts_on");
                    table.CheckConstraint("CK_group_offers_percent", "percent_off BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "FK_group_offers_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_group_offers_listing_id_partner_id",
                        columns: x => new { x.listing_id, x.partner_id },
                        principalTable: "listings",
                        principalColumns: new[] { "id", "partner_id" });
                    table.ForeignKey(
                        name: "FK_group_offers_menu_item_id",
                        column: x => x.menu_item_id,
                        principalTable: "menu_items",
                        principalColumn: "listing_id");
                    table.ForeignKey(
                        name: "FK_group_offers_menu_item_id_partner_id",
                        columns: x => new { x.menu_item_id, x.partner_id },
                        principalTable: "menu_items",
                        principalColumns: new[] { "listing_id", "partner_id" });
                    table.ForeignKey(
                        name: "FK_group_offers_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "partner_requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    room_id = table.Column<int>(type: "int", nullable: false),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    requested_by = table.Column<int>(type: "int", nullable: false),
                    intent = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "reservation"),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "new"),
                    requested_date = table.Column<DateOnly>(type: "date", nullable: false),
                    requested_time = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    group_size = table.Column<short>(type: "smallint", nullable: false),
                    total_budget = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    session_id = table.Column<int>(type: "int", nullable: true),
                    guide_place_id = table.Column<int>(type: "int", nullable: true),
                    language_id = table.Column<int>(type: "int", nullable: true),
                    note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    offer_total = table.Column<decimal>(type: "decimal(10,2)", nullable: true),
                    offer_includes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    offer_date = table.Column<DateOnly>(type: "date", nullable: true),
                    offered_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partner_requests", x => x.id);
                    table.UniqueConstraint("UQ_partner_requests_id_room_id", x => new { x.id, x.room_id });
                    table.CheckConstraint("CK_partner_requests_brief_first", "intent <> 'brief' OR status <> 'confirmed'");
                    table.CheckConstraint("CK_partner_requests_intent", "[intent] IN ('reservation', 'brief')");
                    table.CheckConstraint("CK_partner_requests_offer", "(offer_total IS NULL AND offer_includes IS NULL AND offer_date IS NULL AND offered_at IS NULL) OR (offer_total > 0 AND offer_total IS NOT NULL AND offer_includes IS NOT NULL AND offer_date IS NOT NULL AND offered_at IS NOT NULL)");
                    table.CheckConstraint("CK_partner_requests_status", "[status] IN ('new', 'in_progress', 'confirmed', 'declined')");
                    table.CheckConstraint("CK_partner_requests_values", "group_size >= 1 AND total_budget > 0");
                    table.ForeignKey(
                        name: "FK_partner_requests_guide_place_id",
                        column: x => x.guide_place_id,
                        principalTable: "guide_places",
                        principalColumn: "listing_id");
                    table.ForeignKey(
                        name: "FK_partner_requests_language_id",
                        column: x => x.language_id,
                        principalTable: "tags",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partner_requests_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partner_requests_requested_by",
                        column: x => x.requested_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partner_requests_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partner_requests_session_id",
                        column: x => x.session_id,
                        principalTable: "activity_sessions",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    actor_id = table.Column<int>(type: "int", nullable: true),
                    kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: false),
                    detail = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    room_id = table.Column<int>(type: "int", nullable: true),
                    request_id = table.Column<int>(type: "int", nullable: true),
                    partner_id = table.Column<int>(type: "int", nullable: true),
                    read_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notifications", x => x.id);
                    table.CheckConstraint("CK_notifications_kind", "[kind] IN ('room_invite', 'your_turn', 'nudge', 'vote_open', 'plan_locked', 'offer', 'reply', 'request_status', 'partner_notice')");
                    table.CheckConstraint("CK_notifications_notice", "kind <> 'partner_notice' OR partner_id IS NOT NULL");
                    table.CheckConstraint("CK_notifications_nudge", "kind <> 'nudge' OR (room_id IS NOT NULL AND actor_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_notifications_actor_id",
                        column: x => x.actor_id,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_notifications_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_notifications_request_id",
                        column: x => x.request_id,
                        principalTable: "partner_requests",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_notifications_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_notifications_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "recommendations",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    room_id = table.Column<int>(type: "int", nullable: false),
                    rank = table.Column<byte>(type: "tinyint", nullable: false),
                    partner_id = table.Column<int>(type: "int", nullable: true),
                    place_id = table.Column<int>(type: "int", nullable: true),
                    session_id = table.Column<int>(type: "int", nullable: true),
                    request_id = table.Column<int>(type: "int", nullable: true),
                    title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    area = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    match_score = table.Column<byte>(type: "tinyint", nullable: false),
                    estimated_spend = table.Column<decimal>(type: "decimal(10,2)", nullable: true),
                    reasons = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    scores = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    is_final = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    planned_date = table.Column<DateOnly>(type: "date", nullable: true),
                    planned_time = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    locked_by = table.Column<int>(type: "int", nullable: true),
                    locked_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recommendations", x => x.id);
                    table.UniqueConstraint("UQ_recommendations_id_room_id", x => new { x.id, x.room_id });
                    table.CheckConstraint("CK_recommendations_final", "(is_final = 0 AND planned_date IS NULL AND planned_time IS NULL AND locked_by IS NULL AND locked_at IS NULL) OR (is_final = 1 AND planned_date IS NOT NULL AND planned_time IS NOT NULL AND locked_by IS NOT NULL AND locked_at IS NOT NULL)");
                    table.CheckConstraint("CK_recommendations_json", "(reasons IS NULL OR ISJSON(reasons) = 1) AND (scores IS NULL OR ISJSON(scores) = 1)");
                    table.CheckConstraint("CK_recommendations_one_target", "(partner_id IS NULL AND place_id IS NOT NULL) OR (partner_id IS NOT NULL AND place_id IS NULL)");
                    table.CheckConstraint("CK_recommendations_rank", "[rank] BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_recommendations_score", "match_score BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_recommendations_locked_by",
                        column: x => x.locked_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_recommendations_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_recommendations_place_id",
                        column: x => x.place_id,
                        principalTable: "places",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_recommendations_request_id",
                        column: x => x.request_id,
                        principalTable: "partner_requests",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_recommendations_request_id_room_id",
                        columns: x => new { x.request_id, x.room_id },
                        principalTable: "partner_requests",
                        principalColumns: new[] { "id", "room_id" });
                    table.ForeignKey(
                        name: "FK_recommendations_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_recommendations_session_id",
                        column: x => x.session_id,
                        principalTable: "activity_sessions",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "request_messages",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    request_id = table.Column<int>(type: "int", nullable: false),
                    sender_id = table.Column<int>(type: "int", nullable: false),
                    side = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    body = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    read_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_request_messages", x => x.id);
                    table.CheckConstraint("CK_request_messages_side", "[side] IN ('group', 'partner')");
                    table.ForeignKey(
                        name: "FK_request_messages_request_id",
                        column: x => x.request_id,
                        principalTable: "partner_requests",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_request_messages_sender_id",
                        column: x => x.sender_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "session_bookings",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    session_id = table.Column<int>(type: "int", nullable: false),
                    request_id = table.Column<int>(type: "int", nullable: true),
                    guest_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    seats = table.Column<short>(type: "smallint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    released_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_session_bookings", x => x.id);
                    table.CheckConstraint("CK_session_bookings_seats", "seats >= 1");
                    table.CheckConstraint("CK_session_bookings_who", "request_id IS NOT NULL OR guest_name IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_session_bookings_request_id",
                        column: x => x.request_id,
                        principalTable: "partner_requests",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_session_bookings_session_id",
                        column: x => x.session_id,
                        principalTable: "activity_sessions",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "vote_round_options",
                columns: table => new
                {
                    vote_round_id = table.Column<int>(type: "int", nullable: false),
                    recommendation_id = table.Column<int>(type: "int", nullable: false),
                    room_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vote_round_options", x => new { x.vote_round_id, x.recommendation_id });
                    table.ForeignKey(
                        name: "FK_vote_round_options_recommendation_id",
                        column: x => x.recommendation_id,
                        principalTable: "recommendations",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_vote_round_options_recommendation_id_room_id",
                        columns: x => new { x.recommendation_id, x.room_id },
                        principalTable: "recommendations",
                        principalColumns: new[] { "id", "room_id" });
                    table.ForeignKey(
                        name: "FK_vote_round_options_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_vote_round_options_vote_round_id",
                        column: x => x.vote_round_id,
                        principalTable: "vote_rounds",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_vote_round_options_vote_round_id_room_id",
                        columns: x => new { x.vote_round_id, x.room_id },
                        principalTable: "vote_rounds",
                        principalColumns: new[] { "id", "room_id" });
                });

            migrationBuilder.CreateTable(
                name: "votes",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    vote_round_id = table.Column<int>(type: "int", nullable: false),
                    member_id = table.Column<int>(type: "int", nullable: false),
                    recommendation_id = table.Column<int>(type: "int", nullable: false),
                    room_id = table.Column<int>(type: "int", nullable: false),
                    cast_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_votes", x => x.id);
                    table.ForeignKey(
                        name: "FK_votes_member_id",
                        column: x => x.member_id,
                        principalTable: "room_members",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_votes_member_id_room_id",
                        columns: x => new { x.member_id, x.room_id },
                        principalTable: "room_members",
                        principalColumns: new[] { "id", "room_id" });
                    table.ForeignKey(
                        name: "FK_votes_recommendation_id",
                        column: x => x.recommendation_id,
                        principalTable: "recommendations",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_votes_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_votes_vote_round_id",
                        column: x => x.vote_round_id,
                        principalTable: "vote_rounds",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_votes_vote_round_id_recommendation_id",
                        columns: x => new { x.vote_round_id, x.recommendation_id },
                        principalTable: "vote_round_options",
                        principalColumns: new[] { "vote_round_id", "recommendation_id" });
                    table.ForeignKey(
                        name: "FK_votes_vote_round_id_room_id",
                        columns: x => new { x.vote_round_id, x.room_id },
                        principalTable: "vote_rounds",
                        principalColumns: new[] { "id", "room_id" });
                });

            migrationBuilder.InsertData(
                table: "cities",
                columns: new[] { "id", "name", "region" },
                values: new object[,]
                {
                    { 1, "Amman", "central" },
                    { 2, "Irbid", "north" },
                    { 3, "Ajloun", "north" },
                    { 4, "Jerash", "north" },
                    { 5, "Aqaba", "south" },
                    { 6, "Madaba", "central" },
                    { 7, "Salt", "central" },
                    { 8, "Wadi Musa (Petra)", "south" }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "allows_many", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 1, true, "restaurant", "Levantine", "cuisine", (short)1 },
                    { 2, true, "restaurant", "Grill", "cuisine", (short)2 },
                    { 3, true, "restaurant", "Vegetarian", "cuisine", (short)3 },
                    { 4, true, "restaurant", "Street food", "cuisine", (short)4 },
                    { 5, true, "restaurant", "Café & dessert", "cuisine", (short)5 },
                    { 6, true, "restaurant", "Anything", "cuisine", (short)6 },
                    { 7, true, "restaurant", "Vegetarian options", "diet", (short)1 },
                    { 8, true, "restaurant", "Vegan", "diet", (short)2 },
                    { 9, true, "restaurant", "Gluten-free", "diet", (short)3 },
                    { 10, true, "restaurant", "Allergies", "diet", (short)4 },
                    { 11, true, "restaurant", "Quiet", "mood", (short)1 },
                    { 12, true, "restaurant", "Lively", "mood", (short)2 },
                    { 13, true, "restaurant", "Rooftop", "mood", (short)3 },
                    { 14, true, "restaurant", "Garden", "mood", (short)4 }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 15, "restaurant", "Indoor", "env", (short)1 },
                    { 16, "restaurant", "Outdoor", "env", (short)2 },
                    { 17, "restaurant", "Either", "env", (short)3 }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "allows_many", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 18, true, "activity", "Sports & courts", "act", (short)1 },
                    { 19, true, "activity", "Outdoor & adventure", "act", (short)2 },
                    { 20, true, "activity", "Games & challenges", "act", (short)3 },
                    { 21, true, "activity", "Creative & workshops", "act", (short)4 },
                    { 22, true, "activity", "Water & swimming", "act", (short)5 },
                    { 23, true, "activity", "Music & entertainment", "act", (short)6 },
                    { 24, true, "activity", "Open to anything", "act", (short)7 }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 25, "activity", "Indoor", "inout", (short)1 },
                    { 26, "activity", "Outdoor", "inout", (short)2 },
                    { 27, "activity", "Either", "inout", (short)3 },
                    { 28, "activity", "Chill", "level", (short)1 },
                    { 29, "activity", "Moderate", "level", (short)2 },
                    { 30, "activity", "Intense", "level", (short)3 }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "allows_many", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 31, true, "tourism", "History", "kind", (short)1 },
                    { 32, true, "tourism", "Culture", "kind", (short)2 },
                    { 33, true, "tourism", "Nature", "kind", (short)3 },
                    { 34, true, "tourism", "Food", "kind", (short)4 },
                    { 35, true, "tourism", "Adventure", "kind", (short)5 },
                    { 36, true, "tourism", "Relaxation", "kind", (short)6 },
                    { 37, true, "tourism", "Landmarks", "kind", (short)7 },
                    { 38, true, "tourism", "Hidden gems", "kind", (short)8 }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 39, "tourism", "Half day", "len", (short)1 },
                    { 40, "tourism", "Full day", "len", (short)2 },
                    { 41, "tourism", "Weekend", "len", (short)3 },
                    { 42, "tourism", "Easy", "walk", (short)1 },
                    { 43, "tourism", "Moderate", "walk", (short)2 },
                    { 44, "tourism", "Hard", "walk", (short)3 },
                    { 45, "other", "Birthday", "occasion", (short)1 },
                    { 46, "other", "Graduation", "occasion", (short)2 },
                    { 47, "other", "Study session", "occasion", (short)3 },
                    { 48, "other", "Family gathering", "occasion", (short)4 }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "allows_many", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 49, true, "other", "Private venue", "space", (short)1 },
                    { 50, true, "other", "Study house", "space", (short)2 },
                    { 51, true, "other", "Garden", "space", (short)3 },
                    { 52, true, "other", "Rooftop", "space", (short)4 },
                    { 53, true, "other", "Café", "space", (short)5 }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 54, "other", "Space only", "support", (short)1 },
                    { 55, "other", "Decorations & setup", "support", (short)2 },
                    { 56, "other", "Full event planning", "support", (short)3 }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "allows_many", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 57, true, "other", "Calm & focused", "vibe", (short)1 },
                    { 58, true, "other", "Cozy & relaxed", "vibe", (short)2 },
                    { 59, true, "other", "Lively & festive", "vibe", (short)3 }
                });

            migrationBuilder.InsertData(
                table: "preference_options",
                columns: new[] { "id", "gather_type", "label", "question", "sort_order" },
                values: new object[,]
                {
                    { 60, "other", "Indoor", "inout", (short)1 },
                    { 61, "other", "Outdoor", "inout", (short)2 },
                    { 62, "other", "Either", "inout", (short)3 }
                });

            migrationBuilder.InsertData(
                table: "roles",
                columns: new[] { "id", "concurrency_stamp", "name", "normalized_name" },
                values: new object[] { 1, "gather-admin-role", "Admin", "ADMIN" });

            migrationBuilder.InsertData(
                table: "site_settings",
                columns: new[] { "settings_id", "contact_email", "feature_text", "free_room_limit", "galleries_on", "hero_description", "hero_image_url", "hero_title", "logo_url", "max_participants", "meetings_on", "photo_reporting_on", "plus_price", "primary_color", "require_verification", "review_new_places", "sealed_voting", "secondary_color", "section_text", "signups_open", "site_name", "updated_at", "updated_by" },
                values: new object[] { (byte)1, null, null, (short)2, true, null, null, null, null, (short)20, true, true, null, "#3347FF", true, true, true, "#FFE17A", null, true, "Gather", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null });

            migrationBuilder.InsertData(
                table: "tags",
                columns: new[] { "id", "is_system", "kind", "name" },
                values: new object[,]
                {
                    { 1, true, "cuisine", "Levantine" },
                    { 2, true, "cuisine", "Grill" },
                    { 3, true, "cuisine", "Italian" },
                    { 4, true, "cuisine", "Burgers" },
                    { 5, true, "cuisine", "Seafood" },
                    { 6, true, "cuisine", "Street food" },
                    { 7, true, "cuisine", "Café & dessert" },
                    { 8, true, "dietary", "Vegetarian options" },
                    { 9, true, "dietary", "Vegan" },
                    { 10, true, "dietary", "Gluten-free" },
                    { 11, true, "dietary", "Allergy requests" },
                    { 12, true, "atmosphere", "Quiet" },
                    { 13, true, "atmosphere", "Lively" },
                    { 14, true, "atmosphere", "Rooftop" },
                    { 15, true, "atmosphere", "Garden" },
                    { 16, true, "setting", "Indoor" },
                    { 17, true, "setting", "Outdoor" },
                    { 18, true, "activity", "Padel" },
                    { 19, true, "activity", "Football" },
                    { 20, true, "activity", "Basketball" },
                    { 21, true, "activity", "Tennis" },
                    { 22, true, "activity", "Bowling" },
                    { 23, true, "activity", "Escape rooms" },
                    { 24, true, "activity", "Board games" },
                    { 25, true, "activity", "Workshops" },
                    { 26, true, "activity", "Hiking" },
                    { 27, true, "activity", "Cycling" },
                    { 28, true, "activity", "Climbing" },
                    { 29, true, "activity", "Water activities" },
                    { 30, true, "activity", "Music & entertainment" },
                    { 31, true, "intensity", "Chill" },
                    { 32, true, "intensity", "Moderate" },
                    { 33, true, "intensity", "Intense" },
                    { 34, true, "theme", "History" },
                    { 35, true, "theme", "Culture" },
                    { 36, true, "theme", "Nature" },
                    { 37, true, "theme", "Food" },
                    { 38, true, "theme", "Adventure" },
                    { 39, true, "theme", "Relaxation" },
                    { 40, true, "theme", "Landmarks" },
                    { 41, true, "theme", "Hidden gems" },
                    { 42, true, "language", "Arabic" },
                    { 43, true, "language", "English" },
                    { 44, true, "language", "French" },
                    { 45, true, "language", "German" },
                    { 46, true, "language", "Spanish" },
                    { 47, true, "language", "Russian" },
                    { 48, true, "occasion", "Birthday" },
                    { 49, true, "occasion", "Graduation" },
                    { 50, true, "occasion", "Wedding" },
                    { 51, true, "occasion", "Engagement" },
                    { 52, true, "occasion", "Family gathering" },
                    { 53, true, "occasion", "Study session" },
                    { 54, true, "occasion", "Other celebration" }
                });

            migrationBuilder.InsertData(
                table: "option_tags",
                columns: new[] { "option_id", "tag_id" },
                values: new object[,]
                {
                    { 1, 1 },
                    { 2, 2 },
                    { 3, 8 },
                    { 4, 6 },
                    { 5, 7 },
                    { 7, 8 },
                    { 8, 9 },
                    { 9, 10 },
                    { 10, 11 },
                    { 11, 12 },
                    { 12, 13 },
                    { 13, 14 },
                    { 14, 15 },
                    { 15, 16 },
                    { 16, 17 },
                    { 18, 18 },
                    { 18, 19 },
                    { 18, 20 },
                    { 18, 21 },
                    { 19, 26 },
                    { 19, 27 },
                    { 19, 28 },
                    { 20, 22 },
                    { 20, 23 },
                    { 20, 24 },
                    { 21, 25 },
                    { 22, 29 },
                    { 23, 30 },
                    { 25, 16 },
                    { 26, 17 },
                    { 28, 31 },
                    { 29, 32 },
                    { 30, 33 },
                    { 31, 34 },
                    { 32, 35 },
                    { 33, 36 },
                    { 34, 37 },
                    { 35, 38 },
                    { 36, 39 },
                    { 37, 40 },
                    { 38, 41 },
                    { 45, 48 },
                    { 46, 49 },
                    { 47, 53 },
                    { 48, 52 },
                    { 51, 15 },
                    { 52, 14 },
                    { 57, 12 },
                    { 59, 13 },
                    { 60, 16 },
                    { 61, 17 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_activity_sessions_activity_id_session_date_start_time",
                table: "activity_sessions",
                columns: new[] { "activity_id", "session_date", "start_time" });

            migrationBuilder.CreateIndex(
                name: "IX_albums_room_id",
                table: "albums",
                column: "room_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_application_proofs_application_id_kind",
                table: "application_proofs",
                columns: new[] { "application_id", "kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_cities_name",
                table: "cities",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_gallery_photos_partner_cover",
                table: "gallery_photos",
                column: "partner_id",
                unique: true,
                filter: "is_cover = 1 AND partner_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_gallery_photos_place_cover",
                table: "gallery_photos",
                column: "place_id",
                unique: true,
                filter: "is_cover = 1 AND place_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_group_offers_listing_id_partner_id",
                table: "group_offers",
                columns: new[] { "listing_id", "partner_id" });

            migrationBuilder.CreateIndex(
                name: "IX_group_offers_menu_item_id_partner_id",
                table: "group_offers",
                columns: new[] { "menu_item_id", "partner_id" });

            migrationBuilder.CreateIndex(
                name: "IX_group_offers_partner_id",
                table: "group_offers",
                column: "partner_id");

            migrationBuilder.CreateIndex(
                name: "IX_guide_places_listing_id_partner_id",
                table: "guide_places",
                columns: new[] { "listing_id", "partner_id" });

            migrationBuilder.CreateIndex(
                name: "IX_guide_places_place_id",
                table: "guide_places",
                column: "place_id");

            migrationBuilder.CreateIndex(
                name: "UQ_guide_places_partner_id_place_id",
                table: "guide_places",
                columns: new[] { "partner_id", "place_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_listing_tags_tag_id",
                table: "listing_tags",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "IX_listings_moderated_by",
                table: "listings",
                column: "moderated_by");

            migrationBuilder.CreateIndex(
                name: "IX_listings_partner_id_kind",
                table: "listings",
                columns: new[] { "partner_id", "kind" });

            migrationBuilder.CreateIndex(
                name: "UQ_menu_categories_partner_id_name",
                table: "menu_categories",
                columns: new[] { "partner_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_category_id_partner_id",
                table: "menu_items",
                columns: new[] { "category_id", "partner_id" });

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_partner_id",
                table: "menu_items",
                column: "partner_id");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_actor_id",
                table: "notifications",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_partner_id",
                table: "notifications",
                column: "partner_id");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_request_id",
                table: "notifications",
                column: "request_id");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_room_id",
                table: "notifications",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_user_id_read_at",
                table: "notifications",
                columns: new[] { "user_id", "read_at" });

            migrationBuilder.CreateIndex(
                name: "IX_option_tags_tag_id",
                table: "option_tags",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "IX_partner_applications_city_id",
                table: "partner_applications",
                column: "city_id");

            migrationBuilder.CreateIndex(
                name: "IX_partner_applications_reviewed_by",
                table: "partner_applications",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "IX_partner_applications_status_partner_type",
                table: "partner_applications",
                columns: new[] { "status", "partner_type" });

            migrationBuilder.CreateIndex(
                name: "IX_partner_applications_user_id",
                table: "partner_applications",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_partner_requests_guide_place_id",
                table: "partner_requests",
                column: "guide_place_id");

            migrationBuilder.CreateIndex(
                name: "IX_partner_requests_language_id",
                table: "partner_requests",
                column: "language_id");

            migrationBuilder.CreateIndex(
                name: "IX_partner_requests_partner_id_status",
                table: "partner_requests",
                columns: new[] { "partner_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_partner_requests_requested_by",
                table: "partner_requests",
                column: "requested_by");

            migrationBuilder.CreateIndex(
                name: "IX_partner_requests_session_id",
                table: "partner_requests",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "UX_partner_requests_one_live",
                table: "partner_requests",
                columns: new[] { "room_id", "partner_id" },
                unique: true,
                filter: "status <> 'declined'");

            migrationBuilder.CreateIndex(
                name: "IX_partner_services_listing_id_partner_id",
                table: "partner_services",
                columns: new[] { "listing_id", "partner_id" });

            migrationBuilder.CreateIndex(
                name: "IX_partner_services_partner_id",
                table: "partner_services",
                column: "partner_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_partner_tags_tag_id",
                table: "partner_tags",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "IX_partners_application_id",
                table: "partners",
                column: "application_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_partners_city_id",
                table: "partners",
                column: "city_id");

            migrationBuilder.CreateIndex(
                name: "IX_partners_owner_id",
                table: "partners",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "IX_partners_partner_type_is_published",
                table: "partners",
                columns: new[] { "partner_type", "is_published" });

            migrationBuilder.CreateIndex(
                name: "IX_photo_likes_user_id",
                table: "photo_likes",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_photo_tags_user_id",
                table: "photo_tags",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_photos_source_photo_id",
                table: "photos",
                column: "source_photo_id");

            migrationBuilder.CreateIndex(
                name: "IX_photos_user_id_created_at",
                table: "photos",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "UX_photos_shared_once",
                table: "photos",
                columns: new[] { "album_id", "source_photo_id" },
                unique: true,
                filter: "source_photo_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_place_tags_tag_id",
                table: "place_tags",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "IX_places_added_by",
                table: "places",
                column: "added_by");

            migrationBuilder.CreateIndex(
                name: "IX_places_city_id",
                table: "places",
                column: "city_id");

            migrationBuilder.CreateIndex(
                name: "IX_places_status_kind",
                table: "places",
                columns: new[] { "status", "kind" });

            migrationBuilder.CreateIndex(
                name: "IX_preference_choices_option_id",
                table: "preference_choices",
                column: "option_id");

            migrationBuilder.CreateIndex(
                name: "UQ_preference_options_gather_type_question_label",
                table: "preference_options",
                columns: new[] { "gather_type", "question", "label" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_preference_slots_preference_id_available_on",
                table: "preference_slots",
                columns: new[] { "preference_id", "available_on" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_preferences_member_id",
                table: "preferences",
                column: "member_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_promotions_reviewed_by",
                table: "promotions",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "UX_promotions_one_live",
                table: "promotions",
                column: "listing_id",
                unique: true,
                filter: "status IN ('pending', 'approved')");

            migrationBuilder.CreateIndex(
                name: "IX_recommendations_locked_by",
                table: "recommendations",
                column: "locked_by");

            migrationBuilder.CreateIndex(
                name: "IX_recommendations_partner_id",
                table: "recommendations",
                column: "partner_id");

            migrationBuilder.CreateIndex(
                name: "IX_recommendations_place_id",
                table: "recommendations",
                column: "place_id");

            migrationBuilder.CreateIndex(
                name: "IX_recommendations_request_id_room_id",
                table: "recommendations",
                columns: new[] { "request_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "IX_recommendations_session_id",
                table: "recommendations",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "UQ_recommendations_room_id_rank",
                table: "recommendations",
                columns: new[] { "room_id", "rank" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_recommendations_one_final",
                table: "recommendations",
                column: "room_id",
                unique: true,
                filter: "is_final = 1");

            migrationBuilder.CreateIndex(
                name: "IX_reports_listing_id",
                table: "reports",
                column: "listing_id");

            migrationBuilder.CreateIndex(
                name: "IX_reports_photo_id",
                table: "reports",
                column: "photo_id");

            migrationBuilder.CreateIndex(
                name: "IX_reports_reporter_id",
                table: "reports",
                column: "reporter_id");

            migrationBuilder.CreateIndex(
                name: "IX_reports_reviewed_by",
                table: "reports",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "IX_reports_room_id",
                table: "reports",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "IX_reports_status_created_at",
                table: "reports",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_request_messages_request_id_created_at",
                table: "request_messages",
                columns: new[] { "request_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_request_messages_sender_id",
                table: "request_messages",
                column: "sender_id");

            migrationBuilder.CreateIndex(
                name: "IX_role_claims_role_id",
                table: "role_claims",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "roles",
                column: "normalized_name",
                unique: true,
                filter: "[normalized_name] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_room_members_invited_by",
                table: "room_members",
                column: "invited_by");

            migrationBuilder.CreateIndex(
                name: "IX_room_members_user_id_status",
                table: "room_members",
                columns: new[] { "user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "UX_room_members_email_once",
                table: "room_members",
                columns: new[] { "room_id", "email" },
                unique: true,
                filter: "email IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_room_members_one_manager",
                table: "room_members",
                column: "room_id",
                unique: true,
                filter: "role = 'manager'");

            migrationBuilder.CreateIndex(
                name: "UX_room_members_person_once",
                table: "room_members",
                columns: new[] { "room_id", "user_id" },
                unique: true,
                filter: "user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_rooms_city_id",
                table: "rooms",
                column: "city_id");

            migrationBuilder.CreateIndex(
                name: "IX_rooms_created_by",
                table: "rooms",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_rooms_meeting_by",
                table: "rooms",
                column: "meeting_by");

            migrationBuilder.CreateIndex(
                name: "IX_rooms_occasion_id",
                table: "rooms",
                column: "occasion_id");

            migrationBuilder.CreateIndex(
                name: "IX_rooms_stage_moderation",
                table: "rooms",
                columns: new[] { "stage", "moderation" });

            migrationBuilder.CreateIndex(
                name: "UQ_rooms_join_code",
                table: "rooms",
                column: "join_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_saved_places_place_id",
                table: "saved_places",
                column: "place_id");

            migrationBuilder.CreateIndex(
                name: "IX_session_bookings_request_id",
                table: "session_bookings",
                column: "request_id",
                unique: true,
                filter: "[request_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_session_bookings_session_id",
                table: "session_bookings",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "IX_site_settings_updated_by",
                table: "site_settings",
                column: "updated_by");

            migrationBuilder.CreateIndex(
                name: "UQ_tags_kind_name",
                table: "tags",
                columns: new[] { "kind", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_claims_user_id",
                table: "user_claims",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_logins_user_id",
                table: "user_logins",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_roles_role_id",
                table: "user_roles",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "users",
                column: "normalized_email",
                unique: true,
                filter: "[normalized_email] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_users_city_id",
                table: "users",
                column: "city_id");

            migrationBuilder.CreateIndex(
                name: "IX_users_status",
                table: "users",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "UQ_users_handle",
                table: "users",
                column: "handle",
                unique: true,
                filter: "[handle] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "users",
                column: "normalized_user_name",
                unique: true,
                filter: "[normalized_user_name] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_vote_round_options_recommendation_id_room_id",
                table: "vote_round_options",
                columns: new[] { "recommendation_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "IX_vote_round_options_room_id",
                table: "vote_round_options",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "IX_vote_round_options_vote_round_id_room_id",
                table: "vote_round_options",
                columns: new[] { "vote_round_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "UQ_vote_rounds_room_id_round_no",
                table: "vote_rounds",
                columns: new[] { "room_id", "round_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_vote_rounds_one_open",
                table: "vote_rounds",
                column: "room_id",
                unique: true,
                filter: "status = 'open'");

            migrationBuilder.CreateIndex(
                name: "IX_votes_member_id_room_id",
                table: "votes",
                columns: new[] { "member_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "IX_votes_recommendation_id",
                table: "votes",
                column: "recommendation_id");

            migrationBuilder.CreateIndex(
                name: "IX_votes_room_id",
                table: "votes",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "IX_votes_vote_round_id_recommendation_id",
                table: "votes",
                columns: new[] { "vote_round_id", "recommendation_id" });

            migrationBuilder.CreateIndex(
                name: "IX_votes_vote_round_id_room_id",
                table: "votes",
                columns: new[] { "vote_round_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "UQ_votes_vote_round_id_member_id",
                table: "votes",
                columns: new[] { "vote_round_id", "member_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "application_proofs");

            migrationBuilder.DropTable(
                name: "gallery_photos");

            migrationBuilder.DropTable(
                name: "group_offers");

            migrationBuilder.DropTable(
                name: "listing_tags");

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "option_tags");

            migrationBuilder.DropTable(
                name: "partner_daily_stats");

            migrationBuilder.DropTable(
                name: "partner_hours");

            migrationBuilder.DropTable(
                name: "partner_services");

            migrationBuilder.DropTable(
                name: "partner_tags");

            migrationBuilder.DropTable(
                name: "photo_likes");

            migrationBuilder.DropTable(
                name: "photo_tags");

            migrationBuilder.DropTable(
                name: "place_tags");

            migrationBuilder.DropTable(
                name: "preference_choices");

            migrationBuilder.DropTable(
                name: "preference_slots");

            migrationBuilder.DropTable(
                name: "promotions");

            migrationBuilder.DropTable(
                name: "reports");

            migrationBuilder.DropTable(
                name: "request_messages");

            migrationBuilder.DropTable(
                name: "role_claims");

            migrationBuilder.DropTable(
                name: "saved_places");

            migrationBuilder.DropTable(
                name: "session_bookings");

            migrationBuilder.DropTable(
                name: "site_settings");

            migrationBuilder.DropTable(
                name: "user_claims");

            migrationBuilder.DropTable(
                name: "user_logins");

            migrationBuilder.DropTable(
                name: "user_roles");

            migrationBuilder.DropTable(
                name: "user_tokens");

            migrationBuilder.DropTable(
                name: "votes");

            migrationBuilder.DropTable(
                name: "menu_items");

            migrationBuilder.DropTable(
                name: "preference_options");

            migrationBuilder.DropTable(
                name: "preferences");

            migrationBuilder.DropTable(
                name: "photos");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "vote_round_options");

            migrationBuilder.DropTable(
                name: "menu_categories");

            migrationBuilder.DropTable(
                name: "room_members");

            migrationBuilder.DropTable(
                name: "albums");

            migrationBuilder.DropTable(
                name: "recommendations");

            migrationBuilder.DropTable(
                name: "vote_rounds");

            migrationBuilder.DropTable(
                name: "partner_requests");

            migrationBuilder.DropTable(
                name: "guide_places");

            migrationBuilder.DropTable(
                name: "rooms");

            migrationBuilder.DropTable(
                name: "activity_sessions");

            migrationBuilder.DropTable(
                name: "places");

            migrationBuilder.DropTable(
                name: "tags");

            migrationBuilder.DropTable(
                name: "activities");

            migrationBuilder.DropTable(
                name: "listings");

            migrationBuilder.DropTable(
                name: "partners");

            migrationBuilder.DropTable(
                name: "partner_applications");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "cities");
        }
    }
}
