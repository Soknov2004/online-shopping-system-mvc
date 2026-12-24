using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OnlineShoppingSystem.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddHttpClient();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// ១. ចុះឈ្មោះ Identity & Roles (ចាំបាច់សម្រាប់ UserManager & SignInManager)
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

// Seed Roles និង Admin Accounts ដំបូង
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

    const string adminRole = "Admin";

    if (!await roleManager.RoleExistsAsync(adminRole))
        await roleManager.CreateAsync(new IdentityRole(adminRole));

    const string ownerEmail = "soknovsambath@gmail.com";
    var ownerUser = await userManager.FindByEmailAsync(ownerEmail);
    if (ownerUser != null && !await userManager.IsInRoleAsync(ownerUser, adminRole))
        await userManager.AddToRoleAsync(ownerUser, adminRole);

    const string defaultAdminEmail = "admin@group5shop.com";
    var defaultAdminUser = await userManager.FindByEmailAsync(defaultAdminEmail);
    if (defaultAdminUser == null)
    {
        defaultAdminUser = new IdentityUser
        {
            UserName = defaultAdminEmail,
            Email = defaultAdminEmail,
            EmailConfirmed = true
        };
        var created = await userManager.CreateAsync(defaultAdminUser, "Admin@123");
        if (created.Succeeded)
            await userManager.AddToRoleAsync(defaultAdminUser, adminRole);
    }
    else if (!await userManager.IsInRoleAsync(defaultAdminUser, adminRole))
    {
        await userManager.AddToRoleAsync(defaultAdminUser, adminRole);
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// ២. Authentication ត្រូវនៅមុខ Authorization
app.UseAuthentication();
app.UseAuthorization();

app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Shop}/{action=Index}/{id?}");

app.Run();
