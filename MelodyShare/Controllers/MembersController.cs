using MelodyShare.Data;
using MelodyShare.Extensions;
using MelodyShare.Services;
using MelodyShare.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

/// <summary>Trang hồ sơ công khai /u/{id}: bài hát công khai và playlist công khai của một thành viên.</summary>
public class MembersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IMusicService _music;

    public MembersController(ApplicationDbContext context, IMusicService music)
    {
        _context = context;
        _music = music;
    }

    public async Task<IActionResult> Details(string id)
    {
        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (user is null)
        {
            return NotFound();
        }

        var songs = await _music.Discoverable()
            .Where(s => s.UploaderId == id)
            .OrderByDescending(s => s.CreatedAt)
            .Select(Projections.SongCard)
            .ToListAsync();
        await _music.MarkFavoritesAsync(songs, User.UserId());

        var model = new MemberPageViewModel
        {
            Id = user.Id,
            DisplayName = user.DisplayName,
            Bio = user.Bio,
            JoinedOn = user.JoinedOn,
            Songs = songs,
            TotalPlays = songs.Sum(s => s.PlayCount),
            Playlists = await _context.Playlists.AsNoTracking()
                .Where(p => p.OwnerId == id && p.IsPublic && p.Items.Any())
                .OrderByDescending(p => p.UpdatedAt)
                .Select(Projections.PlaylistCard)
                .ToListAsync()
        };
        return View(model);
    }
}
