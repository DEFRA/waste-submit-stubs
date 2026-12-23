using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WasteSubmitStubs.Test.WasteOrganisations;

public class OrganisationByReferenceNumberTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Route = "/waste-organisations/organisations/";
    private const string Datasets = "/admin/datasets/waste-organisations/organisations";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task<JsonElement> GetJson(string path) =>
        JsonSerializer.Deserialize<JsonElement>(await factory.CreateClient().GetStringAsync(path, Token));

    [Theory]
    [InlineData("165282", "e2316c5e-d434-41da-8274-494dc0762d20")]
    [InlineData("147521", "b4f986e7-1bd1-4d3f-a6c5-fc5b3e3877ae")]
    [InlineData("346546", "e1d50b0b-d03c-488e-9ace-2181c974c6e2")]
    public async Task DirectProducer_HasNoSchemesAndHasNotJoinedOne(string referenceNumber, string organisationId)
    {
        var organisation = await GetJson(Route + referenceNumber);

        Assert.Equal(organisationId, organisation.GetProperty("organisationId").GetString());
        Assert.Equal(referenceNumber, organisation.GetProperty("referenceNumber").GetString());
        Assert.Equal("England", organisation.GetProperty("nation").GetString());
        Assert.False(string.IsNullOrEmpty(organisation.GetProperty("name").GetString()));
        Assert.False(organisation.GetProperty("operatesComplianceSchemes").GetBoolean());
        Assert.Empty(organisation.GetProperty("complianceSchemes").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, organisation.GetProperty("memberOfComplianceScheme").ValueKind);
    }

    [Fact]
    public async Task Operator_ListsItsSchemesInMoreThanOneNation()
    {
        const string expected = """
            {
              "organisationId": "0bb650b9-125e-4d64-b1d0-06b9e167b2d4",
              "name": "Northbridge Compliance Solutions Ltd",
              "referenceNumber": "110000",
              "nation": "England",
              "operatesComplianceSchemes": true,
              "complianceSchemes": [
                {
                  "complianceSchemeId": "cac58048-62a1-4419-9bee-4b386454d776",
                  "name": "Northbridge Compliance Solutions Ltd",
                  "nation": "England"
                },
                {
                  "complianceSchemeId": "c63457bc-5704-41b6-b804-bda273b96079",
                  "name": "Synthetic Scheme Scotland",
                  "nation": "Scotland"
                }
              ],
              "memberOfComplianceScheme": null
            }
            """;

        var organisation = await GetJson(Route + "110000");

        Assert.True(JsonElement.DeepEquals(JsonSerializer.Deserialize<JsonElement>(expected), organisation), organisation.GetRawText());
    }

    [Theory]
    [InlineData("110002", "110000")]
    [InlineData("149992", "149991")]
    [InlineData("317349", "317348")]
    public async Task SchemeMember_ReturnsItsSchemeAndTheSchemesOperator(string memberNumber, string operatorNumber)
    {
        var member = await GetJson(Route + memberNumber);
        var schemeOperator = await GetJson(Route + operatorNumber);
        var scheme = schemeOperator.GetProperty("complianceSchemes")[0];

        var joined = member.GetProperty("memberOfComplianceScheme");

        Assert.False(member.GetProperty("operatesComplianceSchemes").GetBoolean());
        Assert.Empty(member.GetProperty("complianceSchemes").EnumerateArray());
        Assert.Equal(scheme.GetProperty("complianceSchemeId").GetGuid(), joined.GetProperty("complianceSchemeId").GetGuid());
        Assert.Equal(scheme.GetProperty("name").GetString(), joined.GetProperty("name").GetString());
        Assert.Equal(schemeOperator.GetProperty("organisationId").GetGuid(), joined.GetProperty("operatorOrganisationId").GetGuid());
        Assert.Equal(schemeOperator.GetProperty("name").GetString(), joined.GetProperty("operatorName").GetString());
    }

    [Theory]
    [InlineData("165282")]
    [InlineData("110000")]
    [InlineData("110002")]
    public async Task TestUsers_AreNotReturned(string referenceNumber)
    {
        var body = await factory.CreateClient().GetStringAsync(Route + referenceNumber, Token);

        Assert.DoesNotContain("@", body);
        Assert.DoesNotContain("testUsers", body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("999999")]
    [InlineData("10000")]
    [InlineData("not-a-number")]
    [InlineData("0165282")]
    [InlineData("1652820")]
    [InlineData("%20165282")]
    [InlineData("165282%20")]
    [InlineData("165282%2F")]
    [InlineData("%D9%A1%D9%A6%D9%A5%D9%A2%D9%A8%D9%A2")]
    [InlineData("..%2Forganisations.json")]
    [InlineData("test+directproducer@ee.com")]
    [InlineData("110001")]
    [InlineData("a560a736-c00b-4755-8513-68a9e75cc4d9")]
    public async Task AnyOtherReferenceNumber_Returns404(string referenceNumber)
    {
        using var response = await factory.CreateClient().GetAsync(Route + referenceNumber, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/waste-organisations/organisations")]
    [InlineData("POST", "/waste-organisations/organisations/165282")]
    [InlineData("PUT", "/waste-organisations/organisations/165282")]
    [InlineData("DELETE", "/waste-organisations/organisations/165282")]
    [InlineData("GET", "/waste-organisations")]
    [InlineData("GET", "/waste-organisations/organisations/165282/subsidiaries")]
    public async Task AnythingElse_Returns501(string method, string path)
    {
        using var response = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Token);

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Fact]
    public async Task EveryOrganisationInTheFile_IsReturnedAsJsonInCamelCase()
    {
        string[] fields = ["organisationId", "name", "referenceNumber", "nation", "operatesComplianceSchemes", "complianceSchemes",
            "memberOfComplianceScheme"];
        var organisations = (await GetJson(Datasets)).GetProperty("organisations");

        foreach (var number in organisations.EnumerateArray().Select(o => o.GetProperty("referenceNumber").GetString()))
        {
            using var response = await factory.CreateClient().GetAsync(Route + number, Token);
            var body = JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync(Token));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(fields, body.EnumerateObject().Select(field => field.Name));
        }
    }

    [Fact]
    public async Task Datasets_ListsTheTestOrganisationsAndTheirUsers()
    {
        var organisations = (await GetJson(Datasets)).GetProperty("organisations").EnumerateArray().ToList();

        Assert.Equal(["165282", "110000", "110002", "147521", "149991", "149992", "346546", "317348", "317349"],
            organisations.Select(o => o.GetProperty("referenceNumber").GetString()!));
        Assert.Equal("test+directproducer@ee.com", organisations[0].GetProperty("testUsers")[0].GetProperty("email").GetString());
        Assert.Empty(organisations[3].GetProperty("testUsers").EnumerateArray());
    }

    [Fact]
    public async Task Info_ReportsTheRouteAndHowManyOrganisations()
    {
        var stub = (await GetJson("/admin/info")).GetProperty("stubs").GetProperty("waste-organisations");

        Assert.Equal("/organisations/{referenceNumber}", stub.GetProperty("routes")[0].GetString());
        Assert.Equal(9, stub.GetProperty("organisations").GetInt32());
    }
}
