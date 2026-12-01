using System.Net;
using System.Text;
using FluentAssertions;

namespace ECommerce.IntegrationTests.Controllers;

public class WishlistControllerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public WishlistControllerTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetByUser_ShouldReturnSuccessStatusCode()
    {
        var response = await _client.GetAsync("/api/v1/wishlist");
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: $"Response body: {body}");
    }

    [Fact]
    public async Task Add_IgnoresClientSuppliedUserId_ItemBelongsToJwtUser()
    {
        var productId = "10000000-0000-0000-0000-000000000005";
        var payload = new StringContent(
            $"{{\"productId\":\"{productId}\",\"userId\":\"someone-else\"}}",
            Encoding.UTF8,
            "application/json");

        var addResponse = await _client.PostAsync("/api/v1/wishlist", payload);
        var addBody = await addResponse.Content.ReadAsStringAsync();
        addResponse.StatusCode.Should().Be(HttpStatusCode.Created, because: $"Response body: {addBody}");
        addBody.Should().NotContain("someone-else");

        var listResponse = await _client.GetAsync("/api/v1/wishlist");
        var listBody = await listResponse.Content.ReadAsStringAsync();
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK, because: $"Response body: {listBody}");
        listBody.Should().Contain(productId, because: "the JWT user's wishlist should contain the added item");
        listBody.Should().NotContain("someone-else", because: "the owner must come from the JWT, never the request body");
    }

    [Fact]
    public async Task Remove_WithUnknownId_ShouldReturnErrorResponse()
    {
        var response = await _client.DeleteAsync("/api/v1/wishlist/00000000-0000-0000-0000-000000099999");
        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.InternalServerError);
    }
}
