using System.ComponentModel.DataAnnotations;

namespace MelodyShare.Models;

/// <summary>Thể loại nhạc (danh mục).</summary>
public class Genre
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên thể loại.")]
    [StringLength(50, ErrorMessage = "Tên thể loại tối đa 50 ký tự.")]
    [Display(Name = "Tên thể loại")]
    public string Name { get; set; } = string.Empty;

    [StringLength(200, ErrorMessage = "Mô tả tối đa 200 ký tự.")]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn màu.")]
    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Màu phải có dạng #RRGGBB.")]
    [Display(Name = "Màu nhận diện")]
    public string ColorHex { get; set; } = "#7c3aed";

    [Display(Name = "Đang sử dụng")]
    public bool IsActive { get; set; } = true;

    public ICollection<Song> Songs { get; set; } = new List<Song>();
}
