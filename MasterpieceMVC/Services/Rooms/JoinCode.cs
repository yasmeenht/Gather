using System.Security.Cryptography;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>The secret part of a room's invite link (/pages/room/room.html?join=CODE).</summary>
public static class JoinCode
{
    // No 0/O or 1/I, so a code read aloud or typed by hand can't be mixed up.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string New() => RandomNumberGenerator.GetString(Alphabet, 12);
}
