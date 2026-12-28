/* Gather database design: the single source of truth.

   Every view on the page (ER diagram, schema diagram, table cards, SQL script, rules) is
   generated from this file, so the views can never disagree.

   column   c(name, type, flags, extra)
            flags: any of "pk fk uq null", separated by spaces
            extra: enum    allowed values, becomes a CHECK constraint
                   default raw SQL default
                   note    short explanation shown in the Tables tab
   relation r(from table, column, to table, from cardinality, to cardinality, verb, extra)
            cardinalities: one, zeroOne, many, zeroMany
            extra.onDelete = "CASCADE" only for pure child rows
   table    uniques      multi-column UNIQUE constraints
            filtered     UNIQUE indexes that apply only to some rows
            checks       CHECK constraints beyond the enum ones
            compositeFks extra multi-column foreign keys that keep two parents consistent
            indexes      plain indexes

   Target: Microsoft SQL Server (T-SQL).
   The project is code first: the classes in MasterpieceMVC/Models/Entities and Data own the real
   schema. This file documents it, so change both together. EF Core also keeps its own table,
   __EFMigrationsHistory, which is not part of the design. */
(function () {
  'use strict';

  function c(name, type, flags, extra) {
    var set = (flags || '').split(' ');
    var column = {
      name: name,
      type: type,
      pk: set.indexOf('pk') >= 0,
      fk: set.indexOf('fk') >= 0,
      uq: set.indexOf('uq') >= 0,
      null: set.indexOf('null') >= 0
    };
    return Object.assign(column, extra || {});
  }

  function r(from, column, to, fromCard, toCard, label, extra) {
    return Object.assign({ from: from, column: column, to: to, fromCard: fromCard, toCard: toCard, label: label }, extra || {});
  }

  var NOW = 'SYSUTCDATETIME()';
  var createdAt = function () { return c('created_at', 'DATETIME2(0)', '', { default: NOW }); };
  var id = function () { return c('id', 'INT', 'pk'); };
  var bit = function (name, value, note) { return c(name, 'BIT', '', { default: String(value), note: note }); };
  var oneOf = function (name, values, fallback, flags, note) {
    var extra = { enum: values };
    if (fallback) extra.default = "'" + fallback + "'";
    if (note) extra.note = note;
    return c(name, 'VARCHAR(20)', flags || '', extra);
  };

  var PARTNER_TYPES = ['restaurant', 'activity', 'guide', 'events'];
  var GATHER_TYPES = ['restaurant', 'activity', 'tourism', 'other'];
  var REGIONS = ['north', 'central', 'south'];
  var CASCADE = { onDelete: 'CASCADE' };

  /* ---------- SYSTEM LISTS ---------- */

  function flat(lists) { return [].concat.apply([], lists); }

  // kind, names -> rows of [kind, name, is_system]
  var TAGS = flat([
    ['cuisine', ['Levantine', 'Grill', 'Italian', 'Burgers', 'Seafood', 'Street food', 'Café & dessert']],
    ['dietary', ['Vegetarian options', 'Vegan', 'Gluten-free', 'Allergy requests']],
    ['atmosphere', ['Quiet', 'Lively', 'Rooftop', 'Garden']],
    ['setting', ['Indoor', 'Outdoor']],
    ['activity', ['Padel', 'Football', 'Basketball', 'Tennis', 'Bowling', 'Escape rooms', 'Board games', 'Workshops', 'Hiking', 'Cycling', 'Climbing', 'Water activities', 'Music & entertainment']],
    ['intensity', ['Chill', 'Moderate', 'Intense']],
    ['theme', ['History', 'Culture', 'Nature', 'Food', 'Adventure', 'Relaxation', 'Landmarks', 'Hidden gems']],
    ['language', ['Arabic', 'English', 'French', 'German', 'Spanish', 'Russian']],
    ['occasion', ['Birthday', 'Graduation', 'Wedding', 'Engagement', 'Family gathering', 'Study session', 'Other celebration']]
  ].map(function (entry) { return entry[1].map(function (name) { return [entry[0], name, 1]; }); }));

  // gather type, question, several answers?, labels, the tag kind that answers it
  var QUESTIONS = [
    ['restaurant', 'cuisine', 1, ['Levantine', 'Grill', 'Vegetarian', 'Street food', 'Café & dessert', 'Anything'], 'cuisine'],
    ['restaurant', 'diet', 1, ['Vegetarian options', 'Vegan', 'Gluten-free', 'Allergies'], 'dietary'],
    ['restaurant', 'mood', 1, ['Quiet', 'Lively', 'Rooftop', 'Garden'], 'atmosphere'],
    ['restaurant', 'env', 0, ['Indoor', 'Outdoor', 'Either'], 'setting'],
    ['activity', 'act', 1, ['Sports & courts', 'Outdoor & adventure', 'Games & challenges', 'Creative & workshops', 'Water & swimming', 'Music & entertainment', 'Open to anything'], 'activity'],
    ['activity', 'inout', 0, ['Indoor', 'Outdoor', 'Either'], 'setting'],
    ['activity', 'level', 0, ['Chill', 'Moderate', 'Intense'], 'intensity'],
    ['tourism', 'kind', 1, ['History', 'Culture', 'Nature', 'Food', 'Adventure', 'Relaxation', 'Landmarks', 'Hidden gems'], 'theme'],
    ['tourism', 'len', 0, ['Half day', 'Full day', 'Weekend']],
    ['tourism', 'walk', 0, ['Easy', 'Moderate', 'Hard']],
    ['other', 'occasion', 0, ['Birthday', 'Graduation', 'Study session', 'Family gathering'], 'occasion'],
    ['other', 'space', 1, ['Private venue', 'Study house', 'Garden', 'Rooftop', 'Café'], 'atmosphere'],
    ['other', 'support', 0, ['Space only', 'Decorations & setup', 'Full event planning']],
    ['other', 'vibe', 1, ['Calm & focused', 'Cozy & relaxed', 'Lively & festive']],
    ['other', 'inout', 0, ['Indoor', 'Outdoor', 'Either'], 'setting']
  ];
  var OPTIONS = flat(QUESTIONS.map(function (q) {
    return q[3].map(function (label, i) { return [q[0], q[1], q[2], label, i + 1]; });
  }));

  // Choices whose wording differs from the tags that satisfy them.
  var WIDER = {
    'Vegetarian': [['dietary', 'Vegetarian options']],
    'Allergies': [['dietary', 'Allergy requests']],
    'Sports & courts': [['activity', 'Padel'], ['activity', 'Football'], ['activity', 'Basketball'], ['activity', 'Tennis']],
    'Outdoor & adventure': [['activity', 'Hiking'], ['activity', 'Cycling'], ['activity', 'Climbing']],
    'Games & challenges': [['activity', 'Bowling'], ['activity', 'Escape rooms'], ['activity', 'Board games']],
    'Creative & workshops': [['activity', 'Workshops']],
    'Water & swimming': [['activity', 'Water activities']],
    'Calm & focused': [['atmosphere', 'Quiet']],
    'Lively & festive': [['atmosphere', 'Lively']]
  };
  function tagId(kind, name) {
    return TAGS.findIndex(function (t) { return t[0] === kind && t[1] === name; }) + 1;
  }
  var OPTION_TAGS = [];
  OPTIONS.forEach(function (option, i) {
    var question = QUESTIONS.find(function (q) { return q[0] === option[0] && q[1] === option[1]; });
    (WIDER[option[3]] || [[question[4], option[3]]]).forEach(function (pair) {
      var tag = tagId(pair[0], pair[1]);
      if (tag) OPTION_TAGS.push([i + 1, tag]); // “Either” and “Anything” need no tag
    });
  });

  /* ---------- GROUPS ---------- */

  var groups = [
    { id: 'accounts', name: 'Accounts', description: 'People, sign-in, notifications and saved places.' },
    { id: 'reference', name: 'Reference data', description: 'System-defined lists. The only tables that hold rows on launch day.' },
    { id: 'places', name: 'Places', description: 'The curated catalogue of destinations and local picks, plus gallery pictures.' },
    { id: 'rooms', name: 'Rooms & preferences', description: 'A Gather room, who is in it, and what each member wants.' },
    { id: 'matching', name: 'Matching & voting', description: 'The shortlist, sealed votes and the locked plan.' },
    { id: 'partners', name: 'Partners', description: 'Service providers: application, approval, profile, settings and publishing.' },
    { id: 'listings', name: 'Listings', description: 'What a partner offers: menus, activities, offers, tours, services and events.' },
    { id: 'requests', name: 'Requests & bookings', description: 'What a group asks a partner for, with its history, Event Studios, messages and held seats.' },
    { id: 'memories', name: 'Memories', description: 'Profile posts and the shared gallery of a finished Gather.' },
    { id: 'admin', name: 'Administration', description: 'Moderation and site-wide settings.' }
  ];

  /* ---------- TABLES ---------- */

  var tables = [

    /* ----- Accounts ----- */
    {
      name: 'users', group: 'accounts',
      description: 'Everyone who signs in: members, partner owners and administrators. An ASP.NET Core Identity account.',
      columns: [
        id(),
        c('full_name', 'NVARCHAR(100)'),
        c('handle', 'NVARCHAR(40)', 'uq null', { note: 'Public username, chosen later on the profile page' }),
        oneOf('status', ['active', 'inactive', 'suspended'], 'active'),
        c('status_reason', 'NVARCHAR(300)', 'null'),
        c('status_changed_at', 'DATETIME2(0)', 'null'),
        c('city_id', 'INT', 'fk null'),
        c('bio', 'NVARCHAR(160)', 'null'),
        c('avatar_url', 'NVARCHAR(500)', 'null'),
        c('interests', 'NVARCHAR(600)', 'null', { note: 'JSON list, up to ten' }),
        bit('push_enabled', 1),
        bit('email_my_turn', 1, 'Email me when it is my turn'),
        bit('show_in_suggestions', 0, 'Show me in friends’ invite suggestions'),
        bit('weekly_digest_opt_in', 0, 'Email me a weekly summary'),
        c('last_digest_week', 'DATE', 'null', { note: 'Sunday of the last week a summary was sent; prevents a second one' }),
        createdAt(),
        c('user_name', 'NVARCHAR(256)', '', { note: 'Identity sign-in name; Gather stores the email here' }),
        c('normalized_user_name', 'NVARCHAR(256)', 'uq null', { note: 'Identity: upper-case copy used for lookups' }),
        c('email', 'NVARCHAR(254)'),
        c('normalized_email', 'NVARCHAR(256)', 'uq null', { note: 'Identity: keeps one account per email' }),
        c('email_confirmed', 'BIT', '', { note: 'Identity: set after the email code is entered' }),
        c('password_hash', 'NVARCHAR(MAX)', 'null', { note: 'Identity: never the password itself' }),
        c('security_stamp', 'NVARCHAR(MAX)', 'null', { note: 'Identity: changing it ends old sessions' }),
        c('concurrency_stamp', 'NVARCHAR(MAX)', 'null', { note: 'Identity: stops two edits overwriting each other' }),
        c('phone_number', 'NVARCHAR(MAX)', 'null', { note: 'Identity; not used yet' }),
        c('phone_number_confirmed', 'BIT', '', { note: 'Identity; not used yet' }),
        c('two_factor_enabled', 'BIT', '', { note: 'Identity; not used yet' }),
        c('lockout_end', 'DATETIMEOFFSET(7)', 'null', { note: 'Identity: locked after too many wrong passwords' }),
        c('lockout_enabled', 'BIT', '', { note: 'Identity' }),
        c('access_failed_count', 'INT', '', { note: 'Identity: wrong passwords in a row' })
      ],
      checks: [
        { name: 'interests_json', sql: 'ISJSON(interests) = 1' },
        { name: 'status_reason', sql: "status <> 'suspended' OR status_reason IS NOT NULL" }
      ],
      indexes: [['status']]
    },
    {
      name: 'roles', group: 'accounts',
      description: 'Identity roles. Only Admin exists: a partner is a user who owns a row in partners.',
      columns: [
        id(),
        c('name', 'NVARCHAR(256)', 'null'),
        c('normalized_name', 'NVARCHAR(256)', 'uq null'),
        c('concurrency_stamp', 'NVARCHAR(MAX)', 'null')
      ],
      seed: { columns: ['name', 'normalized_name', 'concurrency_stamp'], rows: [['Admin', 'ADMIN', 'gather-admin-role']] }
    },
    {
      name: 'user_roles', group: 'accounts',
      description: 'Identity: which users have which role.',
      columns: [c('user_id', 'INT', 'pk fk'), c('role_id', 'INT', 'pk fk')]
    },
    {
      name: 'user_claims', group: 'accounts',
      description: 'Identity: extra facts about a user. Empty for now.',
      columns: [id(), c('user_id', 'INT', 'fk'), c('claim_type', 'NVARCHAR(MAX)', 'null'), c('claim_value', 'NVARCHAR(MAX)', 'null')]
    },
    {
      name: 'role_claims', group: 'accounts',
      description: 'Identity: extra facts about a role. Empty for now.',
      columns: [id(), c('role_id', 'INT', 'fk'), c('claim_type', 'NVARCHAR(MAX)', 'null'), c('claim_value', 'NVARCHAR(MAX)', 'null')]
    },
    {
      name: 'user_logins', group: 'accounts',
      description: 'Identity: sign-in through another service. Empty for now.',
      columns: [
        c('login_provider', 'NVARCHAR(450)', 'pk'),
        c('provider_key', 'NVARCHAR(450)', 'pk'),
        c('provider_display_name', 'NVARCHAR(MAX)', 'null'),
        c('user_id', 'INT', 'fk')
      ]
    },
    {
      name: 'user_tokens', group: 'accounts',
      description: 'Identity: stored sign-in tokens. Email codes and reset links are signed by Identity and need no row.',
      columns: [
        c('user_id', 'INT', 'pk fk'),
        c('login_provider', 'NVARCHAR(450)', 'pk'),
        c('name', 'NVARCHAR(450)', 'pk'),
        c('value', 'NVARCHAR(MAX)', 'null')
      ]
    },
    {
      name: 'notifications', group: 'accounts',
      description: 'The bell: invitations, nudges, votes to cast, provider replies and admin notices to a partner.',
      columns: [
        id(),
        c('user_id', 'INT', 'fk', { note: 'Who sees it' }),
        c('actor_id', 'INT', 'fk null', { note: 'Who caused it' }),
        oneOf('kind', ['room_invite', 'your_turn', 'nudge', 'vote_open', 'plan_locked', 'offer', 'reply', 'request_status', 'partner_notice']),
        c('title', 'NVARCHAR(140)'),
        c('detail', 'NVARCHAR(1500)', 'null'),
        c('room_id', 'INT', 'fk null'),
        c('request_id', 'INT', 'fk null'),
        c('partner_id', 'INT', 'fk null', { note: 'The workspace a notice appears in' }),
        c('read_at', 'DATETIME2(0)', 'null'),
        createdAt()
      ],
      checks: [
        { name: 'notice', sql: "kind <> 'partner_notice' OR partner_id IS NOT NULL" },
        { name: 'nudge', sql: "kind <> 'nudge' OR (room_id IS NOT NULL AND actor_id IS NOT NULL)" }
      ],
      indexes: [['user_id', 'read_at']]
    },
    {
      name: 'saved_places', group: 'accounts',
      description: 'Places a user keeps on their profile.',
      columns: [c('user_id', 'INT', 'pk fk'), c('place_id', 'INT', 'pk fk'), createdAt()]
    },

    /* ----- Reference ----- */
    {
      name: 'cities', group: 'reference',
      description: 'Cities offered when planning a room or applying as a partner, with their region.',
      columns: [id(), c('name', 'NVARCHAR(60)', 'uq'), oneOf('region', REGIONS)],
      seed: {
        columns: ['name', 'region'],
        rows: [['Amman', 'central'], ['Irbid', 'north'], ['Ajloun', 'north'], ['Jerash', 'north'], ['Aqaba', 'south'], ['Madaba', 'central'], ['Salt', 'central'], ['Wadi Musa (Petra)', 'south']]
      }
    },
    {
      name: 'tags', group: 'reference',
      description: 'One vocabulary of facts (cuisine, setting, language, occasion…) shared by partners, places and matching.',
      columns: [
        id(),
        oneOf('kind', ['cuisine', 'dietary', 'atmosphere', 'setting', 'activity', 'intensity', 'theme', 'language', 'occasion', 'expertise', 'detail', 'style', 'walking', 'access']),
        c('name', 'NVARCHAR(60)'),
        bit('is_system', 0, '1 for built-in choices, 0 for ones a partner added')
      ],
      uniques: [['kind', 'name']],
      seed: {
        columns: ['kind', 'name', 'is_system'],
        rows: TAGS
      }
    },
    {
      name: 'preference_options', group: 'reference',
      description: 'Every choice in the preference questions, grouped by kind of Gather and question.',
      columns: [
        id(),
        oneOf('gather_type', GATHER_TYPES),
        c('question', 'VARCHAR(20)', '', { note: 'cuisine, mood, walk…' }),
        bit('allows_many', 0, 'Whether the question takes several answers'),
        c('label', 'NVARCHAR(60)'),
        c('sort_order', 'SMALLINT', '', { default: '0' })
      ],
      uniques: [['gather_type', 'question', 'label']],
      seed: { columns: ['gather_type', 'question', 'allows_many', 'label', 'sort_order'], rows: OPTIONS }
    },
    {
      name: 'option_tags', group: 'reference',
      description: 'Which tags satisfy a choice, e.g. “Sports & courts” covers padel and tennis.',
      columns: [c('option_id', 'INT', 'pk fk'), c('tag_id', 'INT', 'pk fk')],
      seed: { columns: ['option_id', 'tag_id'], rows: OPTION_TAGS }
    },

    /* ----- Places ----- */
    {
      name: 'places', group: 'places',
      description: 'Destinations and local picks managed by admins, not owned by a partner.',
      columns: [
        id(),
        c('name', 'NVARCHAR(120)'),
        oneOf('kind', ['destination', 'venue'], 'venue', '', 'Destinations can be guided and recommended for trips'),
        c('category', 'NVARCHAR(80)'),
        c('description', 'NVARCHAR(1000)', 'null'),
        c('city_id', 'INT', 'fk null'),
        c('area', 'NVARCHAR(140)'),
        c('latitude', 'DECIMAL(9,6)', 'null'),
        c('longitude', 'DECIMAL(9,6)', 'null'),
        c('price_label', 'NVARCHAR(60)', 'null'),
        c('price_from', 'DECIMAL(10,2)', 'null', { note: 'Per person, for the group budget limit' }),
        c('mandatory_fee_per_person', 'DECIMAL(10,2)', '', { default: '0', note: 'Always added to the price before the budget check' }),
        c('website_url', 'NVARCHAR(500)', 'null'),
        c('reservation_url', 'NVARCHAR(500)', 'null'),
        c('notes', 'NVARCHAR(1000)', 'null'),
        c('rating', 'DECIMAL(2,1)', 'null', { note: 'Curated from an outside source' }),
        c('rating_count', 'INT', 'null'),
        oneOf('town_section', ['local_favorites', 'things_to_do', 'cultural_spots', 'meeting_places'], null, 'null', 'Where it appears on New to town'),
        oneOf('status', ['review', 'live', 'hidden'], 'review'),
        c('opens_at', 'TIME(0)', 'null', { note: 'Empty means not known' }),
        c('closes_at', 'TIME(0)', 'null'),
        c('closed_weekdays', 'TINYINT', '', { default: '0', note: 'One bit for each weekday' }),
        c('added_by', 'INT', 'fk null'),
        createdAt()
      ],
      checks: [
        { name: 'hours', sql: '(opens_at IS NULL AND closes_at IS NULL) OR (opens_at IS NOT NULL AND closes_at IS NOT NULL AND closes_at > opens_at)' },
        { name: 'closed_weekdays', sql: 'closed_weekdays <= 126' },
        { name: 'rating', sql: 'rating BETWEEN 0 AND 5' },
        { name: 'pin', sql: 'latitude BETWEEN -90 AND 90 AND longitude BETWEEN -180 AND 180' }
      ],
      indexes: [['status', 'kind'], ['city_id']]
    },
    {
      name: 'gallery_photos', group: 'places',
      description: 'Photos or Gather scenes belonging to a place, partner, past event, or event package.',
      columns: [
        id(),
        c('place_id', 'INT', 'fk null'),
        c('partner_id', 'INT', 'fk null'),
        c('partner_event_id', 'INT', 'fk null'),
        c('event_package_id', 'INT', 'fk null'),
        c('url', 'NVARCHAR(500)', 'null'),
        c('scene', 'VARCHAR(20)', 'null'),
        c('palette', 'VARCHAR(20)', 'null'),
        c('caption', 'NVARCHAR(120)', 'null'),
        bit('is_cover', 0),
        c('sort_order', 'SMALLINT', '', { default: '0' })
      ],
      filtered: [
        { name: 'place_cover', columns: ['place_id'], where: 'is_cover = 1 AND place_id IS NOT NULL' },
        { name: 'partner_cover', columns: ['partner_id'], where: 'is_cover = 1 AND partner_id IS NOT NULL' }
      ],
      checks: [
        { name: 'one_owner', sql: '(CASE WHEN place_id IS NULL THEN 0 ELSE 1 END + CASE WHEN partner_id IS NULL THEN 0 ELSE 1 END + CASE WHEN partner_event_id IS NULL THEN 0 ELSE 1 END + CASE WHEN event_package_id IS NULL THEN 0 ELSE 1 END) = 1' },
        { name: 'has_image', sql: 'url IS NOT NULL OR scene IS NOT NULL' }
      ]
    },
    {
      name: 'place_tags', group: 'places',
      description: 'Facts about a place, used for matching.',
      columns: [c('place_id', 'INT', 'pk fk'), c('tag_id', 'INT', 'pk fk')]
    },

    /* ----- Rooms ----- */
    {
      name: 'rooms', group: 'rooms',
      description: 'One Gather: what is planned, when and where, its stage, its optional call and its event brief.',
      columns: [
        id(),
        c('join_code', 'VARCHAR(16)', 'uq', { note: 'The shareable invite link' }),
        c('created_by', 'INT', 'fk'),
        c('name', 'NVARCHAR(100)'),
        oneOf('gather_type', GATHER_TYPES),
        c('note', 'NVARCHAR(1000)', 'null'),
        c('cover_color', 'CHAR(7)', '', { default: "'#3347FF'" }),
        c('city_id', 'INT', 'fk null'),
        oneOf('region', REGIONS, null, 'null', 'Trips only; null means anywhere'),
        c('area', 'NVARCHAR(140)', 'null'),
        c('start_date', 'DATE'),
        c('end_date', 'DATE'),
        oneOf('stage', ['setup', 'prefs', 'recs', 'vote', 'final', 'done'], 'setup'),
        oneOf('moderation', ['active', 'suspended'], 'active'),
        c('moderation_reason', 'NVARCHAR(300)', 'null'),
        bit('wants_guide', 0),
        c('self_guided_by', 'INT', 'fk null', { note: 'Who decided to go on a trip without a guide' }),
        c('self_guided_at', 'DATETIME2(0)', 'null'),
        c('youngest_age', 'TINYINT', 'null', { note: 'Activity rooms: the youngest person who comes' }),
        c('replaces_room_id', 'INT', 'fk null', { note: 'The cancelled plan that this room plans again' }),
        c('event_time', 'TIME(0)', 'null'),
        c('occasion_id', 'INT', 'fk null', { note: 'Event brief: a tag of kind “occasion”' }),
        c('event_budget', 'DECIMAL(10,2)', 'null', { note: 'Event brief: total for the group' }),
        c('guest_count', 'SMALLINT', 'null'),
        oneOf('planning_stage', ['scratch', 'venue_chosen', 'finishing'], null, 'null'),
        oneOf('support', ['full', 'venue_setup', 'decorations', 'space_only'], null, 'null'),
        c('meeting_at', 'DATETIME2(0)', 'null', { note: 'The optional online call' }),
        c('meeting_link', 'NVARCHAR(500)', 'null'),
        c('meeting_by', 'INT', 'fk null'),
        createdAt(),
        c('completed_at', 'DATETIME2(0)', 'null'),
        c('row_version', 'ROWVERSION', '', { note: 'Stops two people overwriting each other' })
      ],
      filtered: [{ name: 'replaces_room_id', columns: ['replaces_room_id'], where: 'replaces_room_id IS NOT NULL' }],
      checks: [
        { name: 'event_time', sql: "event_time IS NULL OR gather_type = 'other'" },
        { name: 'replaces', sql: 'replaces_room_id <> id' },
        { name: 'self_guided', sql: "(self_guided_by IS NULL AND self_guided_at IS NULL) OR (self_guided_by IS NOT NULL AND self_guided_at IS NOT NULL AND gather_type = 'tourism' AND wants_guide = 0)" },
        { name: 'youngest_age', sql: "youngest_age IS NULL OR (gather_type = 'activity' AND youngest_age <= 99)" },
        { name: 'event_brief', sql: "(occasion_id IS NULL AND event_budget IS NULL) OR (gather_type = 'other' AND occasion_id IS NOT NULL AND event_budget IS NOT NULL)" },
        { name: 'event_values', sql: 'event_budget > 0 AND guest_count BETWEEN 1 AND 1000' },
        { name: 'meeting', sql: "(meeting_at IS NULL AND meeting_link IS NULL AND meeting_by IS NULL) OR (meeting_at IS NOT NULL AND meeting_by IS NOT NULL AND meeting_link IS NOT NULL AND meeting_link LIKE 'https://%')" },
        { name: 'dates', sql: 'end_date >= start_date' },
        { name: 'done', sql: "stage <> 'done' OR completed_at IS NOT NULL" },
        { name: 'moderation_reason', sql: "moderation <> 'suspended' OR moderation_reason IS NOT NULL" }
      ],
      indexes: [['created_by'], ['stage', 'moderation']]
    },
    {
      name: 'room_members', group: 'rooms',
      description: 'Everyone invited to or joined in a room, including an email with no account yet.',
      columns: [
        id(),
        c('room_id', 'INT', 'fk'),
        c('user_id', 'INT', 'fk null', { note: 'Null until an invited email registers' }),
        c('email', 'NVARCHAR(254)', 'null', { note: 'Only for invitations by email' }),
        oneOf('role', ['manager', 'member', 'guest'], 'member'),
        oneOf('status', ['invited', 'joined', 'declined', 'revoked'], 'invited'),
        c('invited_by', 'INT', 'fk null', { note: 'Null when they opened the join link' }),
        createdAt(),
        c('joined_at', 'DATETIME2(0)', 'null'),
        c('rsvp', 'NVARCHAR(10)', 'null', { enum: ['going', 'not_going'] }),
        c('pinned_at', 'DATETIME2(0)', 'null', { note: 'When the member pinned this finished Gather on their profile' })
      ],
      uniques: [['id', 'room_id']],
      filtered: [
        { name: 'one_manager', columns: ['room_id'], where: "role = 'manager'" },
        { name: 'person_once', columns: ['room_id', 'user_id'], where: 'user_id IS NOT NULL' },
        { name: 'email_once', columns: ['room_id', 'email'], where: 'email IS NOT NULL' }
      ],
      checks: [
        { name: 'who', sql: 'user_id IS NOT NULL OR email IS NOT NULL' },
        { name: 'joined', sql: "status <> 'joined' OR (joined_at IS NOT NULL AND user_id IS NOT NULL)" }
      ],
      indexes: [['user_id', 'status']]
    },
    {
      name: 'preferences', group: 'rooms',
      description: 'One member’s answers for one room. A draft until it is submitted.',
      columns: [
        id(),
        c('member_id', 'INT', 'fk uq'),
        c('budget', 'DECIMAL(10,2)', '', { note: 'JOD per person; scored, and places over 1.5× the lowest budget are removed' }),
        c('area', 'NVARCHAR(80)', 'null', { note: 'Preferred neighbourhood' }),
        oneOf('region', REGIONS, null, 'null', 'Trips only; null means anywhere'),
        c('max_distance', 'SMALLINT', 'null'),
        c('origin_latitude', 'DECIMAL(9,6)', 'null', { note: 'Optional starting point, rounded by the page to about 1 km' }),
        c('origin_longitude', 'DECIMAL(9,6)', 'null'),
        oneOf('distance_unit', ['km', 'minutes'], 'km'),
        c('details', 'NVARCHAR(1500)', 'null', { note: 'The “anything else?” sentence' }),
        c('limits', 'NVARCHAR(1000)', 'null', { note: 'JSON list of chips read from the sentence, e.g. QUIET' }),
        bit('needs_step_free', 0),
        bit('wish_checked', 0, 'The member checked what Gather understood'),
        c('wishes', 'NVARCHAR(300)', 'null', { note: '“What matters most this time?” Read by the AI on Day 5' }),
        c('wish_focus', 'NVARCHAR(400)', 'null', { note: 'JSON object of focus labels for the current wish' }),
        c('submitted_at', 'DATETIME2(0)', 'null', { note: 'Null means still a draft' }),
        c('updated_at', 'DATETIME2(0)', '', { default: NOW })
      ],
      checks: [
        { name: 'budget', sql: 'budget > 0' },
        { name: 'limits_json', sql: 'ISJSON(limits) = 1' },
        { name: 'wish_focus_json', sql: 'ISJSON(wish_focus) = 1' },
        { name: 'distance', sql: 'max_distance > 0' }
      ]
    },
    {
      name: 'preference_wishes', group: 'rooms',
      description: 'The words a member wants or wants to avoid, checked by that member.',
      columns: [
        c('preference_id', 'INT', 'pk fk'),
        c('tag_id', 'INT', 'pk fk'),
        c('wanted', 'BIT', '', { note: '1 = yes please, 0 = rather not' }),
        bit('from_text', 0, 'Found in the member’s own words')
      ]
    },
    {
      name: 'preference_slots', group: 'rooms',
      description: 'A day a member is free and the hours that work.',
      columns: [
        id(),
        c('preference_id', 'INT', 'fk'),
        c('available_on', 'DATE'),
        c('from_hour', 'TINYINT'),
        c('to_hour', 'TINYINT')
      ],
      uniques: [['preference_id', 'available_on']],
      checks: [{ name: 'hours', sql: 'from_hour >= 9 AND to_hour <= 24 AND to_hour > from_hour' }]
    },
    {
      name: 'preference_choices', group: 'rooms',
      description: 'The options a member tapped.',
      columns: [c('preference_id', 'INT', 'pk fk'), c('option_id', 'INT', 'pk fk')]
    },

    /* ----- Matching ----- */
    {
      name: 'recommendations', group: 'matching',
      description: 'The shortlist of up to three options for a room. The winner also holds the locked final plan.',
      columns: [
        id(),
        c('room_id', 'INT', 'fk'),
        c('rank', 'TINYINT'),
        c('partner_id', 'INT', 'fk null'),
        c('place_id', 'INT', 'fk null'),
        c('session_id', 'INT', 'fk null', { note: 'The activity session that fits the group' }),
        c('tour_id', 'INT', 'fk null'),
        c('departure_id', 'INT', 'fk null'),
        c('request_id', 'INT', 'fk null', { note: 'The request whose event offer is being voted on' }),
        c('title', 'NVARCHAR(120)', '', { note: 'Name at the time, so later renames do not rewrite history' }),
        c('area', 'NVARCHAR(140)', 'null'),
        c('match_score', 'TINYINT'),
        c('estimated_spend', 'DECIMAL(10,2)', 'null'),
        c('reasons', 'NVARCHAR(2000)', 'null', { note: 'JSON list: the “why it fits” lines' }),
        c('scores', 'NVARCHAR(1000)', 'null', { note: 'JSON parts and their maximums; older rows have flat parts' }),
        c('rule_scores', 'NVARCHAR(1000)', 'null', { note: 'JSON rule-scored parts and their maximums' }),
        c('ranked_by', 'VARCHAR(10)', '', { enum: ['rules', 'groq', 'fake'], default: "'rules'" }),
        c('rank_note', 'NVARCHAR(300)', 'null'),
        bit('is_final', 0, 'The locked plan'),
        c('planned_date', 'DATE', 'null'),
        c('planned_time', 'TIME(0)', 'null'),
        c('locked_by', 'INT', 'fk null'),
        c('locked_at', 'DATETIME2(0)', 'null'),
        createdAt()
      ],
      uniques: [['room_id', 'rank'], ['id', 'room_id']],
      filtered: [{ name: 'one_final', columns: ['room_id'], where: 'is_final = 1' }],
      compositeFks: [{ columns: ['request_id', 'room_id'], to: 'partner_requests', refColumns: ['id', 'room_id'] }],
      checks: [
        { name: 'final', sql: '(is_final = 0 AND planned_date IS NULL AND planned_time IS NULL AND locked_by IS NULL AND locked_at IS NULL) OR (is_final = 1 AND planned_date IS NOT NULL AND planned_time IS NOT NULL AND locked_by IS NOT NULL AND locked_at IS NOT NULL)' },
        { name: 'json', sql: '(reasons IS NULL OR ISJSON(reasons) = 1) AND (scores IS NULL OR ISJSON(scores) = 1) AND (rule_scores IS NULL OR ISJSON(rule_scores) = 1)' },
        { name: 'rank', sql: '[rank] BETWEEN 1 AND 3' },
        { name: 'score', sql: 'match_score BETWEEN 0 AND 100' },
        { name: 'one_target', sql: '(partner_id IS NULL AND place_id IS NOT NULL) OR (partner_id IS NOT NULL AND place_id IS NULL)' }
      ]
    },
    {
      name: 'vote_rounds', group: 'matching',
      description: 'A round of sealed voting. A tie opens a second round between the leaders.',
      columns: [
        id(),
        c('room_id', 'INT', 'fk'),
        c('round_no', 'TINYINT'),
        c('is_tie_revote', 'BIT', 'null', { note: 'A tie revote, or a restart after a lost option. Empty on older rounds' }),
        oneOf('status', ['open', 'tied', 'decided', 'reset'], 'open'),
        c('opened_at', 'DATETIME2(0)', '', { default: NOW }),
        c('closed_at', 'DATETIME2(0)', 'null')
      ],
      uniques: [['room_id', 'round_no'], ['id', 'room_id']],
      filtered: [{ name: 'one_open', columns: ['room_id'], where: "status = 'open'" }]
    },
    {
      name: 'vote_round_options', group: 'matching',
      description: 'Which recommendations can be voted for in a round.',
      columns: [
        c('vote_round_id', 'INT', 'pk fk'),
        c('recommendation_id', 'INT', 'pk fk'),
        c('room_id', 'INT', 'fk')
      ],
      compositeFks: [
        { columns: ['vote_round_id', 'room_id'], to: 'vote_rounds', refColumns: ['id', 'room_id'] },
        { columns: ['recommendation_id', 'room_id'], to: 'recommendations', refColumns: ['id', 'room_id'] }
      ]
    },
    {
      name: 'votes', group: 'matching',
      description: 'One member’s sealed vote in one round.',
      columns: [
        id(),
        c('vote_round_id', 'INT', 'fk'),
        c('member_id', 'INT', 'fk'),
        c('recommendation_id', 'INT', 'fk'),
        c('room_id', 'INT', 'fk'),
        c('cast_at', 'DATETIME2(0)', '', { default: NOW })
      ],
      uniques: [['vote_round_id', 'member_id']],
      compositeFks: [
        { columns: ['vote_round_id', 'recommendation_id'], to: 'vote_round_options', refColumns: ['vote_round_id', 'recommendation_id'] },
        { columns: ['vote_round_id', 'room_id'], to: 'vote_rounds', refColumns: ['id', 'room_id'] },
        { columns: ['member_id', 'room_id'], to: 'room_members', refColumns: ['id', 'room_id'] }
      ]
    },

    /* ----- Partners ----- */
    {
      name: 'partner_applications', group: 'partners',
      description: 'The five-step form a business or guide sends. Edited and resent after a rejection.',
      columns: [
        id(),
        c('user_id', 'INT', 'fk null', { note: 'Null until the applicant has an account' }),
        oneOf('partner_type', PARTNER_TYPES),
        oneOf('status', ['pending', 'approved', 'rejected'], 'pending'),
        c('owner_name', 'NVARCHAR(100)'),
        c('business_name', 'NVARCHAR(120)', '', { note: 'For a guide, the guide’s own name' }),
        c('email', 'NVARCHAR(254)'),
        c('phone', 'VARCHAR(20)'),
        c('whatsapp', 'VARCHAR(20)', 'null'),
        c('city_id', 'INT', 'fk'),
        c('area', 'NVARCHAR(140)', 'null'),
        c('street_address', 'NVARCHAR(200)', 'null'),
        c('map_url', 'NVARCHAR(500)', 'null'),
        oneOf('price_range', ['low', 'medium', 'high'], null, 'null', 'Restaurants'),
        oneOf('group_size', ['up_to_6', '7_to_15', '16_plus'], null, 'null', 'Activities'),
        c('answers', 'NVARCHAR(4000)', '', { note: 'JSON of the multiple-choice answers; copied to partner_tags on approval' }),
        c('consented_at', 'DATETIME2(0)'),
        c('submitted_at', 'DATETIME2(0)', '', { default: NOW }),
        c('decision_reason', 'NVARCHAR(1500)', 'null', { note: 'What the applicant sees' }),
        c('reviewed_by', 'INT', 'fk null'),
        c('reviewed_at', 'DATETIME2(0)', 'null')
      ],
      checks: [
        { name: 'guide_whatsapp', sql: "partner_type <> 'guide' OR whatsapp IS NOT NULL" },
        { name: 'answers_json', sql: 'ISJSON(answers) = 1' },
        { name: 'decided', sql: "status = 'pending' OR (reviewed_by IS NOT NULL AND reviewed_at IS NOT NULL)" },
        { name: 'reject_reason', sql: "status <> 'rejected' OR decision_reason IS NOT NULL" },
        { name: 'business_location', sql: "partner_type = 'guide' OR (area IS NOT NULL AND map_url IS NOT NULL)" }
      ],
      indexes: [['status', 'partner_type']]
    },
    {
      name: 'application_proofs', group: 'partners',
      description: 'Verification documents, or a typed answer such as a portfolio link.',
      columns: [
        id(),
        c('application_id', 'INT', 'fk'),
        oneOf('kind', ['registration', 'permit', 'license', 'insurance', 'authority', 'portfolio']),
        c('text_value', 'NVARCHAR(300)', 'null'),
        c('file_name', 'NVARCHAR(200)', 'null'),
        c('file_path', 'NVARCHAR(500)', 'null', { note: 'Private storage, never a public URL' }),
        c('size_bytes', 'INT', 'null'),
        c('uploaded_at', 'DATETIME2(0)', '', { default: NOW })
      ],
      uniques: [['application_id', 'kind']],
      checks: [
        { name: 'has_value', sql: 'text_value IS NOT NULL OR file_path IS NOT NULL' },
        { name: 'size', sql: 'size_bytes BETWEEN 1 AND 1048576' }
      ]
    },
    {
      name: 'partners', group: 'partners',
      description: 'An approved business or guide: its workspace, public profile and settings.',
      columns: [
        id(),
        c('application_id', 'INT', 'fk uq'),
        c('owner_id', 'INT', 'fk'),
        oneOf('partner_type', PARTNER_TYPES),
        oneOf('status', ['active', 'suspended'], 'active'),
        c('suspension_reason', 'NVARCHAR(1500)', 'null'),
        bit('is_published', 0, 'Publishing is the partner’s own choice'),
        c('setup_step', 'TINYINT', '', { default: '0' }),
        c('setup_done_at', 'DATETIME2(0)', 'null'),
        c('name', 'NVARCHAR(120)'),
        c('tagline', 'NVARCHAR(140)', 'null'),
        c('description', 'NVARCHAR(2000)', 'null'),
        c('category', 'NVARCHAR(80)', 'null'),
        oneOf('price_range', ['low', 'medium', 'high'], null, 'null'),
        c('city_id', 'INT', 'fk'),
        c('area', 'NVARCHAR(140)', 'null'),
        c('street_address', 'NVARCHAR(200)', 'null'),
        c('landmark', 'NVARCHAR(140)', 'null'),
        c('map_url', 'NVARCHAR(500)', 'null'),
        c('latitude', 'DECIMAL(9,6)', 'null'),
        c('longitude', 'DECIMAL(9,6)', 'null'),
        c('service_city_ids_json', 'NVARCHAR(500)', 'null', { note: 'Event organisers: extra cities they serve; empty means the home city' }),
        c('mandatory_fee_per_person', 'DECIMAL(10,2)', '', { default: '0', note: 'Always added to the price before the budget check' }),
        c('email', 'NVARCHAR(254)'),
        c('phone', 'VARCHAR(20)'),
        c('whatsapp', 'VARCHAR(20)', 'null'),
        c('experience_years', 'TINYINT', 'null'),
        c('min_group', 'SMALLINT', 'null'),
        c('max_group', 'SMALLINT', 'null'),
        c('gather_seats', 'SMALLINT', 'null', { note: 'Restaurant: seats kept for Gather' }),
        c('visit_minutes', 'SMALLINT', '', { default: '120' }),
        c('tour_notice_hours', 'SMALLINT', '', { default: '24' }),
        c('tours_per_day', 'TINYINT', '', { default: '1' }),
        c('total_seats', 'SMALLINT', 'null'),
        bit('email_alerts', 1),
        bit('auto_reply', 0),
        bit('show_prices', 1),
        bit('accept_groups', 1, 'Off pauses new requests'),
        c('booking_url', 'NVARCHAR(500)', 'null'),
        createdAt()
      ],
      checks: [
        { name: 'gather_seats', sql: 'gather_seats >= 1' },
        { name: 'visit', sql: 'visit_minutes BETWEEN 30 AND 480' },
        { name: 'tours', sql: 'tour_notice_hours BETWEEN 0 AND 720 AND tours_per_day BETWEEN 1 AND 5' },
        { name: 'group', sql: 'min_group >= 1 AND max_group >= min_group' },
        { name: 'seats', sql: 'total_seats >= max_group' },
        { name: 'pin', sql: 'latitude BETWEEN -90 AND 90 AND longitude BETWEEN -180 AND 180' },
        { name: 'suspended_hidden', sql: "status = 'active' OR is_published = 0" },
        { name: 'suspended_reason', sql: "status = 'active' OR suspension_reason IS NOT NULL" },
        { name: 'publish_ready', sql: 'is_published = 0 OR setup_done_at IS NOT NULL' }
      ],
      indexes: [['partner_type', 'is_published'], ['owner_id']]
    },
    {
      name: 'partner_subscriptions', group: 'partners',
      description: 'A month or a year a partner paid for, or the free first month. An admin activates it.',
      columns: [
        id(),
        c('partner_id', 'INT', 'fk'),
        oneOf('plan_code', ['trial', 'monthly', 'yearly']),
        c('price', 'DECIMAL(10,2)', '', { note: 'Price when requested; 0 for the free month' }),
        c('payment_reference', 'NVARCHAR(100)', 'null', { note: 'From the transfer receipt, never card details' }),
        oneOf('status', ['pending', 'active', 'rejected'], 'pending', '', 'Ended and upcoming periods are worked out from the dates'),
        c('reason', 'NVARCHAR(1500)', 'null', { note: 'Why it was rejected' }),
        c('starts_on', 'DATE', 'null'),
        c('ends_on', 'DATE', 'null', { note: 'Last day covered' }),
        c('reviewed_by', 'INT', 'fk null'),
        c('reviewed_at', 'DATETIME2(0)', 'null'),
        createdAt()
      ],
      filtered: [
        { name: 'one_pending', columns: ['partner_id'], where: "status = 'pending'" },
        { name: 'one_trial', columns: ['partner_id'], where: "plan_code = 'trial' AND status <> 'rejected'" }
      ],
      checks: [
        { name: 'payment', sql: "(plan_code = 'trial' AND price = 0) OR (plan_code <> 'trial' AND price > 0 AND payment_reference IS NOT NULL)" },
        { name: 'period', sql: "(status = 'active' AND starts_on IS NOT NULL AND ends_on IS NOT NULL AND ends_on >= starts_on) OR (status <> 'active' AND starts_on IS NULL AND ends_on IS NULL)" },
        { name: 'reviewed', sql: "status = 'pending' OR (reviewed_by IS NOT NULL AND reviewed_at IS NOT NULL)" },
        { name: 'reject_reason', sql: "status <> 'rejected' OR reason IS NOT NULL" }
      ],
      indexes: [['partner_id', 'ends_on'], ['status']]
    },
    {
      name: 'partner_hours', group: 'partners',
      description: 'Opening hours per weekday, with optional rooftop opening.',
      columns: [
        c('partner_id', 'INT', 'pk fk'),
        c('weekday', 'TINYINT', 'pk', { note: '0 is Sunday' }),
        bit('is_closed', 1),
        c('opens_at', 'TIME(0)', 'null'),
        c('closes_at', 'TIME(0)', 'null', { note: 'May be after midnight' }),
        c('rooftop_opens_at', 'TIME(0)', 'null')
      ],
      checks: [
        { name: 'weekday', sql: 'weekday BETWEEN 0 AND 6' },
        { name: 'open_times', sql: 'is_closed = 1 OR (opens_at IS NOT NULL AND closes_at IS NOT NULL AND opens_at <> closes_at)' }
      ]
    },
    {
      name: 'partner_closed_days', group: 'partners',
      description: 'Days on which a partner takes no groups.',
      columns: [
        c('partner_id', 'INT', 'pk fk'),
        c('closed_on', 'DATE', 'pk'),
        c('note', 'NVARCHAR(120)', 'null')
      ]
    },
    {
      name: 'partner_seat_windows', group: 'partners',
      description: 'Special times in which a restaurant keeps another number of seats for Gather.',
      columns: [
        id(),
        c('partner_id', 'INT', 'fk'),
        c('days', 'TINYINT', '', { note: 'One bit for each weekday' }),
        c('from_time', 'TIME(0)'),
        c('to_time', 'TIME(0)'),
        c('seats', 'SMALLINT')
      ],
      checks: [
        { name: 'days', sql: 'days BETWEEN 1 AND 127' },
        { name: 'seats', sql: 'seats >= 0' },
        { name: 'times', sql: 'from_time <> to_time' }
      ]
    },
    {
      name: 'partner_tags', group: 'partners',
      description: 'Facts people can filter by: cuisine, setting, languages, occasions and more.',
      columns: [c('partner_id', 'INT', 'pk fk'), c('tag_id', 'INT', 'pk fk')]
    },
    {
      name: 'partner_daily_stats', group: 'partners',
      description: 'Views per day for Insights. Request counts come from the requests themselves.',
      columns: [
        c('partner_id', 'INT', 'pk fk'),
        c('stat_date', 'DATE', 'pk'),
        c('profile_views', 'INT', '', { default: '0' }),
        c('listing_opens', 'INT', '', { default: '0' })
      ]
    },

    /* ----- Listings ----- */
    {
      name: 'listings', group: 'listings',
      description: 'Anything a partner publishes. Gives moderation, reports and promotions one thing to point at.',
      columns: [
        id(),
        c('partner_id', 'INT', 'fk'),
        oneOf('kind', ['menu_item', 'activity', 'offer', 'guide_place', 'tour', 'service']),
        oneOf('moderation', ['visible', 'hidden'], 'visible'),
        c('hidden_reason', 'NVARCHAR(1500)', 'null'),
        c('moderated_by', 'INT', 'fk null'),
        c('review_requested_at', 'DATETIME2(0)', 'null', { note: 'The partner asked for another look' }),
        createdAt()
      ],
      uniques: [['id', 'partner_id']],
      checks: [{ name: 'reason', sql: "moderation = 'visible' OR hidden_reason IS NOT NULL" }],
      indexes: [['partner_id', 'kind']]
    },
    {
      name: 'listing_tags', group: 'listings',
      description: 'Dietary tags on a dish, useful details on an activity.',
      columns: [c('listing_id', 'INT', 'pk fk'), c('tag_id', 'INT', 'pk fk')]
    },
    {
      name: 'menu_categories', group: 'listings',
      description: 'Sections of a restaurant’s menu.',
      columns: [id(), c('partner_id', 'INT', 'fk'), c('name', 'NVARCHAR(60)'), c('sort_order', 'SMALLINT', '', { default: '0' })],
      uniques: [['partner_id', 'name'], ['id', 'partner_id']]
    },
    {
      name: 'menu_items', group: 'listings',
      description: 'A dish with its price.',
      columns: [
        c('listing_id', 'INT', 'pk fk'),
        c('partner_id', 'INT', 'fk'),
        c('category_id', 'INT', 'fk'),
        c('name', 'NVARCHAR(120)'),
        c('description', 'NVARCHAR(500)', 'null'),
        c('price', 'DECIMAL(10,2)'),
        c('photo_url', 'NVARCHAR(500)', 'null'),
        bit('is_popular', 0, 'Chef’s pick'),
        bit('is_sold_out', 0)
      ],
      uniques: [['listing_id', 'partner_id']],
      checks: [{ name: 'price', sql: 'price > 0' }],
      compositeFks: [
        { columns: ['listing_id', 'partner_id'], to: 'listings', refColumns: ['id', 'partner_id'] },
        { columns: ['category_id', 'partner_id'], to: 'menu_categories', refColumns: ['id', 'partner_id'] }
      ]
    },
    {
      name: 'activities', group: 'listings',
      description: 'Something a group can do at an activity provider.',
      columns: [
        c('listing_id', 'INT', 'pk fk'),
        c('name', 'NVARCHAR(120)'),
        c('category', 'NVARCHAR(80)'),
        c('description', 'NVARCHAR(1000)'),
        c('price', 'DECIMAL(10,2)', '', { note: 'Per person' }),
        c('duration_minutes', 'SMALLINT'),
        c('min_group', 'SMALLINT'),
        c('max_group', 'SMALLINT'),
        c('min_age', 'TINYINT', '', { default: '0' }),
        oneOf('visit_mode', ['walk_in', 'ask_first', 'scheduled'], 'ask_first'),
        c('photo_url', 'NVARCHAR(500)', 'null'),
        oneOf('status', ['active', 'paused'], 'active')
      ],
      checks: [{ name: 'values', sql: 'price >= 0 AND duration_minutes > 0 AND min_group >= 1 AND max_group >= min_group' }]
    },
    {
      name: 'activity_sessions', group: 'listings',
      description: 'A scheduled time for an activity, with its capacity.',
      columns: [
        id(),
        c('activity_id', 'INT', 'fk'),
        c('session_date', 'DATE'),
        c('start_time', 'TIME(0)'),
        c('capacity', 'SMALLINT'),
        c('seats_booked', 'SMALLINT', '', { default: '0', note: 'Updated in the same transaction as session_bookings' }),
        oneOf('status', ['open', 'cancelled'], 'open'),
        c('cancelled_at', 'DATETIME2(0)', 'null'),
        c('cancel_reason', 'NVARCHAR(500)', 'null'),
        c('replacement_session_id', 'INT', 'fk null', { note: 'The session offered instead' }),
        c('row_version', 'ROWVERSION', '', { note: 'Stops two people overwriting each other' })
      ],
      checks: [{ name: 'seats', sql: 'capacity >= 1 AND seats_booked BETWEEN 0 AND capacity' }],
      indexes: [['activity_id', 'session_date', 'start_time']]
    },
    {
      name: 'group_offers', group: 'listings',
      description: 'A percentage off the whole bill or one dish, between two dates.',
      columns: [
        c('listing_id', 'INT', 'pk fk'),
        c('partner_id', 'INT', 'fk'),
        c('menu_item_id', 'INT', 'fk null', { note: 'Null means the whole bill' }),
        c('title', 'NVARCHAR(120)'),
        c('description', 'NVARCHAR(500)', 'null'),
        c('percent_off', 'TINYINT'),
        c('min_group', 'SMALLINT', 'null'),
        c('days', 'TINYINT', '', { default: '127', note: 'One bit for each weekday' }),
        c('from_time', 'TIME(0)', 'null'),
        c('to_time', 'TIME(0)', 'null'),
        bit('terms_checked', 0),
        c('starts_on', 'DATE'),
        c('ends_on', 'DATE'),
        c('ended_at', 'DATETIME2(0)', 'null', { note: 'Ended early by the partner' })
      ],
      checks: [
        { name: 'days', sql: 'days BETWEEN 1 AND 127' },
        { name: 'min_group', sql: 'min_group IS NULL OR min_group >= 1' },
        { name: 'times', sql: '(from_time IS NULL AND to_time IS NULL) OR (from_time IS NOT NULL AND to_time IS NOT NULL AND from_time <> to_time)' },
        { name: 'percent', sql: 'percent_off BETWEEN 1 AND 100' },
        { name: 'dates', sql: 'ends_on >= starts_on' }
      ],
      compositeFks: [
        { columns: ['listing_id', 'partner_id'], to: 'listings', refColumns: ['id', 'partner_id'] },
        { columns: ['menu_item_id', 'partner_id'], to: 'menu_items', refColumns: ['listing_id', 'partner_id'] }
      ]
    },
    {
      name: 'tour_packages', group: 'listings',
      description: 'A complete tour of a guide, with its whole price.',
      columns: [
        c('listing_id', 'INT', 'pk fk'),
        c('partner_id', 'INT', 'fk'),
        c('name', 'NVARCHAR(120)'),
        c('summary', 'NVARCHAR(1000)'),
        c('duration_minutes', 'SMALLINT'),
        bit('fixed_dates', 0, '0 = private tour, 1 = fixed dates with seats'),
        c('group_price', 'DECIMAL(10,2)', '', { default: '0' }),
        c('person_price', 'DECIMAL(10,2)', '', { default: '0' }),
        bit('entry_included', 0),
        c('min_group', 'SMALLINT'),
        c('max_group', 'SMALLINT'),
        c('meeting_point', 'NVARCHAR(200)', 'null'),
        oneOf('transport', ['included', 'own', 'unknown'], 'unknown'),
        c('included', 'NVARCHAR(500)', 'null'),
        c('not_included', 'NVARCHAR(500)', 'null'),
        c('photo_url', 'NVARCHAR(500)', 'null'),
        oneOf('status', ['active', 'paused'], 'active')
      ],
      checks: [
        { name: 'price', sql: 'group_price >= 0 AND person_price >= 0 AND group_price + person_price > 0' },
        { name: 'values', sql: 'duration_minutes BETWEEN 30 AND 840 AND min_group >= 1 AND max_group >= min_group' }
      ],
      compositeFks: [{ columns: ['listing_id', 'partner_id'], to: 'listings', refColumns: ['id', 'partner_id'] }]
    },
    {
      name: 'tour_stops', group: 'listings',
      description: 'The places of a tour in their order.',
      columns: [
        id(),
        c('tour_id', 'INT', 'fk'),
        c('place_id', 'INT', 'fk'),
        c('position', 'TINYINT'),
        c('note', 'NVARCHAR(300)', 'null')
      ],
      uniques: [['tour_id', 'place_id']]
    },
    {
      name: 'tour_departures', group: 'listings',
      description: 'A fixed date of a tour with its seats. A cancelled date stays, with the reason.',
      columns: [
        id(),
        c('tour_id', 'INT', 'fk'),
        c('starts_on', 'DATE'),
        c('start_time', 'TIME(0)'),
        c('seats', 'SMALLINT'),
        c('other_seats', 'SMALLINT', '', { default: '0', note: 'Seats sold outside Gather' }),
        oneOf('status', ['open', 'cancelled'], 'open'),
        c('cancelled_at', 'DATETIME2(0)', 'null'),
        c('cancel_reason', 'NVARCHAR(500)', 'null')
      ],
      filtered: [{ name: 'one_open', columns: ['tour_id', 'starts_on', 'start_time'], where: "status = 'open'" }],
      checks: [{ name: 'seats', sql: 'seats >= 1 AND other_seats BETWEEN 0 AND seats' }]
    },
    {
      name: 'guide_places', group: 'listings',
      description: 'A destination a guide covers and the rate for it.',
      columns: [
        c('listing_id', 'INT', 'pk fk'),
        c('partner_id', 'INT', 'fk'),
        c('place_id', 'INT', 'fk'),
        c('rate', 'DECIMAL(10,2)'),
        oneOf('rate_unit', ['hour', 'session', 'group'], 'session'),
        c('duration_hours', 'DECIMAL(4,1)', 'null'),
        c('notes', 'NVARCHAR(500)', 'null'),
        c('offer_text', 'NVARCHAR(200)', 'null')
      ],
      uniques: [['partner_id', 'place_id']],
      checks: [{ name: 'values', sql: 'rate > 0 AND duration_hours > 0' }],
      compositeFks: [{ columns: ['listing_id', 'partner_id'], to: 'listings', refColumns: ['id', 'partner_id'] }]
    },
    {
      name: 'partner_services', group: 'listings',
      description: 'How a guide or event manager helps: coverage, scope, pricing, availability.',
      columns: [
        c('listing_id', 'INT', 'pk fk'),
        c('partner_id', 'INT', 'fk uq'),
        c('coverage_area', 'NVARCHAR(300)', 'null'),
        c('scope', 'NVARCHAR(2000)'),
        c('pricing', 'NVARCHAR(300)', 'null'),
        c('availability', 'NVARCHAR(300)'),
        bit('is_active', 1)
      ],
      compositeFks: [{ columns: ['listing_id', 'partner_id'], to: 'listings', refColumns: ['id', 'partner_id'] }]
    },
    {
      name: 'event_packages', group: 'listings',
      description: 'An event manager package with included services, a base price and an optional gallery.',
      columns: [
        id(),
        c('partner_id', 'INT', 'fk'),
        c('title', 'NVARCHAR(120)'),
        c('included', 'NVARCHAR(2000)'),
        c('price', 'DECIMAL(10,2)'),
        c('sort_order', 'SMALLINT', '', { default: '0' }),
        bit('is_hidden', 0)
      ],
      indexes: [['partner_id']],
      checks: [{ name: 'price', sql: 'price > 0' }]
    },
    {
      name: 'partner_events', group: 'listings',
      description: 'An event previously held by an event manager, with its own gallery.',
      columns: [
        id(),
        c('partner_id', 'INT', 'fk'),
        c('title', 'NVARCHAR(120)'),
        c('held_on', 'DATE'),
        c('description', 'NVARCHAR(2000)')
      ],
      indexes: [['partner_id']]
    },
    {
      name: 'event_settings', group: 'listings',
      description: 'The rules of an event organiser.',
      columns: [
        c('partner_id', 'INT', 'pk fk'),
        c('events_per_day', 'TINYINT'),
        c('minimum_order', 'DECIMAL(10,2)', 'null'),
        c('offer_days', 'TINYINT', '', { note: 'How many days the prices hold' }),
        c('cancellation_policy', 'NVARCHAR(1000)', 'null')
      ],
      checks: [
        { name: 'events_per_day', sql: 'events_per_day BETWEEN 1 AND 20' },
        { name: 'minimum_order', sql: 'minimum_order IS NULL OR minimum_order > 0' },
        { name: 'offer_days', sql: 'offer_days BETWEEN 1 AND 60' }
      ]
    },
    {
      name: 'event_features', group: 'listings',
      description: 'A priced add-on charged once per event or per guest.',
      columns: [
        id(),
        c('partner_id', 'INT', 'fk'),
        c('name', 'NVARCHAR(120)'),
        c('price', 'DECIMAL(10,2)'),
        oneOf('unit', ['per_item', 'per_guest', 'per_event', 'per_hour']),
        oneOf('category', ['furniture', 'decoration', 'flowers', 'balloons', 'lighting', 'sound', 'photography', 'catering', 'entertainment', 'staff', 'delivery', 'other'], 'other'),
        c('description', 'NVARCHAR(500)', 'null'),
        c('image_url', 'VARCHAR(300)', 'null'),
        c('available', 'INT', 'null', { note: 'Stock for one day. Empty means no limit' }),
        bit('always_included', 0),
        bit('is_hidden', 0)
      ],
      indexes: [['partner_id']],
      checks: [{ name: 'available', sql: 'available IS NULL OR available >= 0' },
        { name: 'price', sql: 'price > 0' }]
    },
    {
      name: 'promotions', group: 'listings',
      description: 'A request to feature a listing, reviewed by an admin. Not used yet: partners pay by subscription.',
      columns: [
        id(),
        c('listing_id', 'INT', 'fk'),
        c('days', 'SMALLINT', '', { note: '7, 14 or 30 days' }),
        oneOf('placement', ['group_plans', 'home_spotlight']),
        c('price', 'DECIMAL(10,2)', '', { note: 'Price when requested' }),
        c('note', 'NVARCHAR(500)', 'null'),
        oneOf('status', ['pending', 'approved', 'rejected', 'ended'], 'pending'),
        c('reason', 'NVARCHAR(1500)', 'null'),
        c('reviewed_by', 'INT', 'fk null'),
        c('starts_at', 'DATETIME2(0)', 'null'),
        c('ends_at', 'DATETIME2(0)', 'null'),
        createdAt()
      ],
      filtered: [{ name: 'one_live', columns: ['listing_id'], where: "status IN ('pending', 'approved')" }],
      checks: [{ name: 'days', sql: 'days IN (7, 14, 30) AND price >= 0' }, { name: 'reason', sql: "status NOT IN ('rejected', 'ended') OR reason IS NOT NULL" }]
    },

    /* ----- Requests ----- */
    {
      name: 'partner_requests', group: 'requests',
      description: 'A room’s reservation request or event brief sent to one partner.',
      columns: [
        id(),
        c('room_id', 'INT', 'fk'),
        c('partner_id', 'INT', 'fk'),
        c('requested_by', 'INT', 'fk'),
        oneOf('intent', ['reservation', 'brief'], 'reservation', '', 'A brief becomes a reservation once the group picks its offer'),
        oneOf('status', ['new', 'in_progress', 'confirmed', 'declined', 'withdrawn', 'cancelled', 'expired', 'closed'], 'new'),
        c('requested_date', 'DATE'),
        c('requested_time', 'TIME(0)', 'null'),
        c('group_size', 'SMALLINT'),
        c('total_budget', 'DECIMAL(10,2)'),
        c('session_id', 'INT', 'fk null'),
        c('guide_place_id', 'INT', 'fk null'),
        c('tour_id', 'INT', 'fk null'),
        c('departure_id', 'INT', 'fk null', { note: 'A fixed date of the tour' }),
        c('language_id', 'INT', 'fk null', { note: 'Preferred guide language, a tag' }),
        c('note', 'NVARCHAR(2000)', 'null'),
        c('visit_minutes', 'SMALLINT', 'null'),
        c('unit_price', 'DECIMAL(10,2)', 'null', { note: 'Price per person when it was sent' }),
        c('discount_title', 'NVARCHAR(120)', 'null'),
        c('discount_percent', 'TINYINT', 'null'),
        c('offer_total', 'DECIMAL(10,2)', 'null', { note: 'Event offer: total price' }),
        c('offer_includes', 'NVARCHAR(2000)', 'null'),
        c('offer_date', 'DATE', 'null'),
        c('offered_at', 'DATETIME2(0)', 'null'),
        c('offer_version', 'INT', 'null'),
        createdAt(),
        c('updated_at', 'DATETIME2(0)', '', { default: NOW })
      ],
      uniques: [['id', 'room_id']],
      filtered: [{ name: 'one_live', columns: ['room_id', 'partner_id'], where: "status IN ('new', 'in_progress', 'confirmed')" }],
      checks: [
        { name: 'values', sql: 'group_size >= 1 AND total_budget > 0' },
        { name: 'offer', sql: '(offer_total IS NULL AND offer_includes IS NULL AND offer_date IS NULL AND offered_at IS NULL) OR (offer_total > 0 AND offer_total IS NOT NULL AND offer_includes IS NOT NULL AND offer_date IS NOT NULL AND offered_at IS NOT NULL)' },
        { name: 'brief_first', sql: "intent <> 'brief' OR status <> 'confirmed'" }
      ],
      indexes: [['partner_id', 'status']]
    },
    {
      name: 'request_events', group: 'requests',
      description: 'The history of a request: every step with its time, person and reason.',
      columns: [
        id(),
        c('request_id', 'INT', 'fk'),
        oneOf('kind', ['created', 'status', 'offer', 'imported', 'opened', 'approved', 'taken_back']),
        oneOf('from_status', ['new', 'in_progress', 'confirmed', 'declined', 'withdrawn', 'cancelled', 'expired', 'closed'], null, 'null'),
        oneOf('to_status', ['new', 'in_progress', 'confirmed', 'declined', 'withdrawn', 'cancelled', 'expired', 'closed']),
        c('actor_id', 'INT', 'fk null'),
        oneOf('side', ['group', 'partner', 'system']),
        c('reason', 'NVARCHAR(1000)', 'null'),
        createdAt()
      ]
    },
    {
      name: 'event_studios', group: 'requests',
      description: 'The private studio of one event request: whose turn it is, and the draft not sent yet.',
      columns: [
        c('request_id', 'INT', 'pk fk'),
        oneOf('turn', ['customer', 'organiser']),
        c('turn_since', 'DATETIME2(0)'),
        c('draft', 'NVARCHAR(MAX)', 'null'),
        c('draft_at', 'DATETIME2(0)', 'null'),
        c('opened_at', 'DATETIME2(0)'),
        c('stamp', 'INT', '', { note: 'Grows with every change' })
      ]
    },
    {
      name: 'event_proposals', group: 'requests',
      description: 'One sent version of an event, with the approval of both sides.',
      columns: [
        id(),
        c('request_id', 'INT', 'fk'),
        c('version', 'INT'),
        oneOf('side', ['customer', 'organiser']),
        c('author_id', 'INT', 'fk'),
        c('total', 'DECIMAL(10,2)'),
        c('note', 'NVARCHAR(500)', 'null'),
        c('cancellation_policy', 'NVARCHAR(1000)', 'null'),
        c('created_at', 'DATETIME2(0)'),
        c('organiser_approved_at', 'DATETIME2(0)', 'null'),
        c('customer_approved_at', 'DATETIME2(0)', 'null'),
        c('valid_until', 'DATETIME2(0)', 'null', { note: 'Until when the prices hold' }),
        c('extra_accepted', 'DECIMAL(10,2)', 'null', { note: 'Amount above the budget the customer accepted' })
      ],
      uniques: [['request_id', 'version']],
      checks: [{ name: 'values', sql: 'version >= 1 AND total > 0 AND (extra_accepted IS NULL OR extra_accepted > 0)' }]
    },
    {
      name: 'request_messages', group: 'requests',
      description: 'The conversation between the group and the partner about one request.',
      columns: [
        id(),
        c('request_id', 'INT', 'fk'),
        c('sender_id', 'INT', 'fk'),
        oneOf('side', ['group', 'partner']),
        c('body', 'NVARCHAR(1500)'),
        c('offer_version', 'INT', 'null', { note: 'Set on an offer card' }),
        c('read_at', 'DATETIME2(0)', 'null'),
        createdAt()
      ],
      indexes: [['request_id', 'created_at']]
    },
    {
      name: 'offer_items', group: 'requests',
      description: 'Price and label snapshots for each version of an event offer.',
      columns: [
        id(),
        c('request_id', 'INT', 'fk'),
        c('version', 'INT'),
        oneOf('kind', ['package', 'feature'], null, '', null, 20),
        c('source_id', 'INT', '', { polymorphic: true, note: 'Package or feature id, selected by kind' }),
        c('label', 'NVARCHAR(120)'),
        c('unit_price', 'DECIMAL(10,2)'),
        oneOf('unit', ['per_item', 'per_guest', 'per_event', 'per_hour'], null, '', null, 20),
        c('quantity', 'SMALLINT'),
        c('note', 'NVARCHAR(200)', 'null'),
        c('line_total', 'DECIMAL(10,2)')
      ],
      checks: [{ name: 'values', sql: 'version >= 1 AND unit_price > 0 AND quantity >= 1' }],
      indexes: [['request_id', 'version']]
    },
    {
      name: 'session_bookings', group: 'requests',
      description: 'Seats held on a session, from a confirmed request or typed in by the partner.',
      columns: [
        id(),
        c('session_id', 'INT', 'fk'),
        c('request_id', 'INT', 'fk null uq', { note: 'Null for a booking recorded by hand' }),
        c('guest_name', 'NVARCHAR(100)', 'null'),
        c('seats', 'SMALLINT'),
        createdAt(),
        c('released_at', 'DATETIME2(0)', 'null', { note: 'Set when the confirmation is undone' })
      ],
      checks: [
        { name: 'seats', sql: 'seats >= 1' },
        { name: 'who', sql: 'request_id IS NOT NULL OR guest_name IS NOT NULL' }
      ],
      indexes: [['session_id']]
    },

    /* ----- Memories ----- */
    {
      name: 'albums', group: 'memories',
      description: 'The shared gallery of a completed room and how it is styled.',
      columns: [
        id(),
        c('room_id', 'INT', 'fk uq'),
        c('title', 'NVARCHAR(100)'),
        c('sticky_note', 'NVARCHAR(70)', 'null'),
        oneOf('theme', ['scrapbook', 'sunny', 'lilac', 'midnight', 'garden', 'cobalt'], 'scrapbook'),
        oneOf('layout', ['scrap', 'collage', 'polaroid', 'wall'], 'scrap'),
        c('background', 'CHAR(7)', '', { default: "'#F5EEDF'" }),
        c('accent', 'CHAR(7)', '', { default: "'#FF6A4D'" }),
        oneOf('texture', ['paper', 'dots', 'grid', 'lines', 'stars', 'none'], 'paper'),
        oneOf('frame', ['pola', 'print', 'bare'], 'pola'),
        bit('show_tape', 1),
        bit('show_pins', 0),
        bit('show_doodles', 1),
        bit('show_extras', 1),
        createdAt()
      ]
    },
    {
      name: 'photos', group: 'memories',
      description: 'A photo on a profile, or in a shared gallery when it has an album.',
      columns: [
        id(),
        c('user_id', 'INT', 'fk', { note: 'Who added it' }),
        c('album_id', 'INT', 'fk null', { note: 'Null means a profile post' }),
        c('source_photo_id', 'INT', 'fk null', { note: 'The profile post it was shared from' }),
        c('url', 'NVARCHAR(500)'),
        c('caption', 'NVARCHAR(60)', 'null'),
        c('location', 'NVARCHAR(140)', 'null'),
        c('aspect_ratio', 'DECIMAL(5,3)', 'null'),
        c('rotation', 'SMALLINT', '', { default: '0', note: 'Gallery only, like size and look' }),
        oneOf('size', ['s', 'm', 'l'], 'm'),
        oneOf('look', ['none', 'warm', 'fade', 'bw', 'pop'], 'none'),
        c('sort_order', 'SMALLINT', '', { default: '0' }),
        c('removed_at', 'DATETIME2(0)', 'null', { note: 'Taken down after a report' }),
        createdAt()
      ],
      filtered: [{ name: 'shared_once', columns: ['album_id', 'source_photo_id'], where: 'source_photo_id IS NOT NULL' }],
      checks: [
        { name: 'tilt', sql: 'rotation BETWEEN -14 AND 14' },
        { name: 'shared', sql: 'source_photo_id IS NULL OR album_id IS NOT NULL' }
      ],
      indexes: [['user_id', 'created_at'], ['album_id']]
    },
    {
      name: 'photo_tags', group: 'memories',
      description: 'People tagged in a photo.',
      columns: [c('photo_id', 'INT', 'pk fk'), c('user_id', 'INT', 'pk fk')]
    },
    {
      name: 'photo_likes', group: 'memories',
      description: 'Hearts on a photo.',
      columns: [c('photo_id', 'INT', 'pk fk'), c('user_id', 'INT', 'pk fk'), createdAt()]
    },

    /* ----- Administration ----- */
    {
      name: 'reports', group: 'admin',
      description: 'A report about one photo, one room or one partner listing.',
      columns: [
        id(),
        c('reporter_id', 'INT', 'fk'),
        c('photo_id', 'INT', 'fk null'),
        c('room_id', 'INT', 'fk null'),
        c('listing_id', 'INT', 'fk null'),
        oneOf('reason', ['no_permission', 'inappropriate', 'harassment', 'spam', 'other']),
        c('context', 'NVARCHAR(300)', 'null'),
        oneOf('status', ['open', 'dismissed', 'removed'], 'open'),
        c('reviewed_by', 'INT', 'fk null'),
        c('reviewed_at', 'DATETIME2(0)', 'null'),
        createdAt()
      ],
      checks: [
        {
          name: 'one_target',
          sql: '(CASE WHEN photo_id IS NULL THEN 0 ELSE 1 END + CASE WHEN room_id IS NULL THEN 0 ELSE 1 END + CASE WHEN listing_id IS NULL THEN 0 ELSE 1 END) = 1'
        },
        { name: 'reviewed', sql: "status = 'open' OR (reviewed_by IS NOT NULL AND reviewed_at IS NOT NULL)" }
      ],
      indexes: [['status', 'created_at']]
    },
    {
      name: 'mail_quota_buckets', group: 'admin',
      description: 'How many emails were sent per sender, recipient and network address in the current time window.',
      columns: [
        c('key', 'VARCHAR(80)', 'pk', { note: 'Kind of email plus a hash, never the address itself' }),
        c('expires_at', 'DATETIME2(7)'),
        c('used', 'INT')
      ],
      indexes: [['expires_at']]
    },
    {
      name: 'site_settings', group: 'admin',
      description: 'The single row behind the admin Settings page.',
      columns: [
        c('settings_id', 'TINYINT', 'pk'),
        c('site_name', 'NVARCHAR(60)', '', { default: "N'Gather'" }),
        c('contact_email', 'NVARCHAR(254)', 'null'),
        c('logo_url', 'NVARCHAR(500)', 'null'),
        c('primary_color', 'CHAR(7)', '', { default: "'#3347FF'" }),
        c('secondary_color', 'CHAR(7)', '', { default: "'#FFE17A'" }),
        c('hero_title', 'NVARCHAR(140)', 'null'),
        c('hero_description', 'NVARCHAR(500)', 'null'),
        c('hero_image_url', 'NVARCHAR(500)', 'null'),
        c('section_text', 'NVARCHAR(500)', 'null'),
        c('feature_text', 'NVARCHAR(500)', 'null'),
        c('partner_monthly_price', 'DECIMAL(10,2)', '', { default: '15', note: 'JOD, one month of a partner subscription' }),
        c('partner_yearly_price', 'DECIMAL(10,2)', '', { default: '150', note: 'JOD, twelve months' }),
        c('max_participants', 'SMALLINT', '', { default: '20' }),
        bit('maintenance_mode', 0),
        bit('signups_open', 1),
        bit('require_verification', 1),
        bit('galleries_on', 1),
        bit('meetings_on', 1),
        bit('review_new_places', 1),
        bit('photo_reporting_on', 1),
        bit('sealed_voting', 1),
        bit('weekly_digest', 0),
        c('updated_by', 'INT', 'fk null'),
        c('updated_at', 'DATETIME2(0)', '', { default: NOW })
      ],
      checks: [
        { name: 'single_row', sql: 'settings_id = 1' },
        { name: 'participants', sql: 'max_participants >= 2' },
        { name: 'prices', sql: 'partner_monthly_price > 0 AND partner_yearly_price > 0' }
      ],
      seed: { columns: ['settings_id'], rows: [[1]] }
    }
  ];

  /* ---------- RELATIONSHIPS ---------- */

  var relationships = [
    r('users', 'city_id', 'cities', 'zeroMany', 'zeroOne', 'lives in'),
    r('user_roles', 'user_id', 'users', 'zeroMany', 'one', 'given to', CASCADE),
    r('user_roles', 'role_id', 'roles', 'zeroMany', 'one', 'grants', CASCADE),
    r('user_claims', 'user_id', 'users', 'zeroMany', 'one', 'describes', CASCADE),
    r('role_claims', 'role_id', 'roles', 'zeroMany', 'one', 'describes', CASCADE),
    r('user_logins', 'user_id', 'users', 'zeroMany', 'one', 'signs in', CASCADE),
    r('user_tokens', 'user_id', 'users', 'zeroMany', 'one', 'belongs to', CASCADE),
    r('notifications', 'user_id', 'users', 'zeroMany', 'one', 'sent to'),
    r('notifications', 'actor_id', 'users', 'zeroMany', 'zeroOne', 'caused by'),
    r('notifications', 'room_id', 'rooms', 'zeroMany', 'zeroOne', 'about'),
    r('notifications', 'request_id', 'partner_requests', 'zeroMany', 'zeroOne', 'about'),
    r('notifications', 'partner_id', 'partners', 'zeroMany', 'zeroOne', 'notice for'),
    r('saved_places', 'user_id', 'users', 'zeroMany', 'one', 'saved by'),
    r('saved_places', 'place_id', 'places', 'zeroMany', 'one', 'keeps'),

    r('option_tags', 'option_id', 'preference_options', 'zeroMany', 'one', 'explains', CASCADE),
    r('option_tags', 'tag_id', 'tags', 'zeroMany', 'one', 'matches'),

    r('places', 'city_id', 'cities', 'zeroMany', 'zeroOne', 'located in'),
    r('places', 'added_by', 'users', 'zeroMany', 'zeroOne', 'added by'),
    r('place_tags', 'place_id', 'places', 'zeroMany', 'one', 'describes', CASCADE),
    r('place_tags', 'tag_id', 'tags', 'zeroMany', 'one', 'uses'),
    r('gallery_photos', 'place_id', 'places', 'zeroMany', 'zeroOne', 'shows', CASCADE),
    r('gallery_photos', 'partner_id', 'partners', 'zeroMany', 'zeroOne', 'shows'),
    r('gallery_photos', 'partner_event_id', 'partner_events', 'zeroMany', 'zeroOne', 'shows'),
    r('gallery_photos', 'event_package_id', 'event_packages', 'zeroMany', 'zeroOne', 'shows'),

    r('rooms', 'created_by', 'users', 'zeroMany', 'one', 'created by'),
    r('rooms', 'city_id', 'cities', 'zeroMany', 'zeroOne', 'planned in'),
    r('rooms', 'occasion_id', 'tags', 'zeroMany', 'zeroOne', 'celebrates'),
    r('rooms', 'meeting_by', 'users', 'zeroMany', 'zeroOne', 'call set by'),
    r('room_members', 'room_id', 'rooms', 'many', 'one', 'belongs to'),
    r('room_members', 'user_id', 'users', 'zeroMany', 'zeroOne', 'is'),
    r('room_members', 'invited_by', 'users', 'zeroMany', 'zeroOne', 'invited by'),
    r('preferences', 'member_id', 'room_members', 'zeroOne', 'one', 'given by'),
    r('preference_slots', 'preference_id', 'preferences', 'zeroMany', 'one', 'free times of', CASCADE),
    r('preference_choices', 'preference_id', 'preferences', 'zeroMany', 'one', 'picked in', CASCADE),
    r('preference_choices', 'option_id', 'preference_options', 'zeroMany', 'one', 'picks'),

    r('recommendations', 'room_id', 'rooms', 'zeroMany', 'one', 'suggested to'),
    r('recommendations', 'partner_id', 'partners', 'zeroMany', 'zeroOne', 'suggests'),
    r('recommendations', 'place_id', 'places', 'zeroMany', 'zeroOne', 'suggests'),
    r('recommendations', 'session_id', 'activity_sessions', 'zeroMany', 'zeroOne', 'fits'),
    r('recommendations', 'request_id', 'partner_requests', 'zeroMany', 'zeroOne', 'priced by'),
    r('recommendations', 'locked_by', 'users', 'zeroMany', 'zeroOne', 'locked by'),
    r('vote_rounds', 'room_id', 'rooms', 'zeroMany', 'one', 'held in'),
    r('vote_round_options', 'vote_round_id', 'vote_rounds', 'many', 'one', 'offered in'),
    r('vote_round_options', 'recommendation_id', 'recommendations', 'zeroMany', 'one', 'offers'),
    r('vote_round_options', 'room_id', 'rooms', 'zeroMany', 'one', 'in'),
    r('votes', 'vote_round_id', 'vote_rounds', 'zeroMany', 'one', 'cast in'),
    r('votes', 'member_id', 'room_members', 'zeroMany', 'one', 'cast by'),
    r('votes', 'recommendation_id', 'recommendations', 'zeroMany', 'one', 'chooses'),
    r('votes', 'room_id', 'rooms', 'zeroMany', 'one', 'in'),

    r('partner_applications', 'user_id', 'users', 'zeroMany', 'zeroOne', 'sent by'),
    r('partner_applications', 'city_id', 'cities', 'zeroMany', 'one', 'based in'),
    r('partner_applications', 'reviewed_by', 'users', 'zeroMany', 'zeroOne', 'reviewed by'),
    r('application_proofs', 'application_id', 'partner_applications', 'zeroMany', 'one', 'proves', CASCADE),
    r('partners', 'application_id', 'partner_applications', 'zeroOne', 'one', 'approved from'),
    r('partners', 'owner_id', 'users', 'zeroMany', 'one', 'owned by'),
    r('partners', 'city_id', 'cities', 'zeroMany', 'one', 'based in'),
    r('partner_subscriptions', 'partner_id', 'partners', 'zeroMany', 'one', 'pays for'),
    r('partner_subscriptions', 'reviewed_by', 'users', 'zeroMany', 'zeroOne', 'reviewed by'),
    r('partner_hours', 'partner_id', 'partners', 'zeroMany', 'one', 'opening of'),
    r('partner_tags', 'partner_id', 'partners', 'zeroMany', 'one', 'describes'),
    r('partner_tags', 'tag_id', 'tags', 'zeroMany', 'one', 'uses'),
    r('partner_daily_stats', 'partner_id', 'partners', 'zeroMany', 'one', 'measures'),

    r('listings', 'partner_id', 'partners', 'zeroMany', 'one', 'published by'),
    r('listings', 'moderated_by', 'users', 'zeroMany', 'zeroOne', 'moderated by'),
    r('listing_tags', 'listing_id', 'listings', 'zeroMany', 'one', 'describes', CASCADE),
    r('listing_tags', 'tag_id', 'tags', 'zeroMany', 'one', 'uses'),
    r('menu_categories', 'partner_id', 'partners', 'zeroMany', 'one', 'menu of'),
    r('menu_items', 'listing_id', 'listings', 'zeroOne', 'one', 'is a'),
    r('menu_items', 'partner_id', 'partners', 'zeroMany', 'one', 'served by'),
    r('menu_items', 'category_id', 'menu_categories', 'zeroMany', 'one', 'grouped in'),
    r('activities', 'listing_id', 'listings', 'zeroOne', 'one', 'is a'),
    r('activity_sessions', 'activity_id', 'activities', 'zeroMany', 'one', 'schedules', CASCADE),
    r('group_offers', 'listing_id', 'listings', 'zeroOne', 'one', 'is a'),
    r('group_offers', 'partner_id', 'partners', 'zeroMany', 'one', 'made by'),
    r('group_offers', 'menu_item_id', 'menu_items', 'zeroMany', 'zeroOne', 'discounts'),
    r('guide_places', 'listing_id', 'listings', 'zeroOne', 'one', 'is a'),
    r('guide_places', 'partner_id', 'partners', 'zeroMany', 'one', 'guided by'),
    r('guide_places', 'place_id', 'places', 'zeroMany', 'one', 'covers'),
    r('partner_services', 'listing_id', 'listings', 'zeroOne', 'one', 'is a'),
    r('partner_services', 'partner_id', 'partners', 'zeroOne', 'one', 'offered by'),
    r('event_packages', 'partner_id', 'partners', 'zeroMany', 'one', 'offered by'),
    r('partner_events', 'partner_id', 'partners', 'zeroMany', 'one', 'held by'),
    r('event_features', 'partner_id', 'partners', 'zeroMany', 'one', 'offered by'),
    r('promotions', 'listing_id', 'listings', 'zeroMany', 'one', 'features'),
    r('promotions', 'reviewed_by', 'users', 'zeroMany', 'zeroOne', 'reviewed by'),

    r('partner_requests', 'room_id', 'rooms', 'zeroMany', 'one', 'sent for'),
    r('partner_requests', 'partner_id', 'partners', 'zeroMany', 'one', 'sent to'),
    r('partner_requests', 'requested_by', 'users', 'zeroMany', 'one', 'sent by'),
    r('partner_requests', 'session_id', 'activity_sessions', 'zeroMany', 'zeroOne', 'asks for'),
    r('preference_wishes', 'preference_id', 'preferences', 'zeroMany', 'one', 'belongs to', CASCADE),
    r('preference_wishes', 'tag_id', 'tags', 'zeroMany', 'one', 'names'),
    r('rooms', 'self_guided_by', 'users', 'zeroMany', 'zeroOne', 'decided by'),
    r('rooms', 'replaces_room_id', 'rooms', 'zeroMany', 'zeroOne', 'plans again'),
    r('recommendations', 'tour_id', 'tour_packages', 'zeroMany', 'zeroOne', 'suggests'),
    r('recommendations', 'departure_id', 'tour_departures', 'zeroMany', 'zeroOne', 'on date'),
    r('partner_closed_days', 'partner_id', 'partners', 'zeroMany', 'one', 'closes'),
    r('partner_seat_windows', 'partner_id', 'partners', 'zeroMany', 'one', 'limits'),
    r('activity_sessions', 'replacement_session_id', 'activity_sessions', 'zeroMany', 'zeroOne', 'replaced by'),
    r('tour_packages', 'listing_id', 'listings', 'zeroOne', 'one', 'is a'),
    r('tour_packages', 'partner_id', 'partners', 'zeroMany', 'one', 'guided by'),
    r('tour_stops', 'tour_id', 'tour_packages', 'zeroMany', 'one', 'part of', CASCADE),
    r('tour_stops', 'place_id', 'places', 'zeroMany', 'one', 'visits'),
    r('tour_departures', 'tour_id', 'tour_packages', 'zeroMany', 'one', 'date of'),
    r('event_settings', 'partner_id', 'partners', 'zeroOne', 'one', 'rules of'),
    r('partner_requests', 'tour_id', 'tour_packages', 'zeroMany', 'zeroOne', 'asks for'),
    r('partner_requests', 'departure_id', 'tour_departures', 'zeroMany', 'zeroOne', 'on date'),
    r('request_events', 'request_id', 'partner_requests', 'zeroMany', 'one', 'history of'),
    r('request_events', 'actor_id', 'users', 'zeroMany', 'zeroOne', 'done by'),
    r('event_studios', 'request_id', 'partner_requests', 'zeroOne', 'one', 'opened for'),
    r('event_proposals', 'request_id', 'partner_requests', 'zeroMany', 'one', 'version of'),
    r('event_proposals', 'author_id', 'users', 'zeroMany', 'one', 'sent by'),
    r('partner_requests', 'guide_place_id', 'guide_places', 'zeroMany', 'zeroOne', 'asks for'),
    r('partner_requests', 'language_id', 'tags', 'zeroMany', 'zeroOne', 'spoken in'),
    r('offer_items', 'request_id', 'partner_requests', 'zeroMany', 'one', 'quotes'),
    r('request_messages', 'request_id', 'partner_requests', 'zeroMany', 'one', 'about'),
    r('request_messages', 'sender_id', 'users', 'zeroMany', 'one', 'written by'),
    r('session_bookings', 'session_id', 'activity_sessions', 'zeroMany', 'one', 'holds seats on'),
    r('session_bookings', 'request_id', 'partner_requests', 'zeroOne', 'zeroOne', 'confirms'),

    r('albums', 'room_id', 'rooms', 'zeroOne', 'one', 'remembers'),
    r('photos', 'user_id', 'users', 'zeroMany', 'one', 'added by'),
    r('photos', 'album_id', 'albums', 'zeroMany', 'zeroOne', 'hangs in'),
    r('photos', 'source_photo_id', 'photos', 'zeroMany', 'zeroOne', 'shared from'),
    r('photo_tags', 'photo_id', 'photos', 'zeroMany', 'one', 'tagged in', CASCADE),
    r('photo_tags', 'user_id', 'users', 'zeroMany', 'one', 'tags'),
    r('photo_likes', 'photo_id', 'photos', 'zeroMany', 'one', 'likes', CASCADE),
    r('photo_likes', 'user_id', 'users', 'zeroMany', 'one', 'liked by'),

    r('reports', 'reporter_id', 'users', 'zeroMany', 'one', 'filed by'),
    r('reports', 'photo_id', 'photos', 'zeroMany', 'zeroOne', 'flags'),
    r('reports', 'room_id', 'rooms', 'zeroMany', 'zeroOne', 'flags'),
    r('reports', 'listing_id', 'listings', 'zeroMany', 'zeroOne', 'flags'),
    r('reports', 'reviewed_by', 'users', 'zeroMany', 'zeroOne', 'reviewed by'),
    r('site_settings', 'updated_by', 'users', 'zeroMany', 'zeroOne', 'changed by')
  ];

  /* ---------- LAYOUT: diagram columns, left to right ---------- */

  var LAYOUT = [
    ['photos', 'photo_tags', 'photo_likes', 'albums', 'reports', 'site_settings', 'mail_quota_buckets'],
    ['users', 'roles', 'user_roles', 'user_claims', 'role_claims', 'user_logins', 'user_tokens', 'notifications', 'saved_places', 'preferences', 'preference_slots', 'preference_choices', 'preference_wishes'],
    ['rooms', 'room_members', 'vote_rounds', 'vote_round_options', 'votes'],
    ['recommendations', 'preference_options', 'option_tags', 'tags', 'cities', 'places', 'place_tags', 'gallery_photos'],
    ['partner_applications', 'application_proofs', 'partners', 'partner_subscriptions', 'partner_hours', 'partner_closed_days', 'partner_seat_windows', 'event_settings'],
    ['partner_tags', 'partner_daily_stats', 'partner_requests', 'request_messages', 'request_events', 'event_studios', 'event_proposals', 'offer_items', 'session_bookings', 'activity_sessions', 'activities'],
    ['listings', 'listing_tags', 'menu_categories', 'menu_items', 'group_offers', 'tour_packages', 'tour_stops', 'tour_departures', 'guide_places', 'partner_services', 'event_packages', 'partner_events', 'event_features', 'promotions']
  ];

  /* ---------- RULES ----------
     by: how the database enforces it. Only guarantees the generated script really contains. */

  var rules = [
    {
      title: 'Accounts',
      items: [
        { text: 'An email address belongs to one account, and a username, once chosen, belongs to one person.', by: 'Filtered unique', tables: ['users'] },
        { text: 'A user has a role at most once, and deleting a user also deletes their roles, logins and tokens.', by: 'Primary key + cascade', tables: ['user_roles', 'user_logins', 'user_tokens'] },
        { text: 'A room or a session cannot be overwritten with old data: the version must still match.', by: 'Row version', tables: ['rooms', 'activity_sessions'] },
        { text: 'A place can be saved once per user.', by: 'Primary key', tables: ['saved_places'] },
        { text: 'A nudge always names the room and who sent it, and an admin notice always names the partner.', by: 'Check', tables: ['notifications'] }
      ]
    },
    {
      title: 'Rooms and preferences',
      items: [
        { text: 'A room has at most one manager, and a person or an invited email appears in a room once.', by: 'Filtered unique', tables: ['room_members'] },
        { text: 'Nobody counts as joined without an account and a joining time.', by: 'Check', tables: ['room_members'] },
        { text: 'A member gives one set of preferences per room.', by: 'Unique', tables: ['preferences'] },
        { text: 'A free day is listed once, with hours between 9 AM and midnight and an end after its start.', by: 'Unique + check', tables: ['preference_slots'] },
        { text: 'A room’s last date is never before its first, and a room marked done always has a completion time.', by: 'Check', tables: ['rooms'] },
        { text: 'A room has one online call at most. It needs a time, a person and an HTTPS link, or none of them.', by: 'Check', tables: ['rooms'] },
        { text: 'Only an occasion room carries an event brief, and a brief always has an occasion and a budget.', by: 'Check', tables: ['rooms'] }
      ]
    },
    {
      title: 'Matching and voting',
      items: [
        { text: 'A room’s shortlist holds at most three options, each pointing at exactly one partner or one place.', by: 'Unique + check', tables: ['recommendations'] },
        { text: 'One vote per member per round.', by: 'Unique', tables: ['votes'] },
        { text: 'A vote can only go to an option offered in that round, and only from a member of that same room.', by: 'Foreign keys', tables: ['votes', 'vote_round_options', 'room_members'] },
        { text: 'A room has at most one open voting round. A revote is a new round, so earlier votes stay on record.', by: 'Filtered unique', tables: ['vote_rounds'] },
        { text: 'A room has one final plan, from its own shortlist, always with a date, a time and who locked it.', by: 'Filtered unique + check', tables: ['recommendations'] },
        { text: 'An event offer on a shortlist was made to that same room.', by: 'Foreign key', tables: ['recommendations', 'partner_requests'] }
      ]
    },
    {
      title: 'Partners and listings',
      items: [
        { text: 'An application creates at most one partner. One owner can run several businesses.', by: 'Unique', tables: ['partners', 'partner_applications'] },
        { text: 'A decided application always records who decided it and when.', by: 'Check', tables: ['partner_applications'] },
        { text: 'A partner cannot publish before finishing setup, and a suspended partner is never published.', by: 'Check', tables: ['partners'] },
        { text: 'Rejecting an application, suspending a partner, hiding a listing or rejecting a promotion always needs a reason.', by: 'Check', tables: ['partner_applications', 'partners', 'listings', 'promotions'] },
        { text: 'Each proof is uploaded once per application, up to 1 MB.', by: 'Unique + check', tables: ['application_proofs'] },
        { text: 'A partner’s seats cover its biggest group, and the biggest group is at least the smallest.', by: 'Check', tables: ['partners', 'activities'] },
        { text: 'A gallery picture belongs to one partner or one place, and each has at most one cover.', by: 'Filtered unique + check', tables: ['gallery_photos'] },
        { text: 'A dish, its category and any offer on it belong to the same partner.', by: 'Foreign keys', tables: ['menu_items', 'menu_categories', 'group_offers'] },
        { text: 'A place is on a tour once, and a tour has one open date at the same time.', by: 'Unique + filtered unique', tables: ['tour_stops', 'tour_departures'] },
        { text: 'An offer takes 1 to 100 percent off and never ends before it starts.', by: 'Check', tables: ['group_offers'] },
        { text: 'A partner has at most one subscription request waiting, and one free month.', by: 'Filtered unique', tables: ['partner_subscriptions'] },
        { text: 'A paid subscription has a price and a payment reference; an active one has its dates and the admin who checked it.', by: 'Check', tables: ['partner_subscriptions'] },
        { text: 'A promotion lasts 7, 14 or 30 days, and a listing has at most one waiting or running.', by: 'Check + filtered unique', tables: ['promotions'] }
      ]
    },
    {
      title: 'Requests and bookings',
      items: [
        { text: 'A room has one live request per partner. Sending twice reopens the same conversation; after a decline the room may ask again.', by: 'Filtered unique', tables: ['partner_requests'] },
        { text: 'An event brief cannot be confirmed. Accepting an event offer changes the intent to reservation and confirms it together.', by: 'Check', tables: ['partner_requests'] },
        { text: 'The request stores the latest offer total and date. Offer items snapshot the price and label for each version.', by: 'Check', tables: ['partner_requests'] },
        { text: 'A session can never be overbooked.', by: 'Check', tables: ['activity_sessions'] },
        { text: 'A request holds seats at most once, and a session with bookings cannot be deleted.', by: 'Unique + foreign key', tables: ['session_bookings', 'activity_sessions'] }
      ]
    },
    {
      title: 'Memories and administration',
      items: [
        { text: 'A room has one shared gallery, and a profile post can be shared to a gallery once.', by: 'Unique', tables: ['albums', 'photos'] },
        { text: 'One like per person per photo, and a person is tagged in a photo once.', by: 'Primary key', tables: ['photo_likes', 'photo_tags'] },
        { text: 'A report is about exactly one thing: a photo, a room or a listing.', by: 'Check', tables: ['reports'] },
        { text: 'A closed report always records who reviewed it and when.', by: 'Check', tables: ['reports'] },
        { text: 'There is only one settings row, and rooms allow at least two people.', by: 'Primary key + check', tables: ['site_settings'] }
      ]
    }
  ];

  // Honest limits: these need application code (or a trigger), not just constraints.
  var appRules = [
    'Email codes, password reset and lockout are handled by ASP.NET Core Identity, and only confirmed emails may sign in.',
    'Only joined members may submit preferences or vote, and only the room manager may invite, open voting or lock the plan.',
    'Results stay sealed until every joined member has voted, while sealed voting is on.',
    'A shortlist is frozen once voting opens, and submitted event prices are fixed from then on.',
    'Gather is free for groups. A partner is public only while approved, published and inside an active subscription, checked by date, so nothing has to run at night.',
    'A renewal activated early starts the day after the current period, so periods of one partner never overlap.',
    'Room size never goes above site_settings.max_participants, and a profile keeps at most ten interests.',
    'Publishing needs a story of 40 characters, three photos and the minimum listings for the partner type (five dishes for a restaurant).',
    'Single-answer questions (allows_many = 0) keep only one choice, and limits, reasons, scores and answers keep their agreed JSON shape.',
    'When an invited email registers, its room_members row gets the new user, and an approved application’s answers are copied to partner_tags.',
    'seats_booked changes in the same transaction as session_bookings, so the counter and the bookings agree.',
    'A listing’s kind matches the detail table it has a row in, and only admins review, moderate or change settings.'
  ];

  /* ---------- STORED VALUE -> WHAT PEOPLE SEE ----------
     values: [stored value, label on screen, meaning]
     derived: true when the label is computed and nothing is stored. */

  var statusMaps = [
    {
      title: 'Room stage', table: 'rooms', column: 'stage',
      values: [
        ['setup', 'Room created', 'Members are being invited'],
        ['prefs', 'Preferences', 'Everyone adds availability and wishes'],
        ['recs', 'Top 3 matches', 'Recommendations are ready'],
        ['vote', 'Voting', 'The group decides'],
        ['final', 'Final plan', 'Date, time and place are locked'],
        ['done', 'Memories', 'Completed and saved to the archive']
      ]
    },
    {
      title: 'Room moderation', table: 'rooms', column: 'moderation',
      values: [
        ['active', 'Active', 'Normal use'],
        ['suspended', 'Suspended', '“This room is suspended” replaces the page'],
        ['—', 'Flagged', 'An open report points at the room', true]
      ]
    },
    {
      title: 'Room member', table: 'room_members', column: 'status',
      values: [
        ['invited', 'Pending', 'Invitation not answered yet'],
        ['joined', 'Joined', 'Can add preferences and vote'],
        ['declined', 'Invitation declined', 'Can open the invitation again'],
        ['revoked', 'Not shown', 'The manager withdrew the invitation']
      ]
    },
    {
      title: 'Account', table: 'users', column: 'status',
      values: [
        ['—', 'Unverified', 'email_confirmed is still 0', true],
        ['active', 'Active', 'Normal use'],
        ['inactive', 'Inactive', 'Deactivated by an admin'],
        ['suspended', 'Suspended', 'Blocked by an admin']
      ]
    },
    {
      title: 'Partner application', table: 'partner_applications', column: 'status',
      values: [
        ['pending', 'Under review', 'Waiting for an admin'],
        ['approved', 'Approved', 'The partner workspace opens'],
        ['rejected', 'Rejected', 'Reason shown; can be edited and resent']
      ]
    },
    {
      title: 'Partner', table: 'partners', column: 'status',
      values: [
        ['active', 'Draft or Live on Gather', 'Live when the partner has published'],
        ['suspended', 'Suspended', 'Hidden from groups, with the reason']
      ]
    },
    {
      title: 'Request', table: 'partner_requests', column: 'status',
      values: [
        ['new', 'Request sent', 'New on the partner’s board; “Awaiting offer” for a brief'],
        ['in_progress', 'In progress', 'The partner replied; “Offer received” once priced'],
        ['confirmed', 'Reserved', 'Seats held, guide or event confirmed'],
        ['declined', 'Request declined', 'The room may ask again'],
        ['withdrawn', 'Withdrawn', 'The group changed its mind before the answer'],
        ['cancelled', 'Cancelled', 'The partner or the customer ended a confirmed plan'],
        ['expired', 'Expired', 'The day passed without an answer'],
        ['closed', 'Another organiser chosen', 'Events only']
      ]
    },
    {
      title: 'Activity session', table: 'activity_sessions', column: 'status',
      values: [
        ['open', 'Spots left', 'Upcoming and bookable'],
        ['cancelled', 'Cancelled', 'Cannot be confirmed'],
        ['—', 'Full', 'seats_booked equals capacity', true],
        ['—', 'Past', 'session_date is before today', true]
      ]
    },
    {
      title: 'Group offer', table: 'group_offers', column: 'starts_on, ends_on, ended_at',
      values: [
        ['—', 'Scheduled', 'starts_on is in the future', true],
        ['—', 'Active', 'Today is between the two dates', true],
        ['—', 'Expired', 'ends_on has passed or ended_at is set', true]
      ]
    },
    {
      title: 'Partner subscription', table: 'partner_subscriptions', column: 'status',
      values: [
        ['pending', 'Waiting for Gather', 'An admin checks the payment reference'],
        ['active', 'Active, Starts later or Ended', 'Which one depends on the dates'],
        ['rejected', 'Not accepted', 'Reason shown to the partner']
      ]
    },
    {
      title: 'Promotion', table: 'promotions', column: 'status',
      values: [
        ['pending', 'Promotion in review', 'Waiting for an admin'],
        ['approved', '★ Promoted', 'Featured until ends_at'],
        ['rejected', 'Promotion declined', 'Reason shown to the partner'],
        ['ended', 'Promotion declined', 'Stopped early by an admin, reason shown']
      ]
    },
    {
      title: 'Place', table: 'places', column: 'status',
      values: [
        ['review', 'Review', 'Held for approval'],
        ['live', 'Live', 'Public'],
        ['hidden', 'Hidden', 'Kept but not shown']
      ]
    },
    {
      title: 'Report', table: 'reports', column: 'status',
      values: [
        ['open', 'Open', 'Waiting for review'],
        ['dismissed', 'Dismissed', 'Content kept'],
        ['removed', 'Removed', 'Photo removed, room suspended or listing hidden']
      ]
    }
  ];

  var DATABASE = {
    name: 'Gather',
    dialect: 'SQL Server',
    fileName: 'gather-schema.sql',
    groups: groups,
    tables: tables,
    relationships: relationships,
    LAYOUT: LAYOUT,
    rules: rules,
    appRules: appRules,
    statusMaps: statusMaps
  };

  if (typeof module !== 'undefined' && module.exports) module.exports = DATABASE;
  else window.DATABASE = DATABASE;
})();
