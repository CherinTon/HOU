using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace MelodyShare.Models;

/// <summary>Người dùng hệ thống, mở rộng từ IdentityUser.</summary>
public class ApplicationUser : IdentityUser
{
    [Required, StringLength(100)]
    [Display(Name = "Tên hiển thị")]
    public string DisplayName { get; set; } = string.Empty;

    [StringLength(300)]
    [Display(Name = "Giới thiệu")]
    public string? Bio { get; set; }

    [Display(Name = "Ngày tham gia")]
    public DateTime JoinedOn { get; set; } = DateTime.Now;

    public ICollection<Song> Songs { get; set; } = new List<Song>();

    public ICollection<Playlist> Playlists { get; set; } = new List<Playlist>();
}
