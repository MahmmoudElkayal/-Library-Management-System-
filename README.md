# Library Management System

A full-featured web application for managing a library's books, inventory, authors, categories, borrowing workflow, fines, and member accounts. Built with **ASP.NET Core MVC** on **.NET 10.0** following **SOLID principles** and clean architectural patterns.

## Features

### Authentication & Authorization
- Role-based access control with **Admin** and **Member** roles
- Login by username or email with account lockout protection (5 failed attempts → 15 min lockout)
- Unique email enforcement and strong password policy (min 8 chars, uppercase, lowercase, digit, special character)
- User registration with magic-byte validated profile image upload
- Dedicated `AccessDenied` view and hardened authentication (`__LibraryAuth`) and antiforgery cookies (`HttpOnly`, `SameSite=Lax`, `SecurePolicy.Always` in non-development)
- IP-based rate limiting on `Login` and `Register` (`AuthPolicy`: 10 requests/min/IP returning HTTP `429` with `Retry-After`)
- Transactional role assignment on registration (rolls back user and uploaded avatar on failure) and atomic profile updates (`UserManager.UpdateAsync` with security stamp refresh)

### Admin Dashboard & Directory
- **Live Dashboard** — Real-time KPIs (total books/copies, available titles, registered members, active borrows, pending requests, overdue loans, unpaid fines `$`) plus recent pending requests and overdue loans
- **Books** — Full CRUD with cover image upload (extension + size + magic-byte validated), `Description`, `PublishedYear`, `TotalCopies` / `AvailableCopies`, search, category/author filters, and pagination
- **Authors & Categories** — Full CRUD with safe delete guards preventing removal when linked books exist
- **Borrow Records** — Search/filter/paginate borrows, approve/reject requests (decrements availability and sets `DueDate`), direct borrow assignment with member existence validation, and atomic return processing (restores availability, auto-creates overdue fines, and surfaces a dedicated `TempData["Warning"]` banner on late returns)
- **Fines** — Search/filter/paginate fines, create manual fines with reason and member-borrow validation, mark fines as paid with `PaidDate`
- **Members Directory** — Browse/search registered members, view active borrow counts, unpaid fine balances, and full member history

### Member Portal
- Search and filter the book catalog by title, author, ISBN, or category with real-time availability badges
- One-click **Request This Book** from book details (enforces stock availability, active borrow limits, and unpaid-fine checks)
- View **My Borrows** with due dates, overdue indicators, and **Cancel Request** for pending requests
- View **My Fines** with unpaid balance and payment history
- Edit profile (username, email, address, profile image)

### Borrow Workflow
1. Member requests an available book → status: `Pending`
2. Admin reviews and approves → `AvailableCopies` decremented, `DueDate` calculated, status: `Borrowed` (or `Rejected`)
3. Member returns the book → `AvailableCopies` restored; if returned on time → status: `Returned`
4. If returned after `DueDate` → status: `Overdue` (`Returned Late`) and an unpaid `Fine` (`$1.00/day` configurable) is created atomically in the same transaction

### Security & Reliability
- **HTTP Security Headers & Strict CSP**: `SecurityHeadersMiddleware` sets `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, and `Content-Security-Policy` (`script-src 'self'`, no inline scripts; confirmations handled via `data-confirm` in `wwwroot/js/site.js`), with Kestrel's `Server` header disabled
- **Path-Traversal Protected File Storage**: `LocalFileStorageService` validates single-segment paths and enforces canonical `Path.GetFullPath` containment under `wwwroot/images` alongside extension, size (2 MB), and magic-byte signature validation
- **UTC Time Standard**: All database timestamps are stored in UTC (`DateTime.UtcNow` / SQL `GETUTCDATE()`) and converted to local display time via `DateTimeExtensions`
- **Patched Dependencies**: EF Core and ASP.NET Core Identity packages pinned to `10.0.16` with 0 known NuGet vulnerabilities

## Architecture & Design Patterns

- **SOLID Principles**: Thin controllers, dedicated service interfaces (`IBorrowService`, `IDashboardService`, `IFileStorageService`), LSP-compliant ViewModel inheritance, segregated repository interfaces (`IRepository<T>` + specialized interfaces), and constructor Dependency Inversion
- **Repository & Unit of Work Patterns**: Async EF Core repositories (`AsNoTracking()` on read queries) coordinated via `IUnitOfWork` for atomic multi-table saves
- **Service Layer & Result Pattern**: `BorrowService` and `DashboardService` encapsulate domain rules and return `ServiceResult`
- **Options Pattern**: Configurable `LibrarySettings` (`LoanPeriodDays`, `DailyFineRate`, `MaxActiveBorrowsPerMember`, `BlockBorrowIfUnpaidFines`) in `appsettings.json`

## Prerequisites

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
- [SQL Server](https://www.microsoft.com/sql-server) (Express or Developer edition)

## Getting Started

### 1. Configure the Database

Update `Library Management System/appsettings.json` if needed:

```json
{
  "ConnectionStrings": {
    "cs": "Data Source=.;Initial Catalog=LibraryMgmt;Integrated Security=True;Encrypt=False;Trust Server Certificate=True"
  }
}
```

### 2. Configure the Admin Password (Secrets)

Never commit passwords to `appsettings.Development.json`. Configure `AdminPassword` with .NET User Secrets (for development) or an environment variable (for production):

```bash
cd "Library Management System"
dotnet user-secrets set "AdminPassword" "YourStrongPassword123!"
```

### 3. Apply Database Migrations

All EF Core migrations (including `AddInventoryDueDateAndFineDetails` and `UseUtcDefaultForFineCreatedDate`) are already included in `Migrations/`:

```bash
cd "Library Management System"
dotnet ef database update
```

### 4. Build & Run

```bash
cd "Library Management System"
dotnet build
dotnet run
```

The application runs at `http://localhost:5226` (or via Visual Studio `http` profile).

## Project Structure

```
Library Management System/
├── Attributes/              # AllowedFileExtensionsAttribute (extension, size & magic-byte validation)
├── Controllers/             # Thin MVC controllers (Account, Authors, Books, Borrow, Categories, Fines, Home, Member, Members)
├── Data/                    # DbSeeder (role & admin seeding)
├── Helpers/                 # DateTimeExtensions for UTC storage and local display conversion
├── Interfaces/              # IRepository<T>, entity repositories, IUnitOfWork, IBorrowService, IDashboardService, IFileStorageService
├── Middleware/              # SecurityHeadersMiddleware (CSP, X-Frame-Options, nosniff, Referrer & Permissions policies)
├── Migrations/              # EF Core migrations
├── Models/                  # LibraryDbContext, Book, Author, Category, BorrowRecord, BorrowStatus, Fine, LibraryMember
├── Options/                 # LibrarySettings (Options pattern)
├── Repositories/            # Generic Repository<T>, specialized repositories, UnitOfWork
├── Services/                # BorrowService, DashboardService, LocalFileStorageService, ServiceResult
├── ViewModels/              # Inherited Edit ViewModels, PagedResult<T>, Filter & Dashboard ViewModels
├── Views/                   # Razor views with local Bootstrap 5 & _Pagination partial
├── wwwroot/                 # Static assets (js/site.js, css/site.css, local Bootstrap 5)
├── appsettings.json
├── appsettings.Development.json
├── Program.cs
└── LibraryManagementSystem.csproj
```
