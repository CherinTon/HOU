using Microsoft.Data.SqlClient;

namespace MelodyShare.Data;

/// <summary>
/// Tự dò SQL Server có trên máy để chạy được ngay bằng 1 nút Run:
/// thử chuỗi kết nối trong appsettings.json trước, sau đó các server dự phòng
/// (LocalDB, SQLEXPRESS, localhost). Server nào kết nối được thì dùng server đó.
/// Database được EF Core tự tạo bằng Migration khi khởi động.
/// </summary>
public static class DatabaseLocator
{
    public static string Resolve(IConfiguration configuration)
    {
        var configured = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Thiếu chuỗi kết nối DefaultConnection trong appsettings.json.");

        if (!configuration.GetValue("Database:AutoDetectServer", true))
        {
            return configured;
        }

        var candidates = new List<string> { configured };
        foreach (var server in configuration.GetSection("Database:FallbackServers").Get<string[]>() ?? Array.Empty<string>())
        {
            candidates.Add(new SqlConnectionStringBuilder(configured) { DataSource = server }.ConnectionString);
        }

        var tried = new List<string>();
        foreach (var candidate in candidates.Distinct())
        {
            var server = new SqlConnectionStringBuilder(candidate).DataSource;
            tried.Add(server);
            if (CanConnect(candidate))
            {
                Console.WriteLine($"[MelodyShare] Da ket noi SQL Server: {server}");
                return candidate;
            }

            Console.WriteLine($"[MelodyShare] Khong ket noi duoc '{server}', thu server khac...");
        }

        throw new InvalidOperationException(
            "Không tìm thấy SQL Server nào trên máy. Đã thử: " + string.Join(", ", tried) +
            ". Hãy cài SQL Server Express/LocalDB hoặc sửa ConnectionStrings:DefaultConnection trong appsettings.json.");
    }

    /// <summary>Kết nối thử vào database master (database của ứng dụng chưa cần tồn tại).</summary>
    private static bool CanConnect(string connectionString)
    {
        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = "master",
                // LocalDB lần đầu khởi động có thể mất vài giây.
                ConnectTimeout = connectionString.Contains("localdb", StringComparison.OrdinalIgnoreCase) ? 30 : 5
            };

            using var connection = new SqlConnection(builder.ConnectionString);
            connection.Open();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
