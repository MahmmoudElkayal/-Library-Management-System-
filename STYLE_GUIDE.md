# Library Management System — Style Guide

This document captures the exact coding conventions, architecture, and security standards used throughout this project. It is synced with the current codebase and must be treated as the reference for all new work.

---

## Project Structure

```
LibraryManagementSystem/
  Attributes/            # Custom validation attributes (AllowedFileExtensions)
  Controllers/           # Thin HTTP layer that calls services only
  Data/                  # DbSeeder (roles + admin bootstrap)
  Helpers/               # DateTimeExtensions (UTC <-> local display)
  Interfaces/            # Repositories, UnitOfWork, Services, file storage
  Middleware/            # SecurityHeadersMiddleware
  Migrations/            # EF Core migrations
  Models/                # Entities + LibraryDbContext
  Options/               # Strongly-typed settings (LibrarySettings)
  Repositories/          # Repository<T>, entity repositories, UnitOfWork
  Services/              # Business logic, ServiceResult, LocalFileStorageService
  ViewModels/            # Strict DTOs for views (never entities)
  Views/
    Account/  Authors/  Books/  Borrow/  Categories/  Fines/  Home/  Member/  Members/  Reservations/  Shared/
  wwwroot/
    images/
      books/
      members/
    css/
    js/
      site.js            # CSP-safe modals, toasts, theme toggle, previews & cascading selects
      theme-init.js      # Pre-render light/dark theme initializer
    lib/                 # Local Bootstrap 5, Bootstrap Icons, jQuery, validation (no CDN)
  Program.cs

LibraryManagementSystem.Tests/
  Integration/           # CustomWebApplicationFactory + end-to-end HTTP integration tests
  Unit/                  # xUnit + Moq service, file security & date helper unit tests
```

---

## Naming Conventions

| Element | Convention | Example |
|---------|-----------|---------|
| Controllers | `{Entity}Controller` | `BooksController`, `BorrowController` |
| Actions (GET) | `Index`, `Details`, `Create`, `Edit` | `public async Task<IActionResult> Index(...)` |
| Actions (POST) | Same name as GET | `Create(VM)`, `Edit(VM)`, `Delete(id)` |
| Models | Singular PascalCase | `Book`, `BorrowRecord`, `LibraryMember` |
| ViewModels | Descriptive + `ViewModel` | `BookAddViewModel`, `BorrowFilterViewModel` |
| Repositories | `{Entity}Repository` | `BookRepository` |
| Repository interfaces | `I{Entity}Repository` | `IBookRepository` |
| Services | `{Area}Service` + `I{Area}Service` | `BorrowService`, `IFineService` |
| PK fields | `Id` | `public int Id { get; set; }` |
| FK fields | `{Entity}Id` | `public int AuthorId { get; set; }` |
| Nav properties | Nullable with `?` | `public Author? Author { get; set; }` |
| Private fields | camelCase (no underscore) | `private readonly IUnitOfWork unitOfWork;` |
| Connection string | `"cs"` | `"cs": "Data Source=.;..."` |

---

## Layer Boundaries (strict)

```
Controller  ->  Service  ->  UnitOfWork / Repository  ->  EF Core
     \                           /
      \---- ViewModels (DTO) ----/
```

1. **Controllers never touch `IUnitOfWork`, repositories, or Identity stores** for domain reads/writes. They inject only service interfaces (`IBookService`, `IAuthorService`, `ICategoryService`, `IBorrowService`, `IFineService`, `IMemberService`, `IReservationService`, `IDashboardService`, `IFileStorageService` for account operations).
2. **Services own business rules, repository access, and `SaveChangesAsync()`** through `IUnitOfWork`.
3. **Views bind strictly to DTO ViewModels** — never to entities (`Book`, `Author`, `Category`, `BorrowRecord`, `Fine`) and never to `IEnumerable<Entity>`.
4. `UserManager` is used inside services (or `AccountController`, which is the identity boundary) — not for domain data in admin controllers.

Verification rules:

```powershell
# Must return 0
Select-String -Path "Controllers\*.cs" -Pattern "IUnitOfWork"
# Must return 0
Get-ChildItem -Recurse -Filter *.cshtml Views |
  Select-String -Pattern '@model Book\b|@model Author\b|@model Category\b|IEnumerable<BorrowRecord>|IEnumerable<Author>|IEnumerable<Category>'
```

---

## Repository Pattern (async)

### Generic Interface (`IRepository<T>`)
```csharp
public interface IRepository<T> where T : class
{
    Task<List<T>> GetAllAsync();
    Task<T?> GetByIdAsync(int id);
    Task AddAsync(T entity);
    void Update(T entity);
    void Remove(T entity);
}
```

- **All async** (`GetAllAsync`, `GetByIdAsync`, `AddAsync`); `Update`/`Remove` are synchronous.
- `GetByIdAsync` returns `T?` (nullable).
- `GetAllAsync()` uses `AsNoTracking()` by default.
- Read/query methods that return more than one row use `AsNoTracking()` + `Include(...)`.
- `GetByIdAsync` uses `FindAsync` (tracked) so services can mutate and save.
- `Update` / `Remove` operate on tracked entities.
- Paging is centralized in `Repository<T>.ToPagedResultAsync(...)`, which clamps the page and returns `PagedResult<T>`.
- No `Save()` / `SaveChanges()` in repositories.

### Update Pattern
Fetch tracked entity, copy properties, then `Update()` + `UnitOfWork.SaveChangesAsync()`:
```csharp
var book = await unitOfWork.Books.GetByIdAsync(vm.Id);
if (book == null) return ServiceResult.NotFound("Book not found.");

book.Title = vm.Title;
unitOfWork.Books.Update(book);
await unitOfWork.SaveChangesAsync();
```

### Entity-Specific Interfaces
Add eager-loading and aggregate methods with clear names:
```csharp
public interface IBookRepository : IRepository<Book>
{
    Task<List<Book>> GetAllWithDetailsAsync();
    Task<Book?> GetByIdWithDetailsAsync(int id);
    Task<bool> HasBooksByAuthorAsync(int authorId);
    Task<bool> HasBooksInCategoryAsync(int categoryId);
    Task<PagedResult<Book>> SearchPagedAsync(string? search, int? categoryId, int? authorId, bool availableOnly, int page, int pageSize, bool includeArchived = false);
    Task<List<Book>> GetAvailableBooksAsync();
    Task<(int TotalBooks, int AvailableBooks, int TotalCopies)> GetInventoryStatsAsync();
    void SetOriginalRowVersion(Book book, byte[] rowVersion);
}
```

### Unit of Work
```csharp
public interface IUnitOfWork
{
    IBookRepository Books { get; }
    IAuthorRepository Authors { get; }
    ICategoryRepository Categories { get; }
    IBorrowRepository Borrows { get; }
    IFineRepository Fines { get; }
    IReservationRepository Reservations { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
```
- `UnitOfWork` receives the `DbContext` and every repository through DI.
- Exactly one `SaveChangesAsync()` call per logical operation (after all mutations).
- Registered as `Scoped`; repositories are `Scoped` as well.

---

## Service Layer

### ServiceResult / ServiceResult<T>

Services return `ServiceResult` (commands), `ServiceResult<T>` (conditional form reads like `GetApproveFormAsync`), or DTOs / nullable DTOs directly for simple queries. Controllers never throw business-flow exceptions.

```csharp
public class ServiceResult
{
    public bool Succeeded { get; protected set; }
    public bool IsNotFound { get; protected set; }
    public bool IsWarning { get; protected set; }
    public string? Message { get; protected set; }
    public string? FieldName { get; protected set; }

    public static ServiceResult Ok(string? message = null);
    public static ServiceResult OkWithWarning(string message);
    public static ServiceResult Fail(string message, string? fieldName = null);
    public static ServiceResult NotFound(string message = "Record not found.");
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; private set; }

    public static ServiceResult<T> Ok(T data, string? message = null);
    public static new ServiceResult<T> Fail(string message, string? fieldName = null);
    public static new ServiceResult<T> NotFound(string message = "Record not found.");
}
```

### Service Conventions

- Interface lives in `Interfaces/`, implementation in `Services/`.
- Constructor injection with camelCase fields.
- Read/form methods return a populated DTO (`GetXFormAsync`, `GetXPageAsync`, `PopulateXAsync`).
- Mutating methods validate first and return `Fail(message, nameof(vm.Field))` when the error maps to a specific input; controllers translate `FieldName` into `ModelState.AddModelError`.
- Mutating service methods catch unexpected exceptions where appropriate, log them with `ILogger<T>`, and return a safe `Fail(...)` message.
- Dropdown data uses DTOs:
  - `LookupItemViewModel { int Id, string Name }` for books/authors/categories.
  - `StringLookupItemViewModel { string Id, string Name }` for Identity users:
    ```csharp
    await userManager.Users
        .AsNoTracking()
        .OrderBy(u => u.UserName)
        .Select(u => new StringLookupItemViewModel { Id = u.Id, Name = u.UserName ?? u.Email ?? u.Id })
        .ToListAsync();
    ```

### Mapping Entities -> List DTOs

Mapping is manual (no AutoMapper). Both `BorrowService` and `MemberService` expose a private `MapBorrowListItem`, and `FineService`/`MemberService` a private `MapFineListItem`:

```csharp
private static BorrowListItemViewModel MapBorrowListItem(BorrowRecord br) => new()
{
    Id = br.Id,
    BookId = br.BookId,
    BookTitle = br.Book?.Title ?? string.Empty,
    MemberId = br.MemberId,
    MemberName = br.Member?.UserName ?? string.Empty,
    RequestedDate = br.RequestedDate,
    BorrowDate = br.BorrowDate,
    DueDate = br.DueDate,
    ReturnDate = br.ReturnDate,
    Status = br.Status
};
```

Repository page results are mapped into a fresh `PagedResult<DTO>` preserving `Page`, `PageSize`, and `TotalCount`.

---

## DbContext

- Inherits `IdentityDbContext<LibraryMember>`.
- Single constructor: `public LibraryDbContext(DbContextOptions<LibraryDbContext> options) : base(options) { }`.
- `OnModelCreating`:
  - `base.OnModelCreating(modelBuilder)` first.
  - `OnDelete(DeleteBehavior.NoAction)` for all FK relationships.
  - `decimal(18,2)` for money (`Fine.Amount`).
  - `IsRowVersion()` optimistic concurrency tokens on `Book`, `BorrowRecord`, and `BookReservation`.
  - Default values: `Book.TotalCopies`/`AvailableCopies` (`1`), `Book.IsArchived` (`false`), `BorrowRecord.RenewalCount` (`0`), and `HasDefaultValueSql("GETUTCDATE()")` for `Book.CreatedAtUtc`, `Fine.CreatedDate`, and `BookReservation.ReservedAtUtc`.
  - Indexes on `Book.ISBN`, `Book.IsArchived`, `BorrowRecord.Status`, `BorrowRecord.DueDate`, `Fine.IsPaid`, `BookReservation.Status`, and `(BookReservation.BookId, BookReservation.Status)`.
  - `HasData()` for seed `Category` and `Author` rows.
- Connection string name: `"cs"`; `EnableRetryOnFailure()` is enabled.

---

## Controllers

### DI Pattern (service-only)
```csharp
private readonly IBorrowService borrowService;
public BorrowController(IBorrowService borrowService) { this.borrowService = borrowService; }
```

### Current user
```csharp
using System.Security.Claims;

var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
```
Do not inject `UserManager<LibraryMember>` in admin controllers purely to read the user id.

### GET read/form
```csharp
public async Task<IActionResult> Index(string? search, BorrowStatus? status, bool overdueOnly = false, int page = 1)
{
    var vm = await borrowService.GetBorrowsPageAsync(search, status, overdueOnly, page, 10);
    return View("Index", vm);
}
```

### POST with ServiceResult
```csharp
[HttpPost]
[ValidateAntiForgeryToken]
public async Task<IActionResult> Create(FineAddViewModel vm)
{
    if (ModelState.IsValid)
    {
        var result = await fineService.CreateFineAsync(vm);
        if (result.Succeeded)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError(result.FieldName ?? "", result.Message ?? "Unable to create fine.");
    }

    await fineService.PopulateCreateFormAsync(vm);
    return View("Create", vm);
}
```

### `ServiceResult<T>` GET form
```csharp
var result = await borrowService.GetApproveFormAsync(id);
if (result.IsNotFound) return NotFound();
if (!result.Succeeded)
{
    TempData["Error"] = result.Message;
    return RedirectToAction(nameof(PendingRequests));
}
return View("Approve", result.Data);
```

### Auth
- `[Authorize(Roles = "Admin")]` for admin actions/controllers.
- `[Authorize(Roles = "Member")]` for member-only actions.
- `[Authorize]` at controller level for authenticated-only controllers.
- `[ValidateAntiForgeryToken]` on every POST.
- `[EnableRateLimiting("AuthPolicy")]` on Login/Register POST actions.

### View Naming
- Always explicit: `return View("Index", model)` (not just `View(model)`).
- `TempData["Success"]`, `TempData["Warning"]`, `TempData["Error"]` are rendered by the layouts.

---

## ViewModels

- Strict DTOs only — no entity properties, no navigation properties.
- **Validation attributes on ViewModels only** (not on entities).
- `IFormFile?` for uploads.
- `List<LookupItemViewModel>` / `List<StringLookupItemViewModel>` for dropdown data.
- `[Range(1, int.MaxValue, ErrorMessage = "Please select a...")]` for dropdown/sum selections.
- Edit ViewModels include `int Id` and `string? CurrentImage`/`CurrentCoverImage`.
- Paged collections use `PagedResult<T>` (`Items`, `Page`, `PageSize`, `TotalCount`, `TotalPages`, `HasPrevious`, `HasNext`).
- List/detail DTOs flatten related data: `BookTitle`, `MemberName`, `BookTitle` on fines, `RequestedDateDisplay`.

Example:
```csharp
public class BorrowListItemViewModel
{
    public int Id { get; set; }
    public int BookId { get; set; }
    public string BookTitle { get; set; } = string.Empty;
    public string MemberId { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public DateTime RequestedDate { get; set; }
    public DateTime? BorrowDate { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? ReturnDate { get; set; }
    public BorrowStatus Status { get; set; }
}
```

---

## Views

### Local Bootstrap 5, Icons & Theme (no CDN)
```cshtml
<script src="~/js/theme-init.js" asp-append-version="true"></script>
<link rel="stylesheet" href="~/lib/bootstrap/dist/css/bootstrap.min.css" />
<link rel="stylesheet" href="~/lib/bootstrap-icons/font/bootstrap-icons.min.css" />
<script src="~/lib/bootstrap/dist/js/bootstrap.bundle.min.js"></script>
<script src="~/js/site.js" asp-append-version="true"></script>
```
CSP forbids inline/external scripts, so all JS is local and in `wwwroot/js/`. Layouts use Bootstrap Icons (`bi bi-*` — no raw Unicode emojis) and `[data-bs-theme]` light/dark variables.

### _ViewImports.cshtml
```cshtml
@using LibraryManagementSystem
@using LibraryManagementSystem.Helpers
@using LibraryManagementSystem.Models
@using LibraryManagementSystem.ViewModels
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
```

### Tag Helpers (preferred)
- `asp-for`, `asp-validation-for`, `asp-validation-summary`
- `asp-controller`, `asp-action`, `asp-route-id`
- `asp-items="@(new SelectList(Model.Books, "Id", "Name"))"` — display field is always `"Name"` for lookup DTOs.

### Safe confirmations
Never use `onclick="return confirm(...)"` (blocked by CSP). Mark forms instead:
```cshtml
<form method="post" asp-action="Delete" asp-route-id="@item.Id" data-confirm="Delete this record?">
```
`wwwroot/js/site.js` intercepts `form[data-confirm]` submissions and displays the Bootstrap confirmation modal (`_ConfirmModal.cshtml`), submitting via `requestSubmit()` upon confirmation (falling back to `window.confirm` only if modal markup is unavailable).

### CSS Classes
- Form groups: `mb-3`
- Inputs / selects: `form-control`, `form-select`
- Labels: `form-label`
- Validation: `text-danger`
- Buttons: `btn btn-success` (Create), `btn btn-primary` (Save/Edit/Detail), `btn btn-warning` (Edit link), `btn btn-danger` (Delete), `btn btn-secondary` (Back/Cancel)
- Tables: `table table-bordered table-hover`, `thead class="table-dark"`
- Cards for dashboards and summaries

### Partial Views
- `_BookForm.cshtml`, `_AuthorForm.cshtml`, `_CategoryForm.cshtml`
- `_AdminSidebarNav.cshtml` (shared between desktop sticky sidebar and mobile off-canvas drawer)
- `_ConfirmModal.cshtml` and `_ToastNotifications.cshtml`
- `_Pagination.cshtml` (fed a `PaginationViewModel`)
- Shared via `<partial name="_XxxForm" model="Model" />`

### Validation Scripts
```cshtml
@section Scripts { @{await Html.RenderPartialAsync("_ValidationScriptsPartial");} }
```

---

## Identity and Security

### Password policy (strict)
- Requires digit, uppercase, lowercase, and non-alphanumeric.
- `RequiredLength = 8`, `RequiredUniqueChars = 2`.
- `options.User.RequireUniqueEmail = true`.
- Lockout: 5 failed attempts, 15-minute lockout, enabled for new users.
- Login accepts username or email; `PasswordSignInAsync(..., lockoutOnFailure: true)`.
- Auth cookie name is `__LibraryAuth`; `HttpOnly`, `SameSite=Lax`, secure-by-default outside Development, 30-minute sliding expiration.
- Antiforgery cookie uses the same `HttpOnly`/`SameSite`/secure policy.

### Admin bootstrap
- `Data/DbSeeder.cs` seeds `Admin`/`Member` roles.
- The admin password is read from `AdminPassword` (User Secrets / environment variable):
  ```powershell
  dotnet user-secrets set "AdminPassword" "<StrongPassword>"
  ```
- If no admin exists and `AdminPassword` is missing, seeding logs a warning and skips — never a hard-coded default.

### Rate limiting
- Policy name: `AuthPolicy` (fixed window, 10 requests/minute per IP).
- Applied to `AccountController.Login`, `Register`, `ForgotPassword`, and `ResetPassword` POST actions.
- Rejection returns HTTP 429 with `Retry-After`.

### Security headers
`Middleware/SecurityHeadersMiddleware.cs` sets:
- `X-Content-Type-Options: nosniff`
- `X-Frame-Options: DENY`
- `Referrer-Policy: strict-origin-when-cross-origin`
- `Permissions-Policy: camera=(), microphone=(), geolocation=()`
- A restrictive `Content-Security-Policy` (`script-src 'self'`, `object-src 'none'`, `frame-ancestors 'none'`, `form-action 'self'`).

### File uploads (`LocalFileStorageService` + `AllowedFileExtensionsAttribute`)
- Allowed extensions: `.jpg`, `.jpeg`, `.png`, `.gif`.
- Max size: 2 MB.
- **Magic-byte signature validation** (`HasValidImageSignature`) before saving.
- **Path-traversal safe**: subfolder and filename must be a single valid path segment; the resolved path must stay under `wwwroot/images/<subfolder>`.
- Stored filename is `Guid.NewGuid():N` + original extension; only the filename is stored in the DB.
- `DeleteImage` rejects invalid paths and logs `IOException` / `UnauthorizedAccessException` instead of throwing.

### Pipeline (Program.cs)
```csharp
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
```
- Kestrel server header disabled.
- Non-Development environments use `UseExceptionHandler("/Home/Error")`, `UseHsts()`, and `UseHttpsRedirection()`.
- Body-less 4xx/5xx responses (such as 404) are re-executed into `Home/StatusCode` and rendered by `Views/Home/StatusCode.cshtml` preserving the status code; authorization denials route to `/Account/AccessDenied` (HTTP 403); unhandled exceptions outside Development route to `/Home/Error`.

---

## Date and Time (UTC first)

- **Persist UTC**: use `DateTime.UtcNow` in services; EF defaults use `GETUTCDATE()`.
- Never persist `DateTime.Now`.
- Inputs that come from forms (for example pickup date) are normalized with `NormalizeLocalInputToUtc()` before storage.
- Display is localized through `Helpers/DateTimeExtensions`:
  ```csharp
  dt.ToLocalDisplay();          // local DateTime
  dt.ToLocalDateString();       // short date or "-" for null
  dt.ToLocalDateTimeString();   // general date/time for display
  dt.EnsureUtc();
  dt.NormalizeLocalInputToUtc();
  ```
- Views format dates with these helpers, not `ToString()` on raw UTC values.

---

## TempData Messages

```csharp
// In controllers (mapped from ServiceResult.Message):
TempData["Success"] = "Record added successfully";
TempData["Warning"] = "Book returned late; fine created";
TempData["Error"] = "Something went wrong";
```

Layouts render them as auto-dismissing Bootstrap 5 toasts via `<partial name="_ToastNotifications" />` (initialized by `wwwroot/js/site.js`).

---

## Key Rules

1. **Async repositories** — `Task<List<T>> GetAllAsync()`, `Task<T?> GetByIdAsync(int id)`, `Task AddAsync(T)`, `void Update/Remove`.
2. **`AsNoTracking()` for reads** — all list/search/stat queries are read-only.
3. **Controllers inject services only** — zero `IUnitOfWork`, zero repositories in `Controllers/`.
4. **Views bind strictly to DTO ViewModels** — no entity models, no `IEnumerable<Entity>`.
5. **Services return `ServiceResult` / `ServiceResult<T>`** — controllers map to `ModelState`, `TempData`, `NotFound()`, or `RedirectToAction`.
6. **`FieldName` drives `ModelState.AddModelError(result.FieldName ?? "", ...)`** so validation errors attach to the right input.
7. **`Update` fetches the tracked entity then copies fields** (never `Update(VM)` directly).
8. **`Remove` operates on a tracked entity or a null-checked lookup**.
9. **One `SaveChangesAsync()` per logical operation** via `IUnitOfWork`.
10. **UTC storage, localized display** — `DateTime.UtcNow` + `DateTimeExtensions`.
11. **Local Bootstrap 5 & Icons** from `wwwroot/lib/`; no CDN, no raw emojis, and no inline script under CSP.
12. **`data-confirm`** for destructive-form confirmation (rendered with `_ConfirmModal.cshtml` via `site.js`).
13. **`[Authorize(Roles = "...")]`** for role-based access; `[ValidateAntiForgeryToken]` on POSTs.
14. **`TempData`** for post-redirect success/warning/error Bootstrap toasts (`_ToastNotifications.cshtml`).
15. **Partial views** for shared form sections, admin sidebar, modals, toasts, and pagination.
16. **`UseStatusCodePagesWithReExecute`** for friendly 403/404/500 pages.
17. **Security by default** — strong Identity policy, lockout, rate limiting, security headers, safe uploads, secrets outside source control.
18. **Automated tests** — unit tests (Moq) and `WebApplicationFactory<Program>` integration tests in `LibraryManagementSystem.Tests` (`dotnet test "Library Management System.slnx"`).
