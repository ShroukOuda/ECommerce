using System.Net;
using System.Text;
using FluentAssertions;

namespace ECommerce.IntegrationTests.Controllers;

public class AddressesControllerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public AddressesControllerTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetByUser_ShouldReturnSuccessStatusCode()
    {
        var response = await _client.GetAsync("/api/v1/addresses");
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: $"Response body: {body}");
    }

    [Fact]
    public async Task GetById_WithInvalidId_ShouldReturnErrorResponse()
    {
        var response = await _client.GetAsync("/api/v1/addresses/00000000-0000-0000-0000-000000099999");
        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task Add_IgnoresClientSuppliedUserId_AddressBelongsToJwtUser()
    {
        var payload = new StringContent(
            "{\"addressLine1\":\"1 Tahrir Square\",\"city\":\"Cairo\",\"state\":\"Cairo\",\"postalCode\":\"11511\",\"country\":\"Egypt\",\"isDefault\":false,\"type\":\"Shipping\",\"userId\":\"someone-else\"}",
            Encoding.UTF8,
            "application/json");

        var addResponse = await _client.PostAsync("/api/v1/addresses", payload);
        var addBody = await addResponse.Content.ReadAsStringAsync();
        addResponse.StatusCode.Should().Be(HttpStatusCode.Created, because: $"Response body: {addBody}");
        addBody.Should().NotContain("someone-else");

        var listResponse = await _client.GetAsync("/api/v1/addresses");
        var listBody = await listResponse.Content.ReadAsStringAsync();
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK, because: $"Response body: {listBody}");
        listBody.Should().Contain("1 Tahrir Square", because: "the JWT user's addresses should contain the added address");
        listBody.Should().NotContain("someone-else", because: "the owner must come from the JWT, never the request body");
    }
}
