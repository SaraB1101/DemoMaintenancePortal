# Demo Maintenance Portal

ASP.NET Core MVC web application for internal user and ticket management.

> Branding and company data in this repository are fictional and intended only for demo/portfolio use.

## Tech stack

- .NET 9 (`net9.0`)
- ASP.NET Core MVC + Razor Pages (Identity UI)
- Entity Framework Core
- SQL Server (default) / SQLite package also referenced
- MailKit for email notifications

## Project structure

- `UserPortal.sln` - solution file
- `WebApplication3/` - main web application project
  - `Controllers/` - MVC controllers
  - `Models/` - domain models and enums
  - `Data/` - `ApplicationDbContext` and data access setup
  - `Views/` - Razor MVC views
  - `Areas/Identity/` - ASP.NET Core Identity pages
  - `Migrations/` - EF Core migrations (local/private, excluded from publish in this repository)
  - `wwwroot/` - static files (CSS, images, scripts)

## Business workflow (ticket lifecycle)

This is the expected order of operations in the portal:

1. Employee creates a ticket.
2. Maintenance Manager reviews and assigns a Technician.
3. Technician starts the ticket (work in progress).
4. Technician finishes the ticket.
5. Employee who created the ticket reviews and approves completion.

This workflow reflects the operational chain from request to closure and should be followed for normal ticket execution.

## Roles and permissions

- `Employee`
  - Can create tickets.
  - Can review and approve completed tickets they created.
- `Technician`
  - Can view assigned tickets.
  - Can start and finish assigned work.
- `MaintenanceManager`
  - Can review incoming tickets.
  - Can assign technicians to tickets.
- `Admin`
  - Can create new users.
  - Can edit user/account data and operational records as needed.
- `SuperAdmin`
  - Has full administrative control.
  - Can create users and change data/settings at any time.

Only `Admin` and `SuperAdmin` can create new users.

## Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- SQL Server LocalDB or SQL Server instance

## Setup

1. Restore packages:
   - `dotnet restore`
2. Configure database and email settings in:
   - `WebApplication3/appsettings.json`
   - or use user-secrets / environment variables for sensitive values
3. Apply migrations (locally, if needed):
   - `dotnet ef database update --project WebApplication3`
4. Run the app:
   - `dotnet run --project WebApplication3`

## Default seeded users

At startup, the app seeds roles and sample users (if they do not already exist):

- `employee@test.com`
- `technician@test.com`
- `manager@test.com`
- `admin@test.com`
- `superadmin@test.com`

Default password in development seed: `Password123!`

## Security note

- Do **not** commit real credentials to source control.
- Prefer [Secret Manager](https://learn.microsoft.com/aspnet/core/security/app-secrets) for local development and environment variables for deployment.

## Publishing to GitHub checklist

- Remove or replace any real credentials from tracked files.
- Confirm `.gitignore` excludes local build output and user files.
- Confirm private/internal folders are excluded (for this setup, `WebApplication3/Migrations/` is ignored).
- Initialize git (if needed), then commit and push:
  - `git init`
  - `git add .`
  - `git commit -m "Initial commit"`
  - `git branch -M main`
  - `git remote add origin <your-repo-url>`
  - `git push -u origin main`
