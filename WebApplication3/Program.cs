using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using UserPortal.Data;
using UserPortal.Models;
using UserPortal.Services;

// Configure default culture for date/time and number formatting.
var culture = new CultureInfo("en-US");

CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var builder = WebApplication.CreateBuilder(args);

// Register infrastructure and application services.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<ApplicationUser>(options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultUI();

builder.Services.AddControllersWithViews(options =>
{
    var policy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.Filters.Add(new AuthorizeFilter(policy));
});

builder.Services.AddScoped<ITicketNotificationService, TicketNotificationService>();

var app = builder.Build();

// Seed roles and sample users for development/demo scenarios.
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    var context = services.GetRequiredService<ApplicationDbContext>();

    string[] roles = { "Employee", "Technician", "MaintenanceManager", "Admin", "SuperAdmin" };
    var company = await context.Companies.FirstOrDefaultAsync(c => c.Name == "Northwind Manufacturing");

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }
    }
    
    if (await userManager.FindByEmailAsync("employee@test.com") == null)
    {
        var employee = new ApplicationUser
        {
            UserName = "employee@test.com",
            Email = "employee@test.com",
            Name = "Test Employee",
            EmployeeId = "EMP001",
            DepartmentId = 5,
            EmployeeNumber = "NUMBEREMP001",
            Gender = "Male",
            TaxpayerNumber = "123456789",
            CompanyId = company?.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            LastUpdatedAt = DateTime.UtcNow
        };

        await userManager.CreateAsync(employee, "Password123!");
        await userManager.AddToRoleAsync(employee, "Employee");
    }

    if (await userManager.FindByEmailAsync("technician@test.com") == null)
    {
        var technician = new ApplicationUser
        {
            UserName = "technician@test.com",
            Email = "technician@test.com",
            Name = "Test Technician",
            EmployeeId = "TECH001",
            DepartmentId = 6,
            EmployeeNumber = "NUMBERTECH001",
            Gender = "Male",
            TaxpayerNumber = "223456789",
            CompanyId = company?.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            LastUpdatedAt = DateTime.UtcNow
        };

        await userManager.CreateAsync(technician, "Password123!");
        await userManager.AddToRoleAsync(technician, "Technician");
    }

    if (await userManager.FindByEmailAsync("manager@test.com") == null)
    {
        var manager = new ApplicationUser
        {
            UserName = "manager@test.com",
            Email = "manager@test.com",
            Name = "Test Manager",
            EmployeeId = "MAN001",
            DepartmentId = 6,
            EmployeeNumber = "NUMBERMAN001",
            Gender = "Male",
            TaxpayerNumber = "323456789",
            CompanyId = company?.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            LastUpdatedAt = DateTime.UtcNow
        };

        await userManager.CreateAsync(manager, "Password123!");
        await userManager.AddToRoleAsync(manager, "MaintenanceManager");
    }

    if (await userManager.FindByEmailAsync("admin@test.com") == null)
    {
        var admin = new ApplicationUser
        {
            UserName = "admin@test.com",
            Email = "admin@test.com",
            Name = "System Admin",
            EmployeeId = "ADM001",
            DepartmentId = 11,
            EmployeeNumber = "NUMBERADMIN001",
            Gender = "Male",
            TaxpayerNumber = "523456789",
            CompanyId = company?.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            LastUpdatedAt = DateTime.UtcNow
        };

        await userManager.CreateAsync(admin, "Password123!");
        await userManager.AddToRoleAsync(admin, "Admin");
    }

    if (await userManager.FindByEmailAsync("superadmin@test.com") == null)
    {
        var superadmin = new ApplicationUser
        {
            UserName = "superadmin@test.com",
            Email = "superadmin@test.com",
            Name = "Test Super Admin",
            EmployeeId = "SPADMN001",
            DepartmentId = 5,
            EmployeeNumber = "NUMBERSUPERADMIN001",
            Gender = "Female",
            TaxpayerNumber = "123456789",
            CompanyId = company?.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            LastUpdatedAt = DateTime.UtcNow
        };

        await userManager.CreateAsync(superadmin, "Password123!");
        await userManager.AddToRoleAsync(superadmin, "SuperAdmin");
    }
}

// Configure the HTTP request pipeline and endpoint routing.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
