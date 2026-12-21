using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskApp.Data;
using TaskApp.Models;
using TaskApp.Services;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

if (args.Contains("install-browser"))
    Environment.Exit(Microsoft.Playwright.Program.Main(
        args.Contains("--with-deps") ? ["install", "--with-deps", "chromium"] : ["install", "chromium"]));

var app = WebApplication.CreateBuilder(args);
var pg = app.Configuration.GetConnectionString("Pg");
app.Services.AddDbContext<Db>(o =>
{
    if (pg == null) o.UseSqlite("Data Source=app.db");
    else o.UseNpgsql(ToNpgsql(pg));
});
app.Services.AddIdentity<AppUser, IdentityRole>().AddEntityFrameworkStores<Db>().AddDefaultTokenProviders();
app.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
app.Services.ConfigureApplicationCookie(o => o.LoginPath = "/Account/Login");
app.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
app.Services.AddSession();
app.Services.AddSingleton<IGstLookup, GstPortal>();
app.Services.AddScoped<Hierarchy>();
app.Services.AddScoped<Mailer>();

var web = app.Build();
using (var s = web.Services.CreateScope())
{
    s.ServiceProvider.GetRequiredService<Db>().Database.EnsureCreated();
    var roles = s.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var r in new[] { "Admin", "Manager", "TeamLead", "Employee" })
        if (!await roles.RoleExistsAsync(r)) await roles.CreateAsync(new IdentityRole(r));
}

web.UseStaticFiles();
web.UseRouting();
web.UseSession();
web.UseAuthentication();
web.UseAuthorization();
web.MapDefaultControllerRoute();
web.Run();

static string ToNpgsql(string s)
{
    if (!s.StartsWith("postgres")) return s;
    var u = new Uri(s);
    var p = u.UserInfo.Split(':');
    return $"Host={u.Host};Port={(u.Port > 0 ? u.Port : 5432)};Database={u.AbsolutePath.TrimStart('/')};Username={Uri.UnescapeDataString(p[0])};Password={Uri.UnescapeDataString(p[1])};SSL Mode=Require";
}