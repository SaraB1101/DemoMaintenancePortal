using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using UserPortal.Data;
using UserPortal.Models;
using UserPortal.Services;

namespace UserPortal.Controllers
{
    /// <summary>
    /// Handles the full ticket lifecycle: creation, assignment, work progress, and employee approval.
    /// </summary>
    public class TicketsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITicketNotificationService _notifier;

        public TicketsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            ITicketNotificationService notifier)
        {
            _context = context;
            _userManager = userManager;
            _notifier = notifier;
        }
        private bool IsAdminOrSuperAdmin()
        {
            return User.IsInRole("Admin") || User.IsInRole("SuperAdmin");
        }
        /// <summary>
        /// Lists tickets visible to the current user with role-based filters and pagination.
        /// </summary>
        [Authorize]
        public async Task<IActionResult> Index(List<TicketStatus> statuses, List<TicketCriticality> criticalities, List<int?> departments, string search, int page = 1)
        {
            int pageSize = 5;

            var user = await _userManager.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == User.FindFirstValue(ClaimTypes.NameIdentifier));

            if (user == null) return Forbid();

            var userId = user.Id;
            var userCountry = user.Company?.Country;

            // Base query with includes
            IQueryable<Ticket> tickets = _context.Tickets
                .Include(t => t.CreatedBy)
                .ThenInclude(u => u.Department)
                .Include(t => t.Technician)
                .Include(t => t.Company)
                .AsQueryable();

            if (IsAdminOrSuperAdmin())
            {
                // Admin sees everything
                // No filtering
            }
            else if (User.IsInRole("Technician"))
            {
                // Technician sees only assigned tickets
                tickets = tickets.Where(t => t.TechnicianId == userId);
            }
            else if (User.IsInRole("Employee") || User.IsInRole("MaintenanceManager"))
            {
                if (userCountry == "PT")
                {
                    // Portugal: see all tickets from companies in Portugal
                    tickets = tickets.Where(t => t.Company.Country == "PT");
                }
                else if (userCountry == "NL")
                {
                    // Netherlands: only tickets from same company
                    tickets = tickets.Where(t => t.CompanyId == user.CompanyId);
                }
            }

            if (statuses != null && statuses.Any())
            {
                tickets = tickets.Where(t => statuses.Contains(t.Status));
            }

            if (criticalities != null && criticalities.Any())
            {
                tickets = tickets.Where(t => criticalities.Contains(t.Criticality));
            }

            if (departments != null && departments.Any())
            {
                tickets = tickets.Where(t => t.CreatedBy.DepartmentId.HasValue
                          && departments.Contains(t.CreatedBy.DepartmentId.Value));
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.ToLower();

                tickets = tickets.Where(t =>
                    t.Title.ToLower().Contains(search) ||
                    t.Description.ToLower().Contains(search) ||
                    (t.CreatedBy != null && t.CreatedBy.Name.ToLower().Contains(search)) ||
                    (t.Technician != null && t.Technician.Name.ToLower().Contains(search)) ||
                    (t.Equipment != null && t.Equipment.ToLower().Contains(search))
                );
            }

            int totalItems = await tickets.CountAsync();

            var ticketList = await tickets
                .OrderByDescending(t => t.Id) // always sort before paging
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            // Send pagination info to view
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            ViewBag.Search = search;

            ViewBag.Departments = await _context.Departments.ToListAsync();

            return View(ticketList);
        }

        /// <summary>
        /// Shows ticket details and related history while enforcing role/company access rules.
        /// </summary>
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var user = await _userManager.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == _userManager.GetUserId(User));

            var ticket = await _context.Tickets
                .Include(t => t.CreatedBy)
                .ThenInclude(u => u.Department)
                .Include(t => t.Technician)
                .Include(t => t.Pauses)
                .Include(t => t.Observations)
                    .ThenInclude(o => o.User)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (ticket == null) return NotFound();

            if (!IsAdminOrSuperAdmin())
            {
                if (User.IsInRole("Technician"))
                {
                    if (ticket.TechnicianId != user.Id)
                        return Forbid();
                }
                else
                {
                    if (user.Company?.Country == "PT")
                    {
                        if (ticket.Company.Country != "PT")
                            return Forbid();
                    }
                    else if (user.Company?.Country == "NL")
                    {
                        if (ticket.CompanyId != user.CompanyId)
                            return Forbid();
                    }
                }
            }

            return View(ticket);
        }

        /// <summary>
        /// Displays the ticket creation form for employees and administrators.
        /// </summary>
        [Authorize(Roles = "Employee,Admin,SuperAdmin")]
        public IActionResult Create()
        {
            ViewData["Type"] = new SelectList(Enum.GetValues(typeof(TicketType)));
            return View();
        }

        /// <summary>
        /// Creates a ticket and assigns server-managed fields such as creator, company, and initial status.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Employee,Admin,SuperAdmin")]
        public async Task<IActionResult> Create(Ticket ticket)
        {
            var user = await _userManager.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == _userManager.GetUserId(User));
            if (user == null) return Forbid();

            // Assign server-side only fields
            ticket.CreatedById = user.Id;
            ticket.RequestDate = DateTime.UtcNow;
            ticket.Status = TicketStatus.Open;
            if (user.CompanyId == null)
            {
                ModelState.AddModelError("", "User has no company assigned.");
            }
            else
            {
                ticket.CompanyId = user.CompanyId.Value;
            }

            // Prevent validation error for CompanyId
            ModelState.Remove(nameof(ticket.CompanyId));
            ModelState.Remove(nameof(ticket.Company));

            if (!ModelState.IsValid)
            {
                ViewData["Type"] = new SelectList(Enum.GetValues(typeof(TicketType)));
                return View(ticket);
            }

            _context.Add(ticket);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Opens the edit flow and redirects technicians to pause-reason editing when needed.
        /// </summary>
        public async Task<IActionResult> Edit(int? id)
        {
            var user = await _userManager.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == _userManager.GetUserId(User));

            var ticket = await _context.Tickets
                .Include(t => t.Pauses)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (ticket == null) return NotFound();

            if (ticket.Status == TicketStatus.Closed && !User.IsInRole("SuperAdmin"))
                return Forbid();

            var userId = _userManager.GetUserId(User);

            if (User.IsInRole("Employee"))
            {
                if (ticket.CreatedById != userId)
                    return Forbid();
            }

            if (User.IsInRole("Technician"))
            {
                if (ticket.TechnicianId != userId)
                    return Forbid();

                if (ticket.Status != TicketStatus.Pending)
                    return Forbid();

                var lastPause = ticket.Pauses
                    .Where(p => p.ResumeDate == null)
                    .OrderByDescending(p => p.PauseStart)
                    .FirstOrDefault();

                if (lastPause == null)
                    return Forbid();

                return RedirectToAction(nameof(EditPauseReason), new { id = lastPause.Id });
            }

            if (!IsAdminOrSuperAdmin() && ticket.CompanyId != user.CompanyId)
                return Forbid();
            ViewData["Type"] = new SelectList(Enum.GetValues(typeof(TicketType)));
            return View(ticket);
        }

        /// <summary>
        /// Updates editable ticket fields and triggers notifications when status changes.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Title,Description,CreatedById,TechnicianId,Equipment,RequestDate,BreakdownDate,ResolutionDate,RequiredResolutionDate,Status,Type,WorkStartDate,WorkEndDate,PendingReason, Criticality")] Ticket incoming)
        {
            if (id != incoming.Id) return NotFound();

            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();
            if (ticket.Status == TicketStatus.Closed && !User.IsInRole("SuperAdmin"))
            {
                return Forbid();
            }

            var userId = _userManager.GetUserId(User);

            if (User.IsInRole("Employee"))
            {
                if (ticket.CreatedById != userId)
                    return Forbid();
            }

            var oldStatus = ticket.Status;

            ticket.Title = incoming.Title;
            ticket.Description = incoming.Description;
            ticket.Equipment = incoming.Equipment;
            ticket.BreakdownDate = incoming.BreakdownDate;
            ticket.RequiredResolutionDate = incoming.RequiredResolutionDate;
            ticket.ResolutionDate = incoming.ResolutionDate;
            ticket.WorkStartDate = incoming.WorkStartDate;
            ticket.WorkEndDate = incoming.WorkEndDate;
            ticket.TechnicianId = incoming.TechnicianId;
            ticket.Type = incoming.Type;
            ticket.RequestDate = incoming.RequestDate;
            ticket.Status = incoming.Status;
            ticket.Criticality = incoming.Criticality;

            if (!ModelState.IsValid)
            {
                ViewData["Type"] = new SelectList(Enum.GetValues(typeof(TicketType)));
                return View(incoming);
            }

            try
            {
                await _context.SaveChangesAsync();

                if (oldStatus != ticket.Status)
                {
                    await _notifier.NotifyStatusChanged(ticket, oldStatus, ticket.Status);
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!TicketExists(ticket.Id)) return NotFound();
                else throw;
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Tickets/Delete/5
        [Authorize(Roles = "Employee, MaintenanceManager,Admin,SuperAdmin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var user = await _userManager.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == _userManager.GetUserId(User));

            var ticket = await _context.Tickets
                .Include(t => t.CreatedBy)
                .Include(t => t.Technician)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (ticket == null) return NotFound();
            var userId = _userManager.GetUserId(User);

            if (User.IsInRole("Employee"))
            {
                if (ticket.CreatedById != userId)
                    return Forbid();
            }

            if (!IsAdminOrSuperAdmin() && ticket.CompanyId != user.CompanyId)
                return Forbid();

            return View(ticket);
        }

        // POST: Tickets/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            var userId = _userManager.GetUserId(User);

            if (User.IsInRole("Employee"))
            {
                if (ticket.CreatedById != userId)
                    return Forbid();
            }
            if (ticket != null)
            {
                _context.Tickets.Remove(ticket);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        private bool TicketExists(int id) => _context.Tickets.Any(e => e.Id == id);

        [Authorize(Roles = "MaintenanceManager,Admin,SuperAdmin")]
        public async Task<IActionResult> AssignTechnician(int id)
        {
            var ticket = await _context.Tickets
                .Include(t => t.CreatedBy)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (ticket == null) return NotFound();

            var user = await _userManager.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == _userManager.GetUserId(User));

            var technicians = (await _userManager.GetUsersInRoleAsync("Technician"))
                .Where(t => t.CompanyId == user.CompanyId)
                .ToList();
            ViewBag.Technicians = new SelectList(technicians, "Id", "Name");

            return View(ticket);
        }

        /// <summary>
        /// Assigns a technician and planned date/time, moving the ticket to pending.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "MaintenanceManager,Admin,SuperAdmin")]
        public async Task<IActionResult> AssignTechnician(int id, string technicianId, DateTime plannedDate, [FromForm] double? plannedTime)
        {
            Console.WriteLine($"TIME RECEIVED: {plannedTime}");

            if (plannedTime == null)
            {
                return Content("plannedTime is NULL → form not binding");
            }

            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            if (!plannedTime.HasValue || plannedTime.Value <= 0)
            {
                ModelState.AddModelError(nameof(plannedTime), "Please enter a valid planned time.");
                // reload view with error
                var user = await _userManager.Users
                    .Include(u => u.Company)
                    .FirstOrDefaultAsync(u => u.Id == _userManager.GetUserId(User));
                var technicians = (await _userManager.GetUsersInRoleAsync("Technician"))
                    .Where(t => t.CompanyId == user.CompanyId)
                    .ToList();
                ViewBag.Technicians = new SelectList(technicians, "Id", "Name");
                return View(ticket);
            }

            var oldStatus = ticket.Status;
            ticket.TechnicianId = technicianId;
            ticket.Status = TicketStatus.Pending;
            ticket.PlannedDate = plannedDate;
            ticket.PlannedTime = plannedTime.Value;

            await _context.SaveChangesAsync();

            if (oldStatus != ticket.Status)
            {
                var reloaded = await _context.Tickets
                    .Include(t => t.CreatedBy)
                    .Include(t => t.Technician)
                    .Include(t => t.Pauses)
                    .FirstOrDefaultAsync(t => t.Id == ticket.Id);

                await _notifier.NotifyStatusChanged(reloaded ?? ticket, oldStatus, ticket.Status);
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Starts work on a ticket and resumes any open pause entry.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "Technician,Admin,SuperAdmin")]
        public async Task<IActionResult> StartWork(int id)
        {
            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            var user = await _userManager.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == _userManager.GetUserId(User));
            if (user == null) return Forbid();
            if (!IsAdminOrSuperAdmin() && ticket.TechnicianId != user.Id)
                return Forbid();

            var oldStatus = ticket.Status;

            var openPause = await _context.TicketPauses
                .Where(p => p.TicketId == id && p.ResumeDate == null)
                .OrderByDescending(p => p.PauseStart)
                .FirstOrDefaultAsync();

            if (openPause != null)
            {
                openPause.ResumeDate = DateTime.UtcNow;
            }

            if (ticket.WorkStartDate == default || ticket.WorkStartDate == null)
            {
                ticket.WorkStartDate = DateTime.UtcNow;
            }

            ticket.Status = TicketStatus.InProgress;

            await _context.SaveChangesAsync();

            if (oldStatus != ticket.Status)
            {
                var reloaded = await _context.Tickets
                    .Include(t => t.CreatedBy)
                    .Include(t => t.Technician)
                    .Include(t => t.Pauses)
                    .FirstOrDefaultAsync(t => t.Id == ticket.Id);

                await _notifier.NotifyStatusChanged(reloaded ?? ticket, oldStatus, ticket.Status);
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Pauses active work and records a pause reason for history and notifications.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "Technician,Admin,SuperAdmin")]
        public async Task<IActionResult> PauseWork(int id, string reason)
        {
            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            var user = await _userManager.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == _userManager.GetUserId(User));
            if (user == null) return Forbid();
            if (!User.IsInRole("Admin") && ticket.TechnicianId != user.Id)
                return Forbid();

            var oldStatus = ticket.Status;

            var pause = new TicketPause
            {
                TicketId = ticket.Id,
                PauseStart = DateTime.UtcNow,
                Reason = reason ?? string.Empty
            };

            _context.TicketPauses.Add(pause);

            ticket.Status = TicketStatus.Pending;

            await _context.SaveChangesAsync();

            if (oldStatus != ticket.Status)
            {
                var reloaded = await _context.Tickets
                    .Include(t => t.CreatedBy)
                    .Include(t => t.Technician)
                    .Include(t => t.Pauses)
                    .FirstOrDefaultAsync(t => t.Id == ticket.Id);

                await _notifier.NotifyStatusChanged(reloaded ?? ticket, oldStatus, ticket.Status);
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Marks the ticket as finished by technician and sends it for employee approval.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "Technician,Admin,SuperAdmin")]
        public async Task<IActionResult> FinishWork(int id)
        {
            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            var user = await _userManager.Users
                .Include(u => u.Company)
                .FirstOrDefaultAsync(u => u.Id == _userManager.GetUserId(User));
            if (user == null) return Forbid();
            if (!IsAdminOrSuperAdmin() && ticket.TechnicianId != user.Id)
                return Forbid();

            var oldStatus = ticket.Status;

            ticket.WorkEndDate = DateTime.Now;
            ticket.ResolutionDate = DateTime.Now;
            ticket.Status = TicketStatus.AwaitingApproval;

            await _context.SaveChangesAsync();

            if (oldStatus != ticket.Status)
            {
                var reloaded = await _context.Tickets
                    .Include(t => t.CreatedBy)
                    .Include(t => t.Technician)
                    .Include(t => t.Pauses)
                    .FirstOrDefaultAsync(t => t.Id == ticket.Id);

                await _notifier.NotifyStatusChanged(reloaded ?? ticket, oldStatus, ticket.Status);
            }

            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Technician,Admin,SuperAdmin")]
        public async Task<IActionResult> EditPauseReason(int id)
        {
            var pause = await _context.TicketPauses
                .Include(p => p.Ticket)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pause == null)
                return NotFound();

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!IsAdminOrSuperAdmin() && pause.Ticket.TechnicianId != userId)
                return Forbid();

            if (pause.ResumeDate != null)
                return Forbid();

            if (pause.Ticket.Status != TicketStatus.Pending)
                return Forbid();

            return View(pause);
        }

        /// <summary>
        /// Approves a resolved ticket and closes it.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Technician,Admin,SuperAdmin")]
        public async Task<IActionResult> EditPauseReason(int id, string reason)
        {
            var pause = await _context.TicketPauses
                .Include(p => p.Ticket)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pause == null)
                return NotFound();

            var userId = _userManager.GetUserId(User);

            if (!IsAdminOrSuperAdmin() && pause.Ticket.TechnicianId != userId)
                return Forbid();

            if (pause.ResumeDate != null)
                return Forbid();

            if (pause.Ticket.Status != TicketStatus.Pending)
                return Forbid();

            pause.Reason = reason ?? string.Empty;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Details), new { id = pause.TicketId });
        }

        /// <summary>
        /// Rejects a resolution, returns the ticket to pending, and records the rejection reason.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "Employee,Admin,SuperAdmin")]
        public async Task<IActionResult> Approve(int id)
        {
            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            var userId = _userManager.GetUserId(User);

            if (!IsAdminOrSuperAdmin() && ticket.CreatedById != userId)
                return Forbid();

            if (ticket.Status != TicketStatus.AwaitingApproval)
                return Forbid();

            ticket.Status = TicketStatus.Closed;
            ticket.ApprovalDate = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize(Roles = "Employee,Admin,SuperAdmin")]
        public async Task<IActionResult> Reject(int id, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                ModelState.AddModelError(nameof(reason), "Reason is required.");
                return RedirectToAction(nameof(Details), new { id });
            }

            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();

            var userId = _userManager.GetUserId(User);
            if (!IsAdminOrSuperAdmin() && ticket.CreatedById != userId)
                return Forbid();

            if (ticket.Status != TicketStatus.AwaitingApproval) return Forbid();

            var oldStatus = ticket.Status;

            // mark ticket pending and store rejection reason
            ticket.Status = TicketStatus.Pending;
            ticket.RejectionReason = reason;

            // record a pause entry for history (so technician and logs see why)
            var pause = new TicketPause
            {
                TicketId = ticket.Id,
                PauseStart = DateTime.UtcNow,
                Reason = reason
            };

            _context.TicketPauses.Add(pause);

            await _context.SaveChangesAsync();

            // reload with related data for notifications
            var reloaded = await _context.Tickets
                .Include(t => t.Technician)
                .Include(t => t.CreatedBy)
                .Include(t => t.Pauses)
                .FirstOrDefaultAsync(t => t.Id == ticket.Id);

            // notify assigned technician about rejection (best-effort)
            await _notifier.NotifyTicketRejected(reloaded ?? ticket, reason);

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> AddObservation(int ticketId, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return RedirectToAction(nameof(Details), new { id = ticketId });

            var ticket = await _context.Tickets.FindAsync(ticketId);
            if (ticket == null)
                return NotFound();

            var userId = _userManager.GetUserId(User);

            var observation = new TicketObservation
            {
                TicketId = ticketId,
                UserId = userId,
                Message = message,
                CreatedAt = DateTime.UtcNow
            };

            _context.TicketObservations.Add(observation);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Details), new { id = ticketId });
        }

    }
}
