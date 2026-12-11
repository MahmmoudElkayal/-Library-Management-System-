using System.Net;
using Xunit;

namespace LibraryManagementSystem.Tests.Integration;

public class RateLimitingIntegrationTests
{
    [Fact]
    public async Task AccountLogin_ExceedingTenRequestsPerMinute_Returns429WithRetryAfterHeader()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var client = factory.CreateNoRedirectClient();

        var token = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(client, "/Account/Login");

        HttpResponseMessage? lastResponse = null;
        for (int i = 0; i < 11; i++)
        {
            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Identifier"] = "nonexistent-user",
                ["Password"] = "WrongPassword@123!",
                ["RememberMe"] = "false"
            });

            lastResponse = await client.PostAsync("/Account/Login", form);

            if (i < 10)
            {
                Assert.NotEqual(HttpStatusCode.TooManyRequests, lastResponse.StatusCode);
            }
        }

        Assert.NotNull(lastResponse);
        Assert.Equal(HttpStatusCode.TooManyRequests, lastResponse!.StatusCode);
        Assert.True(lastResponse.Headers.TryGetValues("Retry-After", out var retryAfterValues));
        Assert.True(int.TryParse(retryAfterValues.FirstOrDefault(), out int retryAfterSeconds) && retryAfterSeconds > 0);
    }
}
