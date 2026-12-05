using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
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
    private readonly RoomQueryService _roomQueryService;
    public RoomsController(GatherDbContext db, RoomQueryService roomQueryService)
    {
        _db = db;
        _roomQueryService = roomQueryService;
    }
    [HttpGet("/pages/rooms/rooms.html")]
    public IActionResult Index() => View();

    [HttpGet("/pages/create/create.html")]
    public IActionResult Create() => View();

    [HttpPost("/pages/create/create.html")]
    public async Task<IActionResult> Create(CreateRoomViewModel model)
    {
        var userId = User.UserId();
        int? cityId = null;

        // Trips keep Region (null = anywhere) and need no city. Every other type needs a real city.
        if (model.GatherType == "tourism")
        {
            model.City = null;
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
            CreatedBy = userId,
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
            UserId = userId,
            Role = "manager",
            Status = "joined",
            JoinedAt = DateTime.UtcNow
        });

        // One save: the room and its manager row go in together, or not at all.
        _db.Rooms.Add(room);
        await _db.SaveChangesAsync();

        // Post/Redirect/Get: F5 on the Invite page won't create a second room.
        return Redirect($"/pages/invite/invite.html?room={room.Id}");
    }

    [HttpGet("/pages/room/room.html")]
    public async Task<IActionResult> Details(int? room, string? join)
    {
        if (!string.IsNullOrEmpty(join)) return View();

        if (room is null) return RedirectToAction(nameof(Index));

        var access = await _roomQueryService.FindForMemberAsync(room.Value, User.UserId());
        if (access is null) return NotFound();

        return View();
    }

    [HttpGet("/pages/invite/invite.html")]
    public async Task<IActionResult> Invite(int room)
    {
        var access = await _roomQueryService.FindForMemberAsync(room, User.UserId());
        if (access != null && access.MyStatus == "joined")
        {
            return View();
        }
        return NotFound();
    }
}
