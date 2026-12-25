namespace MasterpieceMVC.Models.Entities;

/// <summary>A guided day that a group can book: the places, the length, the price and what is included.</summary>
public class TourPackage
{
    public int ListingId { get; set; }
    public int PartnerId { get; set; }
    public string Name { get; set; } = "";
    public string Summary { get; set; } = "";
    public short DurationMinutes { get; set; }
    /// <summary>False: a private tour on request. True: only on the dates in tour_departures.</summary>
    public bool FixedDates { get; set; }
    /// <summary>For the whole group. Together with PersonPrice when both are filled.</summary>
    public decimal GroupPrice { get; set; }
    public decimal PersonPrice { get; set; }
    /// <summary>The guide pays the entry fees. Otherwise Gather adds them from the places, once per person.</summary>
    public bool EntryIncluded { get; set; }
    public short MinGroup { get; set; } = 1;
    public short MaxGroup { get; set; }
    public string? MeetingPoint { get; set; }
    /// <summary>One of: included, own, unknown.</summary>
    public string Transport { get; set; } = "unknown";
    public string? Included { get; set; }
    public string? NotIncluded { get; set; }
    public string? PhotoUrl { get; set; }
    /// <summary>One of: active, paused.</summary>
    public string Status { get; set; } = "active";

    public Listing Listing { get; set; } = null!;
    public Partner Partner { get; set; } = null!;

    public ICollection<TourStop> Stops { get; set; } = [];
    public ICollection<TourDeparture> Departures { get; set; } = [];
}

/// <summary>One place on the way, in order.</summary>
public class TourStop
{
    public int Id { get; set; }
    public int TourId { get; set; }
    public int PlaceId { get; set; }
    public byte Position { get; set; }
    /// <summary>What the group does there</summary>
    public string? Note { get; set; }

    public TourPackage Tour { get; set; } = null!;
    public Place Place { get; set; } = null!;
}

/// <summary>A fixed date of a tour that several groups can share.</summary>
public class TourDeparture
{
    public int Id { get; set; }
    public int TourId { get; set; }
    public DateOnly StartsOn { get; set; }
    public TimeOnly StartTime { get; set; }
    public short Seats { get; set; }
    /// <summary>Seats the guide sold outside Gather. The seats of Gather groups are counted from their confirmed requests.</summary>
    public short OtherSeats { get; set; }
    /// <summary>One of: open, cancelled.</summary>
    public string Status { get; set; } = "open";
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public TourPackage Tour { get; set; } = null!;
}
