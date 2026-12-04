using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Services.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace MasterpieceMVC.Controllers;

/// <summary>Gather rooms: list, create, open and invite.</summary>
[Authorize]
public class RoomsController : Controller
{
    private readonly GatherDbContext _db;
    public RoomsController(GatherDbContext db)
    {
        _db = db;   
    }
    [HttpGet("/pages/rooms/rooms.html")]
    public IActionResult Index() => View();

    [HttpGet("/pages/create/create.html")]
    public IActionResult Create() => View();

    [HttpPost("/pages/create/create.html")]
    public async Task<IActionResult> Create(CreateRoomViewModel model)
    {
        int? cityId = null;

        if(model.GatherType == "tourism")
        {

        }
        else
        {
            model.Region = null;

            cityId = await _db.Cities
            .Where(c => c.Name == model.City)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync();

            if (cityId is null)
                ModelState.AddModelError(nameof(model.City), "Choose a city from the list.");
        }


        int? occasionId = null;

        if (model.GatherType == "other")
        {
            occasionId = await _db.Tags
                .Where(t => t.Kind == "occasion" && t.Name == model.Occasion)
                .Select(t => (int?)t.Id)
                .FirstOrDefaultAsync();

            if (occasionId is null)
                ModelState.AddModelError(nameof(model.Occasion), "Choose an occasion from the list.");
        }
        else
        {
            // Not an event: these must stay empty (CK_rooms_event_brief).
            model.Occasion = null;
            model.EventBudget = null;
            model.GuestCount = null;
            model.PlanningStage = null;
            model.Support = null;
        }



        if (!ModelState.IsValid)
        {
            TempData["CreateError"] = ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault();

            return RedirectToAction(nameof(Create));
        }

        var room = new Room
        {
            JoinCode = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 12),
            CreatedBy = User.UserId(),
            Name = model.Name.Trim(),
            GatherType = model.GatherType,
            Note = string.IsNullOrWhiteSpace(model.Note) ? null : model.Note.Trim(),
            CoverColor = model.CoverColor,
            CityId = cityId,
            Region = model.Region,
            Area = string.IsNullOrWhiteSpace(model.Area) ? null : model.Area.Trim(),
            StartDate = model.StartDate!.Value,
            EndDate = model.EndDate!.Value,
            Stage = "setup",
            WantsGuide = model.WantsGuide,
            OccasionId = occasionId,
            EventBudget = model.EventBudget,
            GuestCount = model.GuestCount,
            PlanningStage = model.PlanningStage,
            Support = model.Support
        };

        // You, as the room's manager. EF fills in RoomId when it saves.
        room.RoomMembers.Add(new RoomMember
        {
            UserId = User.UserId(),
            Role = "manager",
            Status = "joined",
            JoinedAt = DateTime.UtcNow
        });

        // One save: the room and its manager row go in together, or not at all.
        _db.Rooms.Add(room);
        await _db.SaveChangesAsync();

        // TODO: redirect to the Invite page (PRG)
        return View(model);
    }

    [HttpGet("/pages/room/room.html")]
    public IActionResult Details() => View();

    [HttpGet("/pages/invite/invite.html")]
    public IActionResult Invite() => View();
}
