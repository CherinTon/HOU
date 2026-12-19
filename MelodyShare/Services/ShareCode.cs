using System.Security.Cryptography;

namespace MelodyShare.Services;

/// <summary>Sinh mã chia sẻ ngẫu nhiên, khó đoán (dùng RandomNumberGenerator, không dùng Random).</summary>
public static class ShareCode
{
    // Bỏ các ký tự dễ nhầm: 0/O, 1/l/I.
    private const string Alphabet = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Create(int length = 10)
    {
        if (length is < 6 or > 16)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "Độ dài mã từ 6 đến 16 ký tự.");
        }

        return RandomNumberGenerator.GetString(Alphabet, length);
    }

    public static bool LooksValid(string? code) =>
        !string.IsNullOrEmpty(code) && code.Length is >= 6 and <= 16 && code.All(Alphabet.Contains);
}
