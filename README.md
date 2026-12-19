# MelodyShare - Ứng dụng chia sẻ âm nhạc trực tuyến (Đề 22)

Bài tập lớn môn **Lập trình Web nâng cao (IT38)**, viết bằng ASP.NET Core 8 MVC, Entity Framework Core, ASP.NET Core Identity và SQL Server LocalDB.

## 1. Yêu cầu môi trường

| Thành phần | Phiên bản |
|---|---|
| .NET SDK | 8.0 trở lên (đã thử với SDK 10.0) |
| SQL Server | LocalDB (`(localdb)\MSSQLLocalDB`), có sẵn khi cài Visual Studio hoặc SQL Server Express |
| IDE | Visual Studio 2022 **hoặc** VS Code có extension **C# Dev Kit** |

Kiểm tra LocalDB: mở terminal và gõ `sqllocaldb info`. Kết quả cần có dòng `MSSQLLocalDB`.
Nếu máy không có LocalDB nhưng có SQL Server Express hoặc SQL Server mặc định, ứng dụng **tự dò** và dùng server đó (xem `Database:FallbackServers` trong `appsettings.json`).

## 2. Chạy dự án (1 nút bấm)

**Không cần import CSDL thủ công.** Lần chạy đầu tiên, ứng dụng tự tạo database `MelodyShareDb` bằng EF Core Migration, nạp sẵn dữ liệu mẫu và **tự sinh 20 file nhạc mẫu** (WAV) vào `MelodyShare/App_Data/uploads`.

- **Visual Studio:** mở `MelodyShare.sln` → bấm **F5** (hoặc nút ▶ `http`).
- **VS Code:** mở **thư mục `TienThanh`** (File → Open Folder) → bấm **F5** (cấu hình `MelodyShare (http://localhost:5222)`). VS Code tự build, chạy và mở trình duyệt.
- **Terminal:**

```bash
cd MelodyShare
dotnet run --launch-profile http
```

Sau đó mở trình duyệt tại <http://localhost:5222>.

> Muốn dùng SQL Server khác, sửa `ConnectionStrings:DefaultConnection` trong `MelodyShare/appsettings.json`, ví dụ
> `Server=.\SQLEXPRESS;Database=MelodyShareDb;Trusted_Connection=True;TrustServerCertificate=True`.
>
> Muốn làm lại dữ liệu mẫu từ đầu: xoá database `MelodyShareDb` (SSMS, hoặc `dotnet ef database drop -f` trong thư mục `MelodyShare`) rồi chạy lại app.

Chạy kiểm thử đơn vị (48 test, xUnit + EF Core InMemory):

```bash
dotnet test MelodyShare.sln
```

## 3. Tài khoản dùng thử

| Vai trò | Email | Mật khẩu |
|---|---|---|
| Quản trị viên | admin@melodyshare.vn | Admin@123 |
| Kiểm duyệt viên | kiemduyet@melodyshare.vn | Moder@123 |
| Thành viên | minhanh@melodyshare.vn | Member@123 |
| Thành viên khác | hoangnam@, thutrang@, duchuy@, lanphuong@ (đuôi `melodyshare.vn`) | Member@123 |


## 4. Chức năng chính

- **Tải nhạc lên**: MP3, WAV, OGG, M4A, FLAC tối đa 20 MB, kiểm tra **chữ ký byte đầu file** (chặn file đổi đuôi), ảnh bìa tuỳ chọn (JPG/PNG/WEBP ≤ 2 MB), đo thời lượng ngay trên trình duyệt. File lưu **ngoài wwwroot**, tên ngẫu nhiên (GUID), phát qua controller có hỗ trợ tua (HTTP Range).
- **Phạm vi chia sẻ**: Công khai / Chỉ người có link / Riêng tư. Bài của thành viên phải **chờ duyệt** trước khi hiển thị công khai.
- **Nghe nhạc**: trình phát cố định ở đáy trang, hàng đợi, trộn bài, lặp lại, giữ trạng thái khi chuyển trang; lượt nghe chỉ được tính sau ~5 giây và chống đếm trùng bằng Session.
- **Playlist & Yêu thích**: CRUD playlist, thêm / xoá / sắp xếp bài bằng AJAX, playlist công khai hoặc riêng tư, link chia sẻ `/p/{mã}` (tạo lại được để vô hiệu link cũ); thả tim bài hát.
- **Chia sẻ nội dung**: link ngắn `/s/{mã}` cho bài hát, chia sẻ Facebook / X / Email, đếm lượt chia sẻ; bình luận (AJAX, chống XSS); trang cá nhân công khai `/u/{id}`.
- **Quản trị nội dung**: duyệt / từ chối / ẩn bài hát kèm lý do, xử lý báo cáo vi phạm, ẩn bình luận, CRUD thể loại, phân quyền và khoá tài khoản (Admin).
- **Thống kê**: KPI, biểu đồ lượt nghe 14 ngày, theo thể loại, bài tải lên theo tháng, top bài hát / người đóng góp (Chart.js), xuất CSV.
- **Bảo mật**: Identity + 3 vai trò (Admin, Moderator, Member) và phân quyền theo chủ sở hữu; chống CSRF cho cả form và Fetch; chống XSS, open redirect, CSV injection; khoá tài khoản khi sai mật khẩu 5 lần; security headers; Cookie đăng nhập HttpOnly + Session.
- **Caching**: IMemoryCache (trang chủ, thể loại, thống kê, huy hiệu kiểm duyệt) có cơ chế xoá cache khi dữ liệu đổi; Response Caching cho API thể loại, ảnh bìa, file nhạc.
- **Giao diện**: tối / sáng (lưu trong Cookie), responsive cho điện thoại.

## 5. Cấu trúc thư mục

```
TienThanh/
├── MelodyShare.sln              # Mở bằng Visual Studio
├── .vscode/                     # Cấu hình F5 cho VS Code
├── MelodyShare/                 # Ứng dụng web ASP.NET Core MVC
│   ├── Controllers/             # Home, Account, Songs, Playlists, Favorites, Comments, Members,
│   │                            # Moderation, Genres, Statistics, Users
│   ├── Data/                    # DbContext, khởi tạo dữ liệu mẫu, sinh file nhạc mẫu, dò SQL Server
│   ├── Migrations/              # EF Core Code-First migration
│   ├── Models/                  # Thực thể: Song, Genre, Playlist, Favorite, Comment, PlayHistory, ...
│   ├── Services/                # Nghiệp vụ: MusicService, PlaylistService, StatisticsService,
│   │                            # FileStorageService, MediaInspector, CacheService, SongAccess
│   ├── ViewModels/              # Model cho View và form
│   ├── Views/                   # Razor Views + Partial Views (AJAX)
│   └── wwwroot/                 # CSS, JS (trình phát, Fetch API), thư viện Bootstrap / Chart.js
└── MelodyShare.Tests/           # Kiểm thử đơn vị xUnit
```

Báo cáo: `Baocao-MelodyShare-De22.docx`. Ảnh chụp kiểm thử các luồng chính: mở `AnhKiemTra-MelodyShare.html` bằng trình duyệt.
