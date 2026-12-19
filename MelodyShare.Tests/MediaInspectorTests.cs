using System.Text;
using MelodyShare.Data;
using MelodyShare.Services;

namespace MelodyShare.Tests;

public class MediaInspectorTests
{
    private const long Max = 20 * 1024 * 1024;

    private static byte[] Header(string ascii, int size = 16)
    {
        var bytes = new byte[Math.Max(size, ascii.Length)];
        Encoding.ASCII.GetBytes(ascii).CopyTo(bytes, 0);
        return bytes;
    }

    [Fact]
    public void Wav_hop_le_duoc_chap_nhan()
    {
        var header = Header("RIFF\0\0\0\0WAVE");
        var result = MediaInspector.CheckAudio("bai-hat.wav", 5000, header, Max);
        Assert.True(result.IsValid);
        Assert.Equal("audio/wav", result.ContentType);
    }

    [Fact]
    public void Mp3_co_the_ID3_duoc_chap_nhan()
    {
        var result = MediaInspector.CheckAudio("bai-hat.MP3", 5000, Header("ID3\u0004"), Max);
        Assert.True(result.IsValid);
        Assert.Equal(".mp3", result.Extension);
    }

    [Theory]
    [InlineData("tai-lieu.exe")]
    [InlineData("anh.png")]
    [InlineData("khong-duoi")]
    public void Duoi_file_khong_ho_tro_bi_tu_choi(string name)
    {
        var result = MediaInspector.CheckAudio(name, 5000, Header("RIFF\0\0\0\0WAVE"), Max);
        Assert.False(result.IsValid);
        Assert.Contains("Chỉ chấp nhận", result.Error);
    }

    [Fact]
    public void File_doi_duoi_thanh_mp3_bi_phat_hien()
    {
        // File văn bản / thực thi đổi đuôi .mp3: chữ ký byte đầu không khớp.
        var result = MediaInspector.CheckAudio("virus.mp3", 5000, Header("MZ this is not audio"), Max);
        Assert.False(result.IsValid);
        Assert.Contains("không đúng định dạng", result.Error);
    }

    [Fact]
    public void File_qua_dung_luong_bi_tu_choi()
    {
        var result = MediaInspector.CheckAudio("lon.wav", Max + 1, Header("RIFF\0\0\0\0WAVE"), Max);
        Assert.False(result.IsValid);
        Assert.Contains("vượt quá", result.Error);
    }

    [Fact]
    public void File_rong_bi_tu_choi()
    {
        Assert.False(MediaInspector.CheckAudio("rong.wav", 0, Array.Empty<byte>(), Max).IsValid);
    }

    [Fact]
    public void Anh_png_hop_le_va_anh_gia_bi_tu_choi()
    {
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
        Assert.True(MediaInspector.CheckImage("bia.png", 100, png, 2 * 1024 * 1024).IsValid);
        Assert.False(MediaInspector.CheckImage("bia.png", 100, Header("<svg onload=alert(1)>", 24), 2 * 1024 * 1024).IsValid);
    }

    [Fact]
    public void Doc_dung_thoi_luong_file_wav_do_he_thong_tao()
    {
        var wav = WavSynthesizer.Generate(7, new SynthStyle(100, false, 0.5, 0.5, 0), 4);
        using var stream = new MemoryStream(wav);
        Assert.Equal(4, MediaInspector.TryReadWavDuration(stream));
        Assert.True(MediaInspector.CheckAudio("seed.wav", wav.Length, wav.AsSpan(0, 16), Max).IsValid);
    }
}
