# Library Management System

A full-featured web application for managing a library's books, inventory, authors, categories, borrowing workflow, fines, and member accounts. Built with **ASP.NET Core MVC** on **.NET 10.0** following **SOLID principles** and clean architectural patterns.

## Features

### Authentication & Authorization
- Role-based access control with **Admin** and **Member** roles
- Login by username or email with account lockout protection (5 failed attempts → 15 min lockout)
- Unique email enforcement and strong password policy (min 8 chars, uppercase, lowercase, digit, special character)
- User registration with magic-byte validated profile image upload
- Dedicated `AccessDenied` view (HTTP `403`) and hardened authentication (`__LibraryAuth`) and antiforgery cookies (`HttpOnly`, `SameSite=Lax`, `SecurePolicy.Always` in non-development)
- IP-based rate limiting on `Login`, `Register`, `ForgotPassword`, and `ResetPassword` (`AuthPolicy`: 10 requests/min/IP returning HTTP `429` with `Retry-After`)
- Transactional role assignment on registration (rolls back user and uploaded avatar on failure) and atomic profile updates (`UserManager.UpdateAsync` with security stamp refresh)
- Member self-service password flows: **Change Password** (`Member/ChangePassword`) and rate-limited **Forgot / Reset Password** (`Account/ForgotPassword` → `Account/ResetPassword` with Base64Url tokens via `INotificationService`)

### Admin Dashboard & Directory
- **Live Dashboard** — Real-time KPIs (total books/copies, available titles, registered members, active borrows, pending requests, overdue loans, unpaid fines `$`) plus recent pending requests and overdue loans
- **Books** — Full CRUD with cover image upload (extension + size + magic-byte validated + live client-side preview), `Description`, `PublishedYear`, `TotalCopies` / `AvailableCopies`, optimistic concurrency (`[Timestamp] RowVersion`), soft-delete archiving & restore (`IsArchived`, `CreatedAtUtc`, `UpdatedAtUtc`), search, category/author/archived filters, waitlist counts, and pagination
- **Authors & Categories** — Full CRUD with search, pagination, book-count badges, and safe delete guards preventing removal when linked books exist
- **Borrow Records** — Search/filter/paginate borrows, approve/reject requests (decrements availability, sets `DueDate`, and fulfills active member reservations atomically), direct borrow assignment with member existence validation, loan renewals (`MaxRenewalsPerBorrow`), and atomic return processing (restores availability, auto-creates overdue fines, promotes next FIFO waitlist reservation, and surfaces `TempData["Warning"]` toast on late returns)
- **Reservations (Waitlist)** — Manage active waitlist holds (`Reservations/Index`) with FIFO promotion when copies return, held reservations are cancelled, or holds expire
- **Fines** — Search/filter/paginate fines, dynamic cascading Member → Borrow Record dropdown (`GET /Fines/GetBorrowsForMember`), reason & member-borrow validation, and mark fines as paid with `PaidDate`
- **Members Directory** — Browse/search registered members, view active borrow counts, unpaid fine balances, lockout status, full member history, and Admin **Lock/Unlock** and **Promote/Demote Admin** controls (protected against self-lock, self-demotion, and locking/demoting the last admin)

### Member Portal
- Search and filter the book catalog by title, author, ISBN, or category with real-time availability badges
- One-click **Request This Book** from book details, or **Join Waitlist** (`BookReservation`) when all copies are checked out
- View **My Borrows** with due dates, overdue indicators, **Renew** eligible active loans, and **Cancel Request** for pending requests
- View **My Reservations** (`Reservations/MyReservations`) with queue status, hold expiration dates, and cancellation
- View **My Fines** with unpaid balance and payment history
- Edit profile (username, email, address, live-previewed profile image) and **Change Password**

### Borrow Workflow
1. Member requests an available book → status: `Pending`
2. Admin reviews and approves → `AvailableCopies` decremented, `DueDate` calculated, status: `Borrowed` (or `Rejected`)
3. Member returns the book → `AvailableCopies` restored; if returned on time → status: `Returned`
4. If returned after `DueDate` → status: `Overdue` (`Returned Late`) and an unpaid `Fine` (`$1.00/day` configurable) is created atomically in the same transaction

### Security & Reliability
- **HTTP Security Headers & Strict CSP**: `SecurityHeadersMiddleware` sets `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, and `Content-Security-Policy` (`script-src 'self'`, no inline scripts; confirmations, toasts, theme toggle, previews, and cascading dropdowns handled in `wwwroot/js/site.js` & `wwwroot/js/theme-init.js`), with Kestrel's `Server` header disabled
- **Path-Traversal Protected File Storage**: `LocalFileStorageService` validates single-segment paths and enforces canonical `Path.GetFullPath` containment under `wwwroot/images` alongside extension, size (2 MB), and magic-byte signature validation
- **Optimistic Concurrency & Background Monitoring**: `[Timestamp] byte[] RowVersion` tokens protect `Book`, `BorrowRecord`, and `BookReservation` against concurrent overwrites (`DbUpdateConcurrencyException`), while `OverdueNotificationBackgroundService` periodically flags overdue/due-soon loans and expires stale reservation holds
- **Custom Status Code Pages**: Branded status-code views via `UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}")` for body-less 4xx/5xx responses (e.g., `404 Not Found`)
- **UTC Time Standard**: All database timestamps are stored in UTC (`DateTime.UtcNow` / SQL `GETUTCDATE()`) and converted to local display time via `DateTimeExtensions`
- **Patched Dependencies**: EF Core and ASP.NET Core Identity packages pinned to `10.0.16` with 0 known NuGet vulnerabilities

### UI & UX
- **Local Bootstrap Icons & Theme System**: Locally bundled Bootstrap Icons (`wwwroot/lib/bootstrap-icons/`) with zero CDN dependencies, persistent Light/Dark mode (`[data-bs-theme]` + CSS variables + navbar toggle), active nav-link highlighting, and a sticky desktop / off-canvas mobile admin sidebar
- **Modals, Toasts & Dynamic Forms**: Accessible Bootstrap confirmation modal (`_ConfirmModal.cshtml`), auto-dismissing Bootstrap toasts (`_ToastNotifications.cshtml`), live client-side image previews, and cascading Member → Borrow Record loading on fine creation

## Architecture & Design Patterns

- **SOLID Principles**: Thin service-only controllers (`IUnitOfWork` and EF entities never reach controllers or views), dedicated service interfaces (`IBookService`, `IAuthorService`, `ICategoryService`, `IBorrowService`, `IFineService`, `IMemberService`, `IReservationService`, `IDashboardService`, `INotificationService`, `IFileStorageService`), LSP-compliant ViewModel inheritance, segregated repository interfaces (`IRepository<T>` + specialized interfaces), and constructor Dependency Inversion
- **Repository & Unit of Work Patterns**: Async EF Core repositories (`AsNoTracking()` on read queries) coordinated via `IUnitOfWork` for atomic multi-table saves
- **Service Layer & Result Pattern**: All domain services encapsulate validation/domain rules and return `ServiceResult` / `ServiceResult<T>` with field-level `FieldName` support
- **Options Pattern**: Configurable `LibrarySettings` (`LoanPeriodDays`, `DailyFineRate`, `MaxActiveBorrowsPerMember`, `BlockBorrowIfUnpaidFines`, `MaxRenewalsPerBorrow`, `ReservationHoldHours`, `EnableOverdueBackgroundJob`, `OverdueCheckIntervalMinutes`, `DueSoonReminderHours`) in `appsettings.json`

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

All EF Core migrations (including `AddInventoryDueDateAndFineDetails`, `UseUtcDefaultForFineCreatedDate`, and `AddConcurrencySoftDeleteReservationsAndAudit`) are already included in `Migrations/`:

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

### 5. Run Automated Tests

The solution includes an xUnit unit and `WebApplicationFactory<Program>` integration test suite in `LibraryManagementSystem.Tests/` (78 tests covering domain rules, concurrency, renewals/reservations, file signature & path-traversal security, UTC conversions, HTTP security headers, 404/403/RBAC authorization, cascading fines endpoint, and `AuthPolicy` rate limiting):

```bash
dotnet test "Library Management System.slnx"
```

## Project Structure

```
Library Management System/
├── Attributes/              # AllowedFileExtensionsAttribute (extension, size & magic-byte validation)
├── Controllers/             # Thin service-only MVC controllers (Account, Authors, Books, Borrow, Categories, Fines, Home, Member, Members, Reservations)
├── Data/                    # DbSeeder (role & admin seeding)
├── Helpers/                 # DateTimeExtensions for UTC storage and local display conversion
├── Interfaces/              # Repository, IUnitOfWork, and domain/notification/storage service interfaces
├── Middleware/              # SecurityHeadersMiddleware (CSP, X-Frame-Options, nosniff, Referrer & Permissions policies)
├── Migrations/              # EF Core migrations
├── Models/                  # LibraryDbContext, Book, Author, Category, BorrowRecord, BorrowStatus, BookReservation, ReservationStatus, Fine, LibraryMember
├── Options/                 # LibrarySettings (Options pattern)
├── Repositories/            # Generic Repository<T>, specialized repositories, UnitOfWork
├── Services/                # Book, Author, Category, Borrow, Fine, Member, Reservation, Dashboard, Notification, FileStorage & Overdue Background Services
├── ViewModels/              # Strict DTO ViewModels (no EF entities exposed to views)
├── Views/                   # Razor views (Account, Authors, Books, Borrow, Categories, Fines, Home, Member, Members, Reservations, Shared)
├── wwwroot/                 # Static assets (js/site.js, js/theme-init.js, css/site.css, local Bootstrap 5 & Bootstrap Icons)
├── appsettings.json
├── appsettings.Development.json
├── Program.cs
└── LibraryManagementSystem.csproj

LibraryManagementSystem.Tests/
├── Integration/             # CustomWebApplicationFactory, LibraryWebIntegrationTests, RateLimitingIntegrationTests
├── Unit/                    # BorrowServiceTests, ReservationServiceTests, DomainServicesTests, FileSecurityTests, DateTimeExtensionsTests
└── LibraryManagementSystem.Tests.csproj
```
