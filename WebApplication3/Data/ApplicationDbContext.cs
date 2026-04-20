using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using UserPortal.Models;

namespace UserPortal.Data
{
    /// <summary>
    /// EF Core database context for Identity plus ticketing, company, and department entities.
    /// </summary>
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }
        public DbSet<Ticket> Tickets { get; set; } = default!;
        public DbSet<TicketPause> TicketPauses { get; set; } = default!;
        public DbSet<TicketObservation> TicketObservations { get; set; }
        public DbSet<Company> Companies { get; set; }
        public DbSet<Department> Departments { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Prevent cascade loops between users and tickets by using restricted delete behavior.
            builder.Entity<Ticket>()
                .HasOne(t => t.CreatedBy)
                .WithMany()
                .HasForeignKey(t => t.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Ticket>()
                .HasOne(t => t.Technician)
                .WithMany()
                .HasForeignKey(t => t.TechnicianId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TicketPause>()
                .HasOne(p => p.Ticket)
                .WithMany(t => t.Pauses)
                .HasForeignKey(p => p.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            // Seed base companies and departments for initial environment setup.
            builder.Entity<Company>().HasData(
               new Company { Id = 1, Name = "Northwind Manufacturing", Country = "PT", Address = "Avenida Central 100, Lisbon", TaxpayerNumber = "111111111" },
               new Company { Id = 2, Name = "Blue Harbor Logistics", Country = "PT", Address = "Rua Industrial 25, Porto", TaxpayerNumber = "222222222" },
               new Company { Id = 3, Name = "Atlas Field Services", Country = "PT", Address = "Praca das Oficinas 12, Braga", TaxpayerNumber = "333333333" }
           );

            builder.Entity<Department>().HasData(
               new Department { Id = 1, Name = "Production" },
               new Department { Id = 2, Name = "HR" },
               new Department { Id = 3, Name = "Crops" },
               new Department { Id = 4, Name = "Backoffice" },
               new Department { Id = 5, Name = "IT" },
               new Department { Id = 6, Name = "Maintenance" },
               new Department { Id = 7, Name = "Logistics" },
               new Department { Id = 8, Name = "Operations" },
               new Department { Id = 9, Name = "Management" },
               new Department { Id = 10, Name = "Cleaning" },
               new Department { Id = 11, Name = "Administration" },
               new Department { Id = 12, Name = "Planning" }
               );
        }


    }
}
