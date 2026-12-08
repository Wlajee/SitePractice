using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using MyMvcApp.Data;
using MyMvcApp.Infrastructure;
using MyMvcApp.Models;
using MyMvcApp.Services;
using System.Globalization;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

// 1. Получаем строку подключения из appsettings.json
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? "Server=localhost;Database=my_eco_db;Uid=root;Pwd=;";

// 2. Регистрация контекста базы данных MySQL (Pomelo)
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// 3. Настройка аутентификации с использованием Cookies
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
    });

// 4. Добавление сервисов MVC
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromDays(7);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".Tropa.Cart";
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<SiteSettingsFilter>();
builder.Services.AddControllersWithViews(options => options.Filters.AddService<SiteSettingsFilter>());

// 4.1. Хеширование паролей (PBKDF2 из ASP.NET Core Identity)
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

// 4.2. Сжатие ответов для быстрой загрузки страниц
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);

var app = builder.Build();

// 4.3. Автоматически применяем миграции и наполняем витрину демо-данными
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

// 5. Настройка глобальной культуры (чтобы цены с точкой/запятой корректно обрабатывались)
var supportedCultures = new[] { new CultureInfo("ru-RU"), new CultureInfo("en-US") };
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("ru-RU"),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures
});

// 6. Настройка конвейера обработки HTTP-запросов (Middleware)
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseResponseCompression();

// Статические файлы кешируем на неделю (в ссылках есть asp-append-version)
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "public,max-age=604800";
    }
});

// 6.1. Человеко-понятные страницы ошибок (404, 403 и т.д.)
app.UseStatusCodePagesWithReExecute("/Home/Error", "?statusCode={0}");

app.UseRouting();

// Сессия для корзины
app.UseSession();

// Важно: Аутентификация всегда идет перед Авторизацией!
app.UseAuthentication();
app.UseAuthorization();

// 7. Настройка маршрутов по умолчанию
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();