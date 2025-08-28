using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SecureBankMvc.Data;
using SecureBankMvc.Filters;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// ---------------- Serilog ----------------
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("Logs/app-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();
builder.Host.UseSerilog();

// --------- Database & Identity (SQLite) ----------
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services
    .AddIdentity<AppUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 6;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

// Register global exception filter type (it uses ILogger)
builder.Services.AddScoped<GlobalExceptionFilter>();

// MVC + require HTTPS globally
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService(typeof(GlobalExceptionFilter));
});

// Data protection, session not strictly required with Identity but left out for simplicity

var app = builder.Build();

// ------------------ DB migrate & seed ------------------
using (var scope = app.Services.CreateScope())
{
    var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    ctx.Database.Migrate();

    var roleMgr = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userMgr = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    string[] roles = new[] { "Admin", "User" };
    foreach (var r in roles)
        if (!await roleMgr.RoleExistsAsync(r))
            await roleMgr.CreateAsync(new IdentityRole(r));

    // create admin
    var admin = await userMgr.FindByNameAsync("admin");
    if (admin == null)
    {
        admin = new AppUser { UserName = "admin", Email = "admin@demo.local", EmailConfirmed = true };
        await userMgr.CreateAsync(admin, "Admin@123");
        await userMgr.AddToRoleAsync(admin, "Admin");
    }

    var user = await userMgr.FindByNameAsync("user1");
    if (user == null)
    {
        user = new AppUser { UserName = "user1", Email = "user1@demo.local", EmailConfirmed = true };
        await userMgr.CreateAsync(user, "User@123");
        await userMgr.AddToRoleAsync(user, "User");
    }
}

// ---------------- middleware ----------------
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Redirect 403 responses to AccessDenied page
app.Use(async (context, next) =>
{
    await next();
    if (context.Response.StatusCode == 403)
    {
        // avoid redirect loop for access denied page itself
        if (!context.Request.Path.StartsWithSegments("/Account/AccessDenied"))
            context.Response.Redirect("/Account/AccessDenied");
    }
});

// routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");


app.Run();
