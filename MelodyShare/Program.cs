using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using MelodyShare.Data;
using MelodyShare.Models;
using MelodyShare.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.WebEncoders;

// Cố định định dạng số theo en-US để nhập liệu ổn định trên mọi máy (kể cả Windows tiếng Việt).
var appCulture = new CultureInfo("en-US");
CultureInfo.DefaultThreadCurrentCulture = appCulture;
CultureInfo.DefaultThreadCurrentUICulture = appCulture;

var builder = WebApplication.CreateBuilder(args);

// ---------------- Kết nối cơ sở dữ liệu ----------------
// Tự dò SQL Server trên máy (LocalDB / SQLEXPRESS / localhost) để chạy ngay bằng 1 nút Run.
var connectionString = DatabaseLocator.Resolve(builder.Configuration);
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString, sql => sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

// ---------------- Xác thực bằng ASP.NET Core Identity ----------------
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.User.RequireUniqueEmail = true;

        // Khoá tạm thời khi đăng nhập sai 5 lần liên tiếp (chống dò mật khẩu).
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<VietnameseIdentityErrorDescriber>();

// ---------------- Cookie xác thực ----------------
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "MelodyShare.Auth";
    options.Cookie.HttpOnly = true;                     // JavaScript không đọc được cookie đăng nhập
    options.Cookie.SameSite = SameSiteMode.Lax;         // giảm rủi ro CSRF
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(4);

    // Request AJAX hết phiên: trả 401/403 thay vì chuyển hướng sang trang HTML.
    options.Events.OnRedirectToLogin = context => AjaxAware(context, StatusCodes.Status401Unauthorized);
    options.Events.OnRedirectToAccessDenied = context => AjaxAware(context, StatusCodes.Status403Forbidden);
});

// Kiểm tra lại security stamp mỗi phút: tài khoản bị khoá / đổi vai trò sẽ bị đăng xuất sớm.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

// ---------------- Session + Cache ----------------
builder.Services.AddDistributedMemoryCache();           // IDistributedCache (lưu Session)
builder.Services.AddMemoryCache();                      // IMemoryCache (cache dữ liệu)
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "MelodyShare.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromMinutes(30);
});
builder.Services.AddResponseCaching();                  // Response Cache middleware

// ---------------- Chống CSRF cho cả form và Fetch API ----------------
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";    // fetch() gửi token qua header này
    options.Cookie.Name = "MelodyShare.Antiforgery";
});

// ---------------- Giới hạn kích thước upload ----------------
const long maxUploadBytes = 25L * 1024 * 1024;          // 20 MB nhạc + 2 MB ảnh + phần form
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = maxUploadBytes);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxUploadBytes);

// Razor vẫn encode HTML (chống XSS) nhưng giữ nguyên ký tự tiếng Việt thay vì &#x...;
builder.Services.Configure<WebEncoderOptions>(options =>
    options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

// ---------------- Dịch vụ nghiệp vụ ----------------
builder.Services.AddSingleton<IFileStorage, FileStorageService>();
builder.Services.AddScoped<ICacheService, CacheService>();
builder.Services.AddScoped<IMusicService, MusicService>();
builder.Services.AddScoped<IPlaylistService, PlaylistService>();
builder.Services.AddScoped<IStatisticsService, StatisticsService>();

// ---------------- MVC + chống CSRF toàn cục ----------------
builder.Services.AddControllersWithViews(options =>
{
    // Mọi request POST đều phải kèm Anti-Forgery Token (form hoặc header).
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

    // Thông báo lỗi khi dữ liệu gửi lên không chuyển được sang kiểu của trường (vd. Visibility=99) bằng tiếng Việt.
    var messages = options.ModelBindingMessageProvider;
    messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"{field} không hợp lệ (giá trị \"{value}\").");
    messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"Giá trị \"{value}\" không hợp lệ.");
    messages.SetUnknownValueIsInvalidAccessor(field => $"{field} không hợp lệ.");
    messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Giá trị không hợp lệ.");
    messages.SetValueIsInvalidAccessor(value => $"Giá trị \"{value}\" không hợp lệ.");
    messages.SetValueMustBeANumberAccessor(field => $"{field} phải là số.");
    messages.SetNonPropertyValueMustBeANumberAccessor(() => "Giá trị phải là số.");
    messages.SetValueMustNotBeNullAccessor(value => $"Vui lòng nhập giá trị hợp lệ (\"{value}\" không dùng được).");
    messages.SetMissingBindRequiredValueAccessor(field => $"Thiếu giá trị cho {field}.");
    messages.SetMissingKeyOrValueAccessor(() => "Thiếu giá trị.");
    messages.SetMissingRequestBodyRequiredValueAccessor(() => "Thiếu dữ liệu gửi lên.");
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");

// Header bảo mật cơ bản cho mọi phản hồi.
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseStaticFiles();
app.UseRouting();

app.UseResponseCaching();
app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

// ---------------- Tự tạo database + dữ liệu mẫu ----------------
using (var scope = app.Services.CreateScope())
{
    await DbInitializer.SeedAsync(scope.ServiceProvider);
}

// Link chia sẻ ngắn gọn: /s/{mã} cho bài hát, /p/{mã} cho playlist.
app.MapControllerRoute("share-song", "s/{token}", new { controller = "Songs", action = "Shared" });
app.MapControllerRoute("share-playlist", "p/{code}", new { controller = "Playlists", action = "Shared" });
app.MapControllerRoute("member", "u/{id}", new { controller = "Members", action = "Details" });
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

static Task AjaxAware(Microsoft.AspNetCore.Authentication.RedirectContext<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions> context, int status)
{
    var isAjax = context.Request.Headers.XRequestedWith == "XMLHttpRequest"
                 || context.Request.Headers.Accept.ToString().Contains("application/json");
    if (isAjax)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    context.Response.Redirect(context.RedirectUri);
    return Task.CompletedTask;
}

// Cho phép dự án kiểm thử tham chiếu tới lớp Program.
public partial class Program;
