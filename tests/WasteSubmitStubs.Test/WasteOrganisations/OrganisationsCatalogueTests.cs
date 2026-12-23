using WasteSubmitStubs.Stubs.WasteOrganisations.Organisations;

namespace WasteSubmitStubs.Test.WasteOrganisations;

/// <summary>Testers edit <c>organisations.json</c>, so each mistake they could make stops the stub and says what's wrong.</summary>
public class OrganisationsCatalogueTests
{
    private const string Valid = """
        [
          {
            "testUsers": [{ "email": "operator@example.com", "userId": "00000000-0000-4000-8000-0000000000b1" }],
            "organisationId": "00000000-0000-4000-8000-000000000001",
            "name": "Operator",
            "referenceNumber": "200001",
            "nation": "Wales",
            "operatesComplianceSchemes": true,
            "complianceSchemes": [
              { "complianceSchemeId": "00000000-0000-4000-8000-0000000000a1", "name": "Scheme", "nation": "Northern Ireland" }
            ],
            "memberOfComplianceScheme": null
          },
          {
            "testUsers": [{ "email": "member@example.com", "userId": "00000000-0000-4000-8000-0000000000b2" }],
            "organisationId": "00000000-0000-4000-8000-000000000002",
            "name": "Member",
            "referenceNumber": "200002",
            "nation": "Scotland",
            "operatesComplianceSchemes": false,
            "complianceSchemes": [],
            "memberOfComplianceScheme": {
              "complianceSchemeId": "00000000-0000-4000-8000-0000000000a1",
              "name": "Scheme",
              "operatorOrganisationId": "00000000-0000-4000-8000-000000000001",
              "operatorName": "Operator"
            }
          }
        ]
        """;

    [Fact]
    public void AValidFile_IsFoundByReferenceNumberAndEmail()
    {
        var catalogue = OrganisationsCatalogue.Parse(Valid);

        Assert.Equal("Member", catalogue.Find("200002")!.Name);
        Assert.Equal(new SignedInUser(Guid.Parse("00000000-0000-4000-8000-0000000000b2"), "200002"), catalogue.FindUser("MEMBER@example.com"));
        Assert.Null(catalogue.Find("200003"));
        Assert.Null(catalogue.FindUser("someone-else@example.com"));
    }

    [Theory]
    [InlineData("\"200002\"", "\"200001\"", "more than one organisation has the reference number 200001")]
    [InlineData("\"200002\"", "\"20002\"", "'20002' is not 6 digits")]
    [InlineData("\"200002\"", "\"20000A\"", "'20000A' is not 6 digits")]
    [InlineData("member@example.com", "Operator@example.com", "Operator@example.com is listed more than once")]
    [InlineData("member@example.com", "member", "'member' is not an email address")]
    [InlineData("member@example.com", "member+success@example.com", "ends in a scenario tag")]
    [InlineData("member@example.com", "member+Server-Error@example.com", "ends in a scenario tag")]
    [InlineData("\"Scotland\"", "\"France\"", "200002: the nation 'France'")]
    [InlineData("\"Northern Ireland\"", "\"NI\"", "200001: the nation 'NI'")]
    [InlineData("-000000000002\"", "-000000000001\"", "more than one organisation has the id")]
    [InlineData("-0000000000b2\"", "-0000000000b1\"", "more than one test user has the id")]
    [InlineData("\"operatesComplianceSchemes\": true", "\"operatesComplianceSchemes\": false", "200001: complianceSchemes must list")]
    [InlineData("\"operatesComplianceSchemes\": false", "\"operatesComplianceSchemes\": true", "200002: complianceSchemes must list")]
    [InlineData("\"operatorName\": \"Operator\"", "\"operatorName\": \"Other\"", "200002: memberOfComplianceScheme doesn't match")]
    [InlineData("\"operatorOrganisationId\": \"00000000-0000-4000-8000-000000000001\"",
        "\"operatorOrganisationId\": \"00000000-0000-4000-8000-000000000009\"", "200002: memberOfComplianceScheme doesn't match")]
    [InlineData("\"name\": \"Member\",", "", "name")]
    [InlineData("\"name\": \"Member\"", "\"name\": null", "name")]
    [InlineData("\"name\": \"Member\"", "\"nmae\": \"Member\"", "nmae")]
    public void AMistakeInTheFile_IsRejectedWithWhatIsWrong(string from, string to, string message)
    {
        Assert.Contains(from, Valid);

        var exception = Assert.Throws<InvalidOperationException>(() => OrganisationsCatalogue.Parse(Valid.Replace(from, to)));

        Assert.StartsWith(OrganisationsCatalogue.FilePath, exception.Message);
        Assert.Contains(message, exception.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void AFileThatIsNotAListOfOrganisations_IsRejected(string json)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => OrganisationsCatalogue.Parse(json));

        Assert.StartsWith(OrganisationsCatalogue.FilePath, exception.Message);
    }
}
