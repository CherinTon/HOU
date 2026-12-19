using System.Text;
using MelodyShare.Models;
using MelodyShare.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MelodyShare.Controllers;

/// <summary>Báo cáo thống kê. Số liệu lấy qua IStatisticsService (đã cache 2 phút).</summary>
[Authorize(Roles = AppRoles.Staff)]
public class StatisticsController : Controller
{
    private readonly IStatisticsService _stats;

    public StatisticsController(IStatisticsService stats)
    {
        _stats = stats;
    }

    public async Task<IActionResult> Index() => View(await _stats.GetSummaryAsync());

    /// <summary>AJAX: dữ liệu biểu đồ (JSON). Trình duyệt được cache thêm 30 giây.</summary>
    [HttpGet]
    [ResponseCache(Duration = 30, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> ChartData() => Json(await _stats.GetChartDataAsync());

    /// <summary>AJAX: xoá cache thống kê để tính lại ngay.</summary>
    [HttpPost]
    public IActionResult Refresh()
    {
        _stats.Refresh();
        return Json(new { ok = true, message = "Đã làm mới số liệu." });
    }

    /// <summary>Xuất bảng xếp hạng bài hát ra CSV (UTF-8 có BOM để Excel đọc đúng tiếng Việt).</summary>
    [HttpGet]
    public async Task<IActionResult> ExportCsv()
    {
        var songs = await _stats.TopSongsAsync(100);
        var csv = new StringBuilder();
        csv.AppendLine("Hạng,Tên bài hát,Nghệ sĩ,Thể loại,Người đăng,Lượt nghe,Lượt yêu thích,Ngày đăng");
        var rank = 1;
        foreach (var s in songs)
        {
            csv.AppendLine(string.Join(',', rank++, Csv(s.Title), Csv(s.Artist), Csv(s.GenreName), Csv(s.UploaderName),
                s.PlayCount, s.FavoriteCount, s.CreatedAt.ToString("dd/MM/yyyy")));
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"bang-xep-hang-{DateTime.Now:yyyyMMdd-HHmm}.csv");
    }

    /// <summary>Bọc giá trị CSV, chặn CSV/Formula Injection (giá trị bắt đầu bằng = + - @).</summary>
    public static string Csv(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && "=+-@\t\r".Contains(text[0]))
        {
            text = "'" + text;
        }

        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
