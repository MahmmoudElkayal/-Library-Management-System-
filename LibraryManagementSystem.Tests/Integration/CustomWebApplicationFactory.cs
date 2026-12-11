using System.Net;
using System.Text.RegularExpressions;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LibraryManagementSystem.Tests.Integration;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string DefaultAdminUserName = "admin";
    public const string DefaultAdminPassword = "TestAdmin@123!";

    private readonly string _dbName = $"LibraryTestDb_{Guid.NewGuid():N}";
    private readonly SemaphoreSlim _authLock = new(1, 1);
    private readonly Dictionary<string, HttpClient> _cachedClients = new(StringComparer.OrdinalIgnoreCase);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AdminPassword"] = DefaultAdminPassword,
                ["LibrarySettings:EnableOverdueBackgroundJob"] = "false"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<LibraryDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<LibraryDbContext>>();

            services.AddDbContext<LibraryDbContext>(options =>
                options.UseInMemoryDatabase(_dbName));
        });
    }

    public HttpClient CreateNoRedirectClient() =>
        CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    public async Task EnsureDatabaseCreatedAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        await db.Database.EnsureCreatedAsync();

        if (!await db.Authors.AnyAsync())
        {
            db.Authors.Add(new Author { Id = 1, Name = "Stephen Hawking", Bio = "Physicist" });
        }

        if (!await db.Categories.AnyAsync())
        {
            db.Categories.Add(new Category { Id = 1, Name = "Science", Description = "Science books" });
        }

        await db.SaveChangesAsync();
    }

    public async Task<LibraryMember> SeedMemberAsync(string userName, string email, string password, string role = "Member")
    {
        await EnsureDatabaseCreatedAsync();

        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<LibraryMember>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }

        var existing = await userManager.FindByNameAsync(userName);
        if (existing != null)
        {
            return existing;
        }

        var user = new LibraryMember
        {
            UserName = userName,
            Email = email,
            EmailConfirmed = true
        };

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to seed user {userName}: {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
        }

        var roleResult = await userManager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to assign role {role} to {userName}: {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
        }

        return user;
    }

    public async Task<Book> SeedBookAsync(string title, int totalCopies, int availableCopies)
    {
        await EnsureDatabaseCreatedAsync();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

        var authorId = await db.Authors.Select(a => a.Id).FirstAsync();
        var categoryId = await db.Categories.Select(c => c.Id).FirstAsync();

        var book = new Book
        {
            Title = title,
            ISBN = "978-0-123456-47-2",
            PublishedYear = 2024,
            TotalCopies = totalCopies,
            AvailableCopies = availableCopies,
            AuthorId = authorId,
            CategoryId = categoryId,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.Books.Add(book);
        await db.SaveChangesAsync();
        return book;
    }

    public async Task<BorrowRecord> SeedBorrowRecordAsync(int bookId, string memberId, BorrowStatus status = BorrowStatus.Borrowed)
    {
        await EnsureDatabaseCreatedAsync();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

        var record = new BorrowRecord
        {
            BookId = bookId,
            MemberId = memberId,
            RequestedDate = DateTime.UtcNow.AddDays(-2),
            BorrowDate = status == BorrowStatus.Pending ? null : DateTime.UtcNow.AddDays(-1),
            DueDate = status == BorrowStatus.Pending ? null : DateTime.UtcNow.AddDays(13),
            Status = status
        };

        db.BorrowRecords.Add(record);
        await db.SaveChangesAsync();
        return record;
    }

    public async Task<Book?> GetBookAsync(int bookId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        return await db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bookId);
    }

    public static async Task<string> ExtractAntiforgeryTokenAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        var match = Regex.Match(
            html,
            @"<input[^>]*name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
            RegexOptions.IgnoreCase);

        if (!match.Success)
        {
            match = Regex.Match(
                html,
                @"<input[^>]*value=""([^""]+)""[^>]*name=""__RequestVerificationToken""",
                RegexOptions.IgnoreCase);
        }

        if (!match.Success)
        {
            throw new InvalidOperationException($"Antiforgery token not found in response from {url}.");
        }

        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    public async Task<HttpClient> GetOrCreateAuthenticatedClientAsync(string identifier, string password)
    {
        await _authLock.WaitAsync();
        try
        {
            if (_cachedClients.TryGetValue(identifier, out var existing))
            {
                return existing;
            }

            var client = await CreateAuthenticatedClientAsync(identifier, password);
            _cachedClients[identifier] = client;
            return client;
        }
        finally
        {
            _authLock.Release();
        }
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string identifier, string password)
    {
        var client = CreateNoRedirectClient();
        var token = await ExtractAntiforgeryTokenAsync(client, "/Account/Login");

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Identifier"] = identifier,
            ["Password"] = password,
            ["RememberMe"] = "false"
        });

        var loginResponse = await client.PostAsync("/Account/Login", form);
        if (loginResponse.StatusCode != HttpStatusCode.Redirect)
        {
            var body = await loginResponse.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Sign-in failed for '{identifier}' with status {loginResponse.StatusCode}. Body snippet: {body[..Math.Min(body.Length, 300)]}");
        }

        return client;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var client in _cachedClients.Values)
            {
                client.Dispose();
            }
            _cachedClients.Clear();
            _authLock.Dispose();
        }

        base.Dispose(disposing);
    }
}
