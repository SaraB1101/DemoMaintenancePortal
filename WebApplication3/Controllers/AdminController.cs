using UserPortal.Data;
using UserPortal.Models;
using UserPortal.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace UserPortal.Controllers
{
    [Authorize(Roles = "Admin,SuperAdmin")]
    /// <summary>
    /// Administrative operations for user management, activation, and role maintenance.
    /// </summary>
    public class AdminController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITicketNotificationService _notificationService;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;

        public AdminController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, ITicketNotificationService ticketNotificationService, ApplicationDbContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _notificationService = ticketNotificationService;
            _context = context;
        }

        /// <summary>
        /// Lists users with role/status/search filters and pagination.
        /// </summary>
        public async Task<IActionResult> Users(
    string role,
    bool? isActive,
    string search,
    int page = 1)
        {
            int pageSize = 5;

            var users = await _userManager.Users
                .Include(u => u.Company)
                .Include(u => u.Department)
                .ToListAsync();

            var userList = new List<UserListViewModel>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                var userRole = roles.FirstOrDefault() ?? "No Role";

                // 🔎 SEARCH
                if (!string.IsNullOrWhiteSpace(search) &&
                    !(user.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                      user.Email.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                      user.EmployeeNumber.Contains(search, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                // 🎯 ROLE FILTER
                if (!string.IsNullOrEmpty(role) && userRole != role)
                    continue;

                // 🎯 STATUS FILTER
                if (isActive.HasValue && user.IsActive != isActive.Value)
                    continue;

                userList.Add(new UserListViewModel
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    EmployeeId = user.EmployeeId,
                    Role = userRole,
                    IsActive = user.IsActive,
                    EmployeeNumber = user.EmployeeNumber,
                    CreatedAt = user.CreatedAt,
                    LastUpdatedAt = user.LastUpdatedAt,
                    CompanyName = user.Company?.Name,
                    Country = user.Company?.Country
                });
            }

            // 📄 PAGINATION
            int totalItems = userList.Count;

            var paginatedUsers = userList
                .OrderBy(u => u.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            // 📦 ViewBag for UI
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

            ViewBag.CurrentRole = role;
            ViewBag.CurrentStatus = isActive;
            ViewBag.Search = search;

            ViewBag.Roles = await _roleManager.Roles
                .Select(r => r.Name)
                .ToListAsync();

            return View(paginatedUsers);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(string id)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return NotFound();

            var currentUser = await _userManager.GetUserAsync(User);

            // Get roles
            var targetRoles = await _userManager.GetRolesAsync(user);
            var currentRoles = await _userManager.GetRolesAsync(currentUser);

            bool isTargetAdmin = targetRoles.Contains("Admin");
            bool isTargetSuperAdmin = targetRoles.Contains("SuperAdmin");
            bool isCurrentSuperAdmin = currentRoles.Contains("SuperAdmin");

            // 🚫 Prevent self-deactivation (optional but recommended)
            if (currentUser.Id == user.Id)
            {
                return Forbid();
            }

            // 🚫 Admins cannot deactivate Admins or SuperAdmins
            if (!isCurrentSuperAdmin && (isTargetAdmin || isTargetSuperAdmin))
            {
                return Forbid();
            }

            user.IsActive = false;

            await _userManager.UpdateAsync(user);

            await _notificationService.NotifyUserDeactivated(user);

            return RedirectToAction("Users");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Activate(string id)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return NotFound();

            var currentUser = await _userManager.GetUserAsync(User);

            var targetRoles = await _userManager.GetRolesAsync(user);
            var currentRoles = await _userManager.GetRolesAsync(currentUser);

            bool isTargetAdmin = targetRoles.Contains("Admin");
            bool isTargetSuperAdmin = targetRoles.Contains("SuperAdmin");
            bool isCurrentSuperAdmin = currentRoles.Contains("SuperAdmin");

            if (currentUser.Id == user.Id)
            {
                return Forbid();
            }

            if (!isCurrentSuperAdmin && (isTargetAdmin || isTargetSuperAdmin))
            {
                return Forbid();
            }

            user.IsActive = true;

            await _userManager.UpdateAsync(user);

            return RedirectToAction("Users");
        }

        public IActionResult CreateUser()
        {
            ViewBag.Roles = new SelectList(_roleManager.Roles.Select(r => r.Name));
            ViewBag.Companies = new SelectList(_context.Companies, "Id", "Name");
            ViewBag.Departments = new SelectList(_context.Departments, "Id", "Name");

            return View();
        }

        /// <summary>
        /// Creates a new user account and sends credentials by email.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUser(CreateUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Roles = new SelectList(_roleManager.Roles.Select(r => r.Name));
                ViewBag.Companies = new SelectList(_context.Companies, "Id", "Name");
                ViewBag.Departments = new SelectList(_context.Departments, "Id", "Name");

                return View(model);
            }


            string email = model.Email ?? string.Empty;

            if (string.IsNullOrWhiteSpace(email))
            {
                var cleanName = new string(model.Name
                    .Where(char.IsLetterOrDigit)
                    .ToArray());

                var baseEmail = cleanName + "@gmail.com";

                email = baseEmail;
                int counter = 2;

                while (await _userManager.FindByEmailAsync(email) != null)
                {
                    email = model.Name.Replace(" ", ".") + counter + "@gmail.com";
                    counter++;
                }
            }

            var tempPassword = "Temp" + Guid.NewGuid().ToString("N").Substring(0, 8) + "!";

            var employeeId = await GenerateEmployeeIdAsync(model.Role);
            
            if (model.CompanyId == null || !await _context.Companies.AnyAsync(c => c.Id == model.CompanyId))
            {
                ModelState.AddModelError("CompanyId", "Invalid company selected.");
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                Name = model.Name,
                EmployeeId = employeeId,
                DepartmentId = model.DepartmentId,
                IsActive = true,
                EmployeeNumber = model.EmployeeNumber,
                Gender = model.Gender,
                CreatedAt = DateTime.UtcNow,
                TaxpayerNumber = model.TaxpayerNumber,
                CompanyId = model.CompanyId
            };

            var result = await _userManager.CreateAsync(user, tempPassword);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError("", error.Description);

                ViewBag.Roles = new SelectList(_roleManager.Roles.Select(r => r.Name));
                ViewBag.Companies = new SelectList(_context.Companies, "Id", "Name");
                ViewBag.Departments = new SelectList(_context.Departments, "Id", "Name");

                return View(model);
            }

            await _userManager.AddToRoleAsync(user, model.Role);

            await _notificationService.SendAccountCreatedEmail(
                email,
                "Your Maintenance System Account",
                $"Hello {model.Name},\n\nYour account has been created.\n\nEmail: {email}\nPassword: {tempPassword}\n\nPlease change your password after logging in."
            );

            return RedirectToAction("Users");
        }

        /// <summary>
        /// Generates a role-specific employee identifier with incremental numeric suffix.
        /// </summary>
        private async Task<string> GenerateEmployeeIdAsync(string role)
        {
            string prefix = role switch
            {
                "Employee" => "EMP",
                "Technician" => "TECH",
                "MaintenanceManager" => "MAN",
                "Admin" => "ADM",
                "SuperAdmin" => "SPADM",
                _ => throw new ArgumentException("Invalid role for ID generation")
            };

            // Get all users with this role
            var usersInRole = await _userManager.GetUsersInRoleAsync(role);

            int maxNumber = 0;

            foreach (var user in usersInRole)
            {
                if (!string.IsNullOrWhiteSpace(user.EmployeeId) && user.EmployeeId.StartsWith(prefix))
                {
                    // Extract the numeric part
                    var numberPart = user.EmployeeId.Substring(prefix.Length);
                    if (int.TryParse(numberPart, out var num))
                    {
                        if (num > maxNumber) maxNumber = num;
                    }
                }
            }

            int nextNumber = maxNumber + 1;

            // Format like EMP001, TECH002, MAN003, ADM004
            return $"{prefix}{nextNumber:D3}";
        }

        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            // Load user including the company
            var user = await _context.Users
                .Include(u => u.Company) 
                .Include(u => u.Department)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
                return NotFound();

            var roles = await _userManager.GetRolesAsync(user);

            var model = new UserDetailsViewModel
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                EmployeeId = user.EmployeeId,
                EmployeeNumber = user.EmployeeNumber,
                Department = user.Department != null ? user.Department.Name : "N/A",
                Gender = user.Gender,
                IsActive = user.IsActive,
                Role = roles.FirstOrDefault() ?? "No Role",
                CreatedAt = user.CreatedAt,
                LastUpdatedAt = user.LastUpdatedAt,
                TaxpayerNumber = user.TaxpayerNumber,
                CompanyName = user.Company?.Name,
                Country = user.Company?.Country
            };

            return View(model);
        }

        public async Task<IActionResult> Edit(string id)
        {
            if (id == null)
                return NotFound();

            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return NotFound();

            var roles = await _userManager.GetRolesAsync(user);

            var model = new CreateUserViewModel
            {
                Name = user.Name,
                Email = user.Email,
                DepartmentId = user.DepartmentId,
                EmployeeId = user.EmployeeId,
                EmployeeNumber = user.EmployeeNumber,
                Gender = user.Gender,
                Role = roles.FirstOrDefault()
            };

            ViewBag.Roles = new SelectList(_roleManager.Roles.Select(r => r.Name));
            ViewBag.Companies = new SelectList(_context.Companies, "Id", "Name", user.CompanyId);
            ViewBag.Departments = new SelectList(_context.Departments, "Id", "Name", user.DepartmentId);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, CreateUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Roles = new SelectList(_roleManager.Roles.Select(r => r.Name));
                ViewBag.Companies = new SelectList(_context.Companies, "Id", "Name");
                ViewBag.Departments = new SelectList(_context.Departments, "Id", "Name");
                return View(model);
            }

            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return NotFound();

            user.Name = model.Name;
            user.Email = model.Email;
            user.UserName = model.Email;
            user.EmployeeNumber = model.EmployeeNumber;
            user.DepartmentId = model.DepartmentId;
            user.Gender = model.Gender;
            user.LastUpdatedAt = DateTime.UtcNow;
            user.CompanyId = model.CompanyId;

            await _userManager.UpdateAsync(user);

            // Update role
            var currentRoles = await _userManager.GetRolesAsync(user);
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
            await _userManager.AddToRoleAsync(user, model.Role);

            return RedirectToAction("Users");
        }
    }
}
