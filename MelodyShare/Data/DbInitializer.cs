using MelodyShare.Models;
using MelodyShare.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Data;

/// <summary>
/// Tự áp dụng Migration (tạo CSDL nếu chưa có) và nạp dữ liệu mẫu ở lần chạy đầu tiên.
/// File nhạc mẫu được sinh bằng <see cref="WavSynthesizer"/> và ghi vào App_Data/uploads/audio.
/// </summary>
public static class DbInitializer
{
    public const string AdminEmail = "admin@melodyshare.vn";
    public const string ModeratorEmail = "kiemduyet@melodyshare.vn";
    public const string MemberPassword = "Member@123";

    /// <summary>Phong cách phối khí theo thể loại, dùng để sinh nhạc mẫu.</summary>
    private static readonly Dictionary<string, SynthStyle> Styles = new()
    {
        ["Pop"] = new SynthStyle(112, false, 0.8, 0.35, 3),
        ["Ballad"] = new SynthStyle(72, false, 0.25, 0.2, 0),
        ["Rock"] = new SynthStyle(128, true, 1.0, 0.6, 7),
        ["Lo-fi"] = new SynthStyle(80, true, 0.5, 0.1, 5),
        ["EDM"] = new SynthStyle(126, true, 1.0, 0.45, 2),
        ["Acoustic"] = new SynthStyle(96, false, 0.3, 0.3, 5),
        ["Jazz"] = new SynthStyle(100, false, 0.4, 0.25, 8),
        ["Không lời"] = new SynthStyle(64, true, 0.0, 0.15, 0)
    };

    private record SeedSong(string Title, string Artist, string? Album, string Genre, string Uploader,
        SongStatus Status, SongVisibility Visibility, int DaysAgo, int Seconds, string? Note = null);

    public static async Task SeedAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var storage = services.GetRequiredService<IFileStorage>();
        await context.Database.MigrateAsync();

        await SeedUsersAsync(services);

        if (!await context.Genres.AnyAsync())
        {
            await SeedCatalogAsync(context, storage, services.GetRequiredService<UserManager<ApplicationUser>>());
        }

        await EnsureSeedAudioAsync(context, storage);
    }

    /// <summary>
    /// Nếu CSDL đã có nhưng thư mục App_Data bị xoá (ví dụ chép mã nguồn sang máy khác),
    /// sinh lại file nhạc mẫu để bài hát mẫu vẫn nghe được.
    /// </summary>
    public static async Task EnsureSeedAudioAsync(ApplicationDbContext context, IFileStorage storage)
    {
        var seeded = await context.Songs.AsNoTracking()
            .Where(s => s.AudioFileName.StartsWith("seed-"))
            .Select(s => new { s.AudioFileName, Genre = s.Genre!.Name })
            .ToListAsync();

        foreach (var song in seeded.Where(s => !storage.AudioExists(s.AudioFileName)))
        {
            var index = int.Parse(song.AudioFileName[5..7]);
            var seconds = SeedSongs[index - 1].Seconds;
            await storage.SaveGeneratedAudioAsync(song.AudioFileName, WavSynthesizer.Generate(1000 + index, StyleOf(song.Genre), seconds));
        }
    }

    private static SynthStyle StyleOf(string genre) => Styles.TryGetValue(genre, out var style) ? style : Styles["Pop"];

    private static async Task SeedUsersAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        await EnsureUserAsync(userManager, AdminEmail, "Quản trị hệ thống", "Admin@123", AppRoles.Admin, 150, "Phụ trách vận hành MelodyShare.");
        await EnsureUserAsync(userManager, ModeratorEmail, "Đặng Minh Thư", "Moder@123", AppRoles.Moderator, 140, "Kiểm duyệt nội dung, xử lý báo cáo vi phạm.");
        foreach (var (email, name, days, bio) in Members)
        {
            await EnsureUserAsync(userManager, email, name, MemberPassword, AppRoles.Member, days, bio);
        }
    }

    private static readonly (string Email, string Name, int Days, string Bio)[] Members =
    {
        ("minhanh@melodyshare.vn", "Minh Anh", 120, "Thích guitar mộc và những buổi sáng nhiều nắng."),
        ("hoangnam@melodyshare.vn", "Hoàng Nam", 100, "DJ nghiệp dư, mê EDM và nhạc điện tử."),
        ("thutrang@melodyshare.vn", "Thu Trang", 75, "Hát ballad, viết nhạc cho những ngày mưa."),
        ("duchuy@melodyshare.vn", "Đức Huy", 40, "Sinh viên năm 3, thử sức sản xuất nhạc pop."),
        ("lanphuong@melodyshare.vn", "Lan Phương", 12, "Mới tham gia, đang tập thu âm tại nhà.")
    };

    private static async Task EnsureUserAsync(UserManager<ApplicationUser> userManager, string email, string name,
        string password, string role, int joinedDaysAgo, string bio)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = name,
                Bio = bio,
                JoinedOn = DateTime.Now.AddDays(-joinedDaysAgo)
            };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException("Không tạo được tài khoản mẫu: " + string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }
    }

    private static readonly SeedSong[] SeedSongs =
    {
        new("Nắng Sớm Bên Hiên Nhà", "Gió Nam Band", "Những Buổi Sáng", "Acoustic", "minhanh", SongStatus.Approved, SongVisibility.Public, 118, 34),
        new("Đèn Neon Lúc Nửa Đêm", "Nhóm Tần Số", "Tần Số Đêm", "EDM", "hoangnam", SongStatus.Approved, SongVisibility.Public, 96, 32),
        new("Lá Thư Chưa Gửi Đi", "Hoài Phong", null, "Ballad", "thutrang", SongStatus.Approved, SongVisibility.Public, 70, 38),
        new("Chuyến Xe Cuối Ngày", "Mây Xám", "Lo-fi Cho Người Về Muộn", "Lo-fi", "minhanh", SongStatus.Approved, SongVisibility.Public, 66, 36),
        new("Cháy Lên Đi Tuổi Trẻ", "Ban Nhạc Sấm Sét", null, "Rock", "hoangnam", SongStatus.Approved, SongVisibility.Public, 58, 30),
        new("Cà Phê Góc Phố Cũ", "Trio Sương Mai", "Phố Cũ", "Jazz", "thutrang", SongStatus.Approved, SongVisibility.Public, 52, 34),
        new("Bước Chân Trên Cát", "Minh Anh", null, "Pop", "minhanh", SongStatus.Approved, SongVisibility.Public, 45, 30),
        new("Giai Điệu Của Đêm", "Dương Cầm Xanh", "Đêm Không Lời", "Không lời", "duchuy", SongStatus.Approved, SongVisibility.Public, 38, 40),
        new("Gió Mùa Về Ngang Phố", "Thu Trang", null, "Ballad", "thutrang", SongStatus.Approved, SongVisibility.Public, 33, 36),
        new("Học Bài Cùng Lo-fi", "Mây Xám", "Lo-fi Cho Người Về Muộn", "Lo-fi", "minhanh", SongStatus.Approved, SongVisibility.Public, 27, 40),
        new("Nhịp Đập Sân Khấu", "Nhóm Tần Số", "Tần Số Đêm", "EDM", "hoangnam", SongStatus.Approved, SongVisibility.Public, 21, 30),
        new("Một Ngày Rất Khác", "Đức Huy", null, "Pop", "duchuy", SongStatus.Approved, SongVisibility.Public, 16, 32),
        new("Sóng Vỗ Bờ Xa", "Gió Nam Band", "Những Buổi Sáng", "Acoustic", "minhanh", SongStatus.Approved, SongVisibility.Public, 11, 34),
        new("Bản Tình Ca Số 7", "Dương Cầm Xanh", "Đêm Không Lời", "Không lời", "duchuy", SongStatus.Approved, SongVisibility.Public, 7, 36),
        new("Tiếng Đàn Trên Phố", "Trio Sương Mai", "Phố Cũ", "Jazz", "thutrang", SongStatus.Pending, SongVisibility.Public, 2, 32),
        new("Chạy Về Phía Mặt Trời", "Ban Nhạc Sấm Sét", null, "Rock", "hoangnam", SongStatus.Pending, SongVisibility.Public, 1, 30),
        new("Demo Thu Âm Phòng Ngủ", "Lan Phương", null, "Pop", "lanphuong", SongStatus.Approved, SongVisibility.Private, 9, 28),
        new("Bản Phối Chưa Hoàn Thiện", "Đức Huy", null, "EDM", "duchuy", SongStatus.Approved, SongVisibility.Unlisted, 5, 30),
        new("Nhạc Nền Quảng Cáo 24/7", "Lan Phương", null, "Không lời", "lanphuong", SongStatus.Rejected, SongVisibility.Public, 4, 24,
            "Nội dung quảng cáo, không phải tác phẩm âm nhạc."),
        new("Remix Chưa Xin Phép", "Hoàng Nam", null, "EDM", "hoangnam", SongStatus.Hidden, SongVisibility.Public, 30, 28,
            "Ẩn theo báo cáo vi phạm bản quyền đã xác minh.")
    };

    private static async Task SeedCatalogAsync(ApplicationDbContext context, IFileStorage storage, UserManager<ApplicationUser> userManager)
    {
        var random = new Random(2026);
        var now = DateTime.Now;

        // ---------- Thể loại ----------
        var genres = new List<Genre>
        {
            new() { Name = "Pop", ColorHex = "#ec4899", Description = "Nhạc đại chúng, giai điệu dễ nhớ." },
            new() { Name = "Ballad", ColorHex = "#f59e0b", Description = "Chậm, nhiều cảm xúc." },
            new() { Name = "Rock", ColorHex = "#ef4444", Description = "Guitar điện, trống mạnh." },
            new() { Name = "Lo-fi", ColorHex = "#8b5cf6", Description = "Nhẹ nhàng, thư giãn, hợp để học bài." },
            new() { Name = "EDM", ColorHex = "#06b6d4", Description = "Nhạc điện tử sôi động." },
            new() { Name = "Acoustic", ColorHex = "#22c55e", Description = "Nhạc cụ mộc, mộc mạc gần gũi." },
            new() { Name = "Jazz", ColorHex = "#3b82f6", Description = "Ngẫu hứng, sang trọng." },
            new() { Name = "Không lời", ColorHex = "#64748b", Description = "Hoà tấu, piano, nhạc nền." },
            new() { Name = "Rap / Hip-hop", ColorHex = "#a3a3a3", Description = "Chưa có bài hát.", IsActive = false }
        };
        context.Genres.AddRange(genres);
        await context.SaveChangesAsync();
        var genreByName = genres.ToDictionary(g => g.Name);

        // ---------- Người dùng ----------
        var users = new Dictionary<string, ApplicationUser>();
        foreach (var (email, _, _, _) in Members)
        {
            users[email.Split('@')[0]] = (await userManager.FindByEmailAsync(email))!;
        }

        var moderator = (await userManager.FindByEmailAsync(ModeratorEmail))!;
        var memberList = users.Values.ToList();

        // ---------- Bài hát + file nhạc sinh tự động ----------
        var songs = new List<Song>();
        for (var i = 0; i < SeedSongs.Length; i++)
        {
            var seed = SeedSongs[i];
            var fileName = $"seed-{i + 1:00}.wav";
            var audio = WavSynthesizer.Generate(1000 + i + 1, StyleOf(seed.Genre), seed.Seconds);
            await storage.SaveGeneratedAudioAsync(fileName, audio);

            var created = now.AddDays(-seed.DaysAgo).AddHours(-random.Next(0, 12));
            songs.Add(new Song
            {
                Title = seed.Title,
                Artist = seed.Artist,
                Album = seed.Album,
                GenreId = genreByName[seed.Genre].Id,
                UploaderId = users[seed.Uploader].Id,
                Description = $"Bản thu \"{seed.Title}\" do {users[seed.Uploader].DisplayName} chia sẻ trên MelodyShare.",
                Lyrics = seed.Genre == "Không lời" ? null : SampleLyrics(seed.Title),
                AudioFileName = fileName,
                OriginalFileName = seed.Title.ToLowerInvariant().Replace(' ', '-') + ".wav",
                ContentType = "audio/wav",
                FileSize = audio.Length,
                DurationSeconds = seed.Seconds,
                Visibility = seed.Visibility,
                Status = seed.Status,
                ModerationNote = seed.Note,
                ModeratedById = seed.Status == SongStatus.Pending ? null : moderator.Id,
                ModeratedAt = seed.Status == SongStatus.Pending ? null : created.AddHours(3),
                ShareToken = ShareCode.Create(),
                ShareCount = seed.Status == SongStatus.Approved ? random.Next(0, 25) : 0,
                CreatedAt = created
            });
        }

        context.Songs.AddRange(songs);
        await context.SaveChangesAsync();

        var listed = songs.Where(s => s.Status == SongStatus.Approved && s.Visibility == SongVisibility.Public).ToList();

        // ---------- Lượt nghe (lịch sử 30 ngày) ----------
        var plays = new List<PlayHistory>();
        foreach (var song in songs.Where(s => s.Status == SongStatus.Approved || s.Status == SongStatus.Hidden))
        {
            var age = (now - song.CreatedAt).Days;
            var weight = song.Visibility == SongVisibility.Public ? random.Next(20, 140) : random.Next(1, 6);
            for (var p = 0; p < weight; p++)
            {
                var daysAgo = random.Next(0, Math.Max(1, Math.Min(age, 30)));
                plays.Add(new PlayHistory
                {
                    SongId = song.Id,
                    UserId = random.NextDouble() < 0.7 ? memberList[random.Next(memberList.Count)].Id : null,
                    PlayedAt = now.Date.AddDays(-daysAgo).AddMinutes(random.Next(7 * 60, 23 * 60))
                });
            }

            song.PlayCount = weight;
        }

        context.PlayHistories.AddRange(plays.Where(p => p.PlayedAt <= now));
        foreach (var song in songs)
        {
            song.PlayCount = plays.Count(p => p.SongId == song.Id && p.PlayedAt <= now);
        }

        // ---------- Yêu thích ----------
        foreach (var user in memberList)
        {
            foreach (var song in listed.OrderBy(_ => random.Next()).Take(random.Next(3, 8)))
            {
                context.Favorites.Add(new Favorite { UserId = user.Id, SongId = song.Id, CreatedAt = now.AddDays(-random.Next(0, 20)) });
            }
        }

        // ---------- Playlist ----------
        AddPlaylist(context, users["minhanh"], "Chill cuối tuần", "Những bài nhẹ nhàng cho sáng thứ Bảy.", true, songs, new[] { 1, 4, 6, 13, 10 }, now.AddDays(-20));
        AddPlaylist(context, users["minhanh"], "Nhạc học bài", "Tập trung, không lời, không ồn.", false, songs, new[] { 10, 8, 14, 4 }, now.AddDays(-9));
        AddPlaylist(context, users["hoangnam"], "Năng lượng buổi sáng", "Bật lên là tỉnh ngủ.", true, songs, new[] { 2, 5, 11, 12, 7 }, now.AddDays(-15));
        AddPlaylist(context, users["thutrang"], "Ballad nhẹ nhàng", "Cho những ngày mưa.", true, songs, new[] { 3, 9, 6, 14 }, now.AddDays(-6));
        AddPlaylist(context, users["duchuy"], "Tuyển tập không lời", "Piano và hoà tấu.", true, songs, new[] { 8, 14, 10 }, now.AddDays(-3));

        // ---------- Bình luận ----------
        var comments = new (int Song, string User, string Text, bool Hidden)[]
        {
            (1, "hoangnam", "Nghe buổi sáng rất hợp, tiếng đàn ấm quá!", false),
            (1, "thutrang", "Mong bạn ra thêm bài acoustic nữa nhé.", false),
            (2, "duchuy", "Đoạn drop nghe đã tai thật sự.", false),
            (3, "minhanh", "Bài này làm mình nhớ những ngày đi học.", false),
            (4, "lanphuong", "Playlist học bài của mình không thể thiếu bài này.", false),
            (7, "hoangnam", "Giai điệu bắt tai, nghe một lần là nhớ.", false),
            (11, "lanphuong", "Ghé kênh của mình nhận quà miễn phí!!! (link)", true),
            (12, "thutrang", "Bản phối gọn gàng, chúc mừng bài đầu tay!", false)
        };
        foreach (var (song, user, text, hidden) in comments)
        {
            context.Comments.Add(new Comment
            {
                SongId = songs[song - 1].Id,
                UserId = users[user].Id,
                Content = text,
                IsHidden = hidden,
                CreatedAt = now.AddDays(-random.Next(0, 10)).AddHours(-random.Next(1, 20))
            });
        }

        // ---------- Báo cáo vi phạm ----------
        context.ContentReports.AddRange(
            new ContentReport
            {
                SongId = songs[19].Id, ReporterId = users["thutrang"].Id, Reason = ReportReason.Copyright,
                Details = "Bản remix dùng nguyên giai điệu của người khác, chưa ghi nguồn.",
                Status = ReportStatus.Resolved, CreatedAt = now.AddDays(-28), HandledById = moderator.Id,
                HandledAt = now.AddDays(-27), HandlerNote = "Đã xác minh, ẩn bài hát."
            },
            new ContentReport
            {
                SongId = songs[10].Id, ReporterId = users["minhanh"].Id, Reason = ReportReason.Spam,
                Details = "Phần bình luận có người để link quảng cáo.", Status = ReportStatus.Open, CreatedAt = now.AddDays(-1)
            },
            new ContentReport
            {
                SongId = songs[1].Id, ReporterId = users["lanphuong"].Id, Reason = ReportReason.BrokenFile,
                Details = "Cuối bài bị tắt tiếng hơi sớm.", Status = ReportStatus.Open, CreatedAt = now.AddHours(-5)
            });

        await context.SaveChangesAsync();
    }

    private static void AddPlaylist(ApplicationDbContext context, ApplicationUser owner, string name, string description,
        bool isPublic, List<Song> songs, int[] songNumbers, DateTime created)
    {
        var playlist = new Playlist
        {
            Name = name,
            Description = description,
            OwnerId = owner.Id,
            IsPublic = isPublic,
            ShareCode = ShareCode.Create(),
            CreatedAt = created,
            UpdatedAt = created.AddDays(1)
        };
        var position = 1;
        foreach (var number in songNumbers)
        {
            playlist.Items.Add(new PlaylistSong { SongId = songs[number - 1].Id, Position = position++, AddedAt = created });
        }

        context.Playlists.Add(playlist);
    }

    private static string SampleLyrics(string title) =>
        $"[Đoạn 1]\nMột chiều nhẹ trôi theo những ngày qua\nGiai điệu cũ vang lên trong ta\n\n" +
        $"[Điệp khúc]\n{title}\nNgân nga mãi khúc ca riêng mình\n\n" +
        "(Lời minh hoạ cho dữ liệu mẫu)";
}
