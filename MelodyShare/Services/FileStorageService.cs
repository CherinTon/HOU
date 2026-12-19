namespace MelodyShare.Services;

/// <summary>Thông tin file đã lưu thành công.</summary>
public record StoredFile(string FileName, string ContentType, long Size, int DurationSeconds);

/// <summary>Kết quả lưu file: thành công kèm thông tin file hoặc thông báo lỗi.</summary>
public record StoreResult(bool Succeeded, string? Error, StoredFile? File)
{
    public static StoreResult Fail(string error) => new(false, error, null);
}

public interface IFileStorage
{
    long MaxAudioBytes { get; }

    long MaxCoverBytes { get; }

    Task<StoreResult> SaveAudioAsync(IFormFile file, CancellationToken cancellationToken = default);

    Task<StoreResult> SaveCoverAsync(IFormFile file, CancellationToken cancellationToken = default);

    /// <summary>Ghi file nhạc do hệ thống tạo (dữ liệu mẫu).</summary>
    Task SaveGeneratedAudioAsync(string fileName, byte[] content);

    string AudioPath(string fileName);

    string CoverPath(string fileName);

    bool AudioExists(string fileName);

    void DeleteAudio(string? fileName);

    void DeleteCover(string? fileName);

    /// <summary>Tổng dung lượng thư mục nhạc (byte), dùng cho thống kê.</summary>
    long TotalAudioBytes();
}

/// <summary>
/// Lưu file nhạc và ảnh bìa trong thư mục App_Data/uploads (NẰM NGOÀI wwwroot):
/// người dùng không thể truy cập trực tiếp, mọi lượt nghe phải đi qua controller để kiểm tra quyền.
/// Tên file trên đĩa là GUID ngẫu nhiên, không dùng tên gốc (chống path traversal / ghi đè).
/// </summary>
public class FileStorageService : IFileStorage
{
    private readonly string _audioRoot;
    private readonly string _coverRoot;

    public FileStorageService(IWebHostEnvironment environment, IConfiguration configuration)
    {
        var root = configuration["Storage:Root"] ?? "App_Data/uploads";
        var fullRoot = Path.IsPathRooted(root) ? root : Path.Combine(environment.ContentRootPath, root);
        _audioRoot = Path.Combine(fullRoot, "audio");
        _coverRoot = Path.Combine(fullRoot, "covers");
        Directory.CreateDirectory(_audioRoot);
        Directory.CreateDirectory(_coverRoot);

        MaxAudioBytes = configuration.GetValue("Storage:MaxAudioMegabytes", 20) * 1024L * 1024L;
        MaxCoverBytes = configuration.GetValue("Storage:MaxCoverMegabytes", 2) * 1024L * 1024L;
    }

    public long MaxAudioBytes { get; }

    public long MaxCoverBytes { get; }

    public async Task<StoreResult> SaveAudioAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        var header = await ReadHeaderAsync(file, cancellationToken);
        var check = MediaInspector.CheckAudio(file.FileName, file.Length, header, MaxAudioBytes);
        if (!check.IsValid)
        {
            return StoreResult.Fail(check.Error!);
        }

        var fileName = $"{Guid.NewGuid():N}{check.Extension}";
        var path = Path.Combine(_audioRoot, fileName);
        await using (var target = File.Create(path))
        {
            await file.CopyToAsync(target, cancellationToken);
        }

        var duration = 0;
        if (check.Extension == ".wav")
        {
            await using var read = File.OpenRead(path);
            duration = MediaInspector.TryReadWavDuration(read);
        }

        return new StoreResult(true, null, new StoredFile(fileName, check.ContentType, file.Length, duration));
    }

    public async Task<StoreResult> SaveCoverAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        var header = await ReadHeaderAsync(file, cancellationToken);
        var check = MediaInspector.CheckImage(file.FileName, file.Length, header, MaxCoverBytes);
        if (!check.IsValid)
        {
            return StoreResult.Fail(check.Error!);
        }

        var fileName = $"{Guid.NewGuid():N}{check.Extension}";
        await using (var target = File.Create(Path.Combine(_coverRoot, fileName)))
        {
            await file.CopyToAsync(target, cancellationToken);
        }

        return new StoreResult(true, null, new StoredFile(fileName, check.ContentType, file.Length, 0));
    }

    public async Task SaveGeneratedAudioAsync(string fileName, byte[] content) =>
        await File.WriteAllBytesAsync(Path.Combine(_audioRoot, Path.GetFileName(fileName)), content);

    public string AudioPath(string fileName) => Path.Combine(_audioRoot, Path.GetFileName(fileName));

    public string CoverPath(string fileName) => Path.Combine(_coverRoot, Path.GetFileName(fileName));

    public bool AudioExists(string fileName) => File.Exists(AudioPath(fileName));

    public void DeleteAudio(string? fileName) => TryDelete(fileName is null ? null : AudioPath(fileName));

    public void DeleteCover(string? fileName) => TryDelete(fileName is null ? null : CoverPath(fileName));

    public long TotalAudioBytes() =>
        Directory.Exists(_audioRoot) ? new DirectoryInfo(_audioRoot).EnumerateFiles().Sum(f => f.Length) : 0;

    private static async Task<byte[]> ReadHeaderAsync(IFormFile file, CancellationToken cancellationToken)
    {
        var buffer = new byte[16];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        return buffer[..read];
    }

    private static void TryDelete(string? path)
    {
        try
        {
            if (path is not null && File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // File đang được phát (khoá) => bỏ qua, không làm hỏng thao tác chính.
        }
    }
}
