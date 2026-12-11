using System.Net;
using System.Text.Json;
using Xunit;

namespace LibraryManagementSystem.Tests.Integration;

public class LibraryWebIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public LibraryWebIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HomeIndex_ReturnsSecurityHeaders_AndNoServerHeader()
    {
        await _factory.EnsureDatabaseCreatedAsync();
        using var client = _factory.CreateNoRedirectClient();

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.True(response.Headers.TryGetValues("Referrer-Policy", out _));
        Assert.True(response.Headers.TryGetValues("Permissions-Policy", out _));

        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("script-src 'self'", csp);
        Assert.False(response.Headers.Contains("Server"));
    }

    [Fact]
    public async Task BooksDetails_MissingId_Returns404WithCustomNotFoundPage()
    {
        await _factory.EnsureDatabaseCreatedAsync();
        using var client = _factory.CreateNoRedirectClient();

        var response = await client.GetAsync("/Books/Details/999999");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page Not Found", html);
    }

    [Theory]
    [InlineData("/Home/Dashboard")]
    [InlineData("/Members")]
    [InlineData("/Books/Create")]
    [InlineData("/Fines/GetBorrowsForMember?memberId=test")]
    public async Task AdminEndpoints_AnonymousRequests_RedirectToLogin(string url)
    {
        await _factory.EnsureDatabaseCreatedAsync();
        using var client = _factory.CreateNoRedirectClient();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/Home/Dashboard")]
    [InlineData("/Members")]
    [InlineData("/Books/Create")]
    [InlineData("/Fines/GetBorrowsForMember?memberId=test")]
    public async Task AdminEndpoints_MemberRequests_RedirectToAccessDenied_AndAccessDeniedReturns403(string url)
    {
        await _factory.SeedMemberAsync("member1", "member1@library.local", "Member@123!", "Member");
        var client = await _factory.GetOrCreateAuthenticatedClientAsync("member1", "Member@123!");

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location?.ToString() ?? string.Empty;
        Assert.Contains("/Account/AccessDenied", location, StringComparison.OrdinalIgnoreCase);

        var deniedResponse = await client.GetAsync(location);
        Assert.Equal(HttpStatusCode.Forbidden, deniedResponse.StatusCode);
    }

    [Theory]
    [InlineData("/Home/Dashboard")]
    [InlineData("/Members")]
    [InlineData("/Books/Create")]
    public async Task AdminEndpoints_AdminRequests_Return200(string url)
    {
        await _factory.EnsureDatabaseCreatedAsync();
        var client = await _factory.GetOrCreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.DefaultAdminUserName,
            CustomWebApplicationFactory.DefaultAdminPassword);

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task FinesGetBorrowsForMember_AdminRequest_ReturnsScopedBorrowJson()
    {
        var member = await _factory.SeedMemberAsync("finemember", "finemember@library.local", "Member@123!", "Member");
        var book = await _factory.SeedBookAsync("Cascading Fine Test Book", totalCopies: 2, availableCopies: 1);
        var borrow = await _factory.SeedBorrowRecordAsync(book.Id, member.Id);

        var client = await _factory.GetOrCreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.DefaultAdminUserName,
            CustomWebApplicationFactory.DefaultAdminPassword);

        var response = await client.GetAsync($"/Fines/GetBorrowsForMember?memberId={Uri.EscapeDataString(member.Id)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(payload);
        var items = doc.RootElement.EnumerateArray().ToList();
        Assert.Contains(items, item =>
            item.GetProperty("value").GetString() == borrow.Id.ToString() &&
            (item.GetProperty("text").GetString() ?? string.Empty).Contains("Cascading Fine Test Book", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BooksEdit_TotalCopiesLessThanCheckedOutCopies_FailsValidationAndLeavesDbUnchanged()
    {
        var book = await _factory.SeedBookAsync("Inventory Invariant Book", totalCopies: 4, availableCopies: 1); // 3 checked out
        var client = await _factory.GetOrCreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.DefaultAdminUserName,
            CustomWebApplicationFactory.DefaultAdminPassword);

        var token = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(client, $"/Books/Edit/{book.Id}");

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Id"] = book.Id.ToString(),
            ["Title"] = book.Title,
            ["ISBN"] = book.ISBN ?? string.Empty,
            ["PublishedYear"] = "2024",
            ["TotalCopies"] = "2", // < 3 checked out
            ["AuthorId"] = book.AuthorId.ToString(),
            ["CategoryId"] = book.CategoryId.ToString()
        });

        var postResponse = await client.PostAsync("/Books/Edit", form);
        var html = await postResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, postResponse.StatusCode);
        Assert.Contains("currently checked out", html, StringComparison.OrdinalIgnoreCase);

        var updatedBook = await _factory.GetBookAsync(book.Id);
        Assert.NotNull(updatedBook);
        Assert.Equal(4, updatedBook!.TotalCopies);
        Assert.Equal(1, updatedBook.AvailableCopies);
    }
}
