namespace MelodyShare.Services;

/// <summary>Kết quả kiểm tra một file tải lên.</summary>
public record MediaCheckResult(bool IsValid, string? Error, string ContentType = "", string Extension = "")
{
    public static MediaCheckResult Fail(string error) => new(false, error);
}

/// <summary>
/// Kiểm tra file nhạc / ảnh bìa tải lên. Không tin phần mở rộng do người dùng đặt:
/// đọc "magic bytes" ở đầu file để chắc chắn đúng định dạng (chống đổi đuôi .exe thành .mp3).
/// </summary>
public static class MediaInspector
{
    public static readonly IReadOnlyDictionary<string, string> AudioTypes = new Dictionary<string, string>
    {
        [".mp3"] = "audio/mpeg",
        [".wav"] = "audio/wav",
        [".ogg"] = "audio/ogg",
        [".m4a"] = "audio/mp4",
        [".flac"] = "audio/flac"
    };

    public static readonly IReadOnlyDictionary<string, string> ImageTypes = new Dictionary<string, string>
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    public static string AllowedAudioList => string.Join(", ", AudioTypes.Keys);

    /// <summary>Kiểm tra file nhạc theo tên, kích thước và 16 byte đầu.</summary>
    public static MediaCheckResult CheckAudio(string fileName, long length, ReadOnlySpan<byte> header, long maxBytes)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (!AudioTypes.TryGetValue(ext, out var contentType))
        {
            return MediaCheckResult.Fail($"Chỉ chấp nhận file nhạc {AllowedAudioList}.");
        }

        if (length <= 0)
        {
            return MediaCheckResult.Fail("File nhạc rỗng.");
        }

        if (length > maxBytes)
        {
            return MediaCheckResult.Fail($"File nhạc vượt quá {maxBytes / 1024 / 1024} MB.");
        }

        var ok = ext switch
        {
            ".mp3" => IsMp3(header),
            ".wav" => StartsWith(header, "RIFF"u8) && Slice(header, 8, 4).SequenceEqual("WAVE"u8),
            ".ogg" => StartsWith(header, "OggS"u8),
            ".m4a" => Slice(header, 4, 4).SequenceEqual("ftyp"u8),
            ".flac" => StartsWith(header, "fLaC"u8),
            _ => false
        };

        return ok
            ? new MediaCheckResult(true, null, contentType, ext)
            : MediaCheckResult.Fail("Nội dung file không đúng định dạng âm thanh (file có thể đã bị đổi đuôi).");
    }

    /// <summary>Kiểm tra ảnh bìa (JPG, PNG, WEBP).</summary>
    public static MediaCheckResult CheckImage(string fileName, long length, ReadOnlySpan<byte> header, long maxBytes)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (!ImageTypes.TryGetValue(ext, out var contentType))
        {
            return MediaCheckResult.Fail("Ảnh bìa chỉ nhận .jpg, .png hoặc .webp.");
        }

        if (length <= 0 || length > maxBytes)
        {
            return MediaCheckResult.Fail($"Ảnh bìa phải nhỏ hơn {maxBytes / 1024 / 1024} MB.");
        }

        var ok = ext switch
        {
            ".jpg" or ".jpeg" => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => StartsWith(header, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".webp" => StartsWith(header, "RIFF"u8) && Slice(header, 8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };

        return ok
            ? new MediaCheckResult(true, null, contentType, ext == ".jpeg" ? ".jpg" : ext)
            : MediaCheckResult.Fail("Nội dung ảnh không đúng định dạng.");
    }

    /// <summary>
    /// Đọc thời lượng (giây) từ header file WAV PCM. Trả về 0 nếu không đọc được.
    /// Với MP3/OGG… thời lượng do trình duyệt đo và gửi lên (đã giới hạn hợp lệ ở server).
    /// </summary>
    public static int TryReadWavDuration(Stream stream)
    {
        try
        {
            using var reader = new BinaryReader(stream, System.Text.Encoding.ASCII, leaveOpen: true);
            if (new string(reader.ReadChars(4)) != "RIFF") return 0;
            reader.ReadInt32();
            if (new string(reader.ReadChars(4)) != "WAVE") return 0;

            int byteRate = 0;
            while (stream.Position + 8 <= stream.Length)
            {
                var chunkId = new string(reader.ReadChars(4));
                var chunkSize = reader.ReadInt32();
                if (chunkId == "fmt ")
                {
                    reader.ReadInt16(); // audio format
                    reader.ReadInt16(); // channels
                    reader.ReadInt32(); // sample rate
                    byteRate = reader.ReadInt32();
                    stream.Seek(chunkSize - 12, SeekOrigin.Current);
                }
                else if (chunkId == "data")
                {
                    return byteRate > 0 ? (int)Math.Round((double)chunkSize / byteRate) : 0;
                }
                else
                {
                    stream.Seek(chunkSize + (chunkSize & 1), SeekOrigin.Current);
                }
            }
        }
        catch (EndOfStreamException)
        {
        }
        catch (IOException)
        {
        }

        return 0;
    }

    private static bool IsMp3(ReadOnlySpan<byte> h)
    {
        // Có thẻ ID3 ở đầu, hoặc bắt đầu ngay bằng frame sync (11 bit 1).
        if (StartsWith(h, "ID3"u8)) return true;
        return h.Length >= 2 && h[0] == 0xFF && (h[1] & 0xE0) == 0xE0;
    }

    private static bool StartsWith(ReadOnlySpan<byte> data, ReadOnlySpan<byte> prefix) =>
        data.Length >= prefix.Length && data[..prefix.Length].SequenceEqual(prefix);

    private static ReadOnlySpan<byte> Slice(ReadOnlySpan<byte> data, int start, int length) =>
        data.Length >= start + length ? data.Slice(start, length) : ReadOnlySpan<byte>.Empty;
}
