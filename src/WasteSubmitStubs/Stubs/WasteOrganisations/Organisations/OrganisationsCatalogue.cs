using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using WasteSubmitStubs.Stubs.AzureAdB2c;

namespace WasteSubmitStubs.Stubs.WasteOrganisations.Organisations;

/// <summary>
/// The test organisations in <c>organisations.json</c>, read once at startup. The lookup finds them by reference
/// number, and the Azure AD B2C stub by email address, so the token and the lookup always agree. Testers add
/// organisations by editing the file, so a mistake in it stops the stub with a message saying what to fix.
/// </summary>
public sealed partial class OrganisationsCatalogue
{
    /// <summary>Where the file is, below the app's content root.</summary>
    public const string FilePath = "Stubs/WasteOrganisations/organisations.json";

    private static readonly string[] Nations = ["England", "Scotland", "Wales", "Northern Ireland"];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false
    };

    private readonly Dictionary<string, Organisation> _byReferenceNumber = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SignedInUser> _userByEmail = new(StringComparer.OrdinalIgnoreCase);

    private OrganisationsCatalogue(IReadOnlyList<TestOrganisation> organisations)
    {
        All = organisations;
        foreach (var organisation in organisations)
        {
            Check(organisation);
            var referenceNumber = RpdReferenceNumber(organisation);
            Require(_byReferenceNumber.TryAdd(referenceNumber, organisation.WithoutTestUsers()),
                $"more than one organisation has the reference number {referenceNumber}");
            foreach (var (email, userId) in organisation.TestUsers.Select(user => (user.Email, user.UserId)))
            {
                Require(EmailAddress().IsMatch(email), $"{referenceNumber}: '{email}' is not an email address");
                Require(B2cScenarios.FromEmail(email).Email == email,
                    $"{referenceNumber}: '{email}' ends in a scenario tag, which sign-in removes, so list it without the tag");
                Require(_userByEmail.TryAdd(email, new SignedInUser(userId, referenceNumber)),
                    $"the test email {email} is listed more than once");
            }
        }

        RequireUnique(organisations.Select(organisation => organisation.OrganisationId), "organisation");
        RequireUnique(organisations.SelectMany(organisation => organisation.TestUsers).Select(user => user.UserId), "test user");
        RequireUnique(organisations.SelectMany(organisation => organisation.ComplianceSchemes).Select(scheme => scheme.ComplianceSchemeId),
            "compliance scheme");
        foreach (var organisation in organisations)
        {
            CheckJoinedScheme(organisation);
        }
    }

    public IReadOnlyList<TestOrganisation> All { get; }

    /// <summary>The organisation with an <c>rpd</c> reference number, or null if it isn't in the file.</summary>
    public Organisation? Find(string referenceNumber) => _byReferenceNumber.GetValueOrDefault(referenceNumber);

    /// <summary>The test user with an email address, or null if it isn't in the file.</summary>
    public SignedInUser? FindUser(string email) => _userByEmail.GetValueOrDefault(email);

    public static OrganisationsCatalogue Parse(string json)
    {
        List<TestOrganisation>? organisations;
        try
        {
            organisations = JsonSerializer.Deserialize<List<TestOrganisation>>(json, JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"{FilePath}: {exception.Message}", exception);
        }

        Require(organisations is not null && !organisations.Contains(null!), "expected a list of organisations");
        return new OrganisationsCatalogue(organisations!);
    }

    private static void Check(TestOrganisation organisation)
    {
        Require(organisation.ReferenceNumbers is [{ Service: ServiceReferenceNumber.Rpd }],
            $"'{organisation.Name}': referenceNumbers must have one entry, with the service '{ServiceReferenceNumber.Rpd}'");
        var referenceNumber = RpdReferenceNumber(organisation);
        Require(referenceNumber.Length == 6 && referenceNumber.All(char.IsAsciiDigit),
            $"the reference number '{referenceNumber}' is not 6 digits");
        Require(!organisation.TestUsers.Contains(null!), $"{referenceNumber}: testUsers has an empty entry");
        Require(!organisation.ComplianceSchemes.Contains(null!), $"{referenceNumber}: complianceSchemes has an empty entry");
        Require(!string.IsNullOrWhiteSpace(organisation.Name), $"{referenceNumber}: the organisation has no name");
        Require(organisation.ComplianceSchemes.All(scheme => !string.IsNullOrWhiteSpace(scheme.Name)),
            $"{referenceNumber}: a compliance scheme has no name");
        Require(!organisation.ComplianceSchemes.Select(scheme => scheme.ComplianceSchemeId)
                .Concat(organisation.TestUsers.Select(user => user.UserId)).Append(organisation.OrganisationId).Contains(Guid.Empty),
            $"{referenceNumber}: an id is all zeros");
        foreach (var nation in organisation.ComplianceSchemes.Select(scheme => scheme.Nation).Prepend(organisation.Nation))
        {
            Require(Nations.Contains(nation), $"{referenceNumber}: the nation '{nation}' is not one of {string.Join(", ", Nations)}");
        }

        Require(organisation.OperatesComplianceSchemes == organisation.ComplianceSchemes.Count > 0,
            $"{referenceNumber}: complianceSchemes must list an operator's schemes, and be empty for any other organisation");
        Require(!organisation.OperatesComplianceSchemes || organisation.MemberOfComplianceScheme is null,
            $"{referenceNumber}: an operator can't be a member of a scheme");
    }

    /// <summary>The one reference number an organisation has, once it has been checked.</summary>
    private static string RpdReferenceNumber(TestOrganisation organisation) => organisation.ReferenceNumbers[0].ReferenceNumber;

    private void CheckJoinedScheme(TestOrganisation member)
    {
        if (member.MemberOfComplianceScheme is not { } joined)
        {
            return;
        }

        var schemeOperator = All.SingleOrDefault(organisation => organisation.OrganisationId == joined.OperatorOrganisationId);
        Require(schemeOperator is not null && schemeOperator.Name == joined.OperatorName &&
                schemeOperator.ComplianceSchemes.Any(scheme => scheme.ComplianceSchemeId == joined.ComplianceSchemeId && scheme.Name == joined.Name),
            $"{RpdReferenceNumber(member)}: memberOfComplianceScheme doesn't match the ids and names of a scheme and its operator in this file");
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\z")]
    private static partial Regex EmailAddress();

    private static void RequireUnique(IEnumerable<Guid> ids, string what)
    {
        var seen = new HashSet<Guid>();
        foreach (var id in ids)
        {
            Require(seen.Add(id), $"more than one {what} has the id {id}");
        }
    }

    private static void Require(bool valid, string problem)
    {
        if (!valid)
        {
            throw new InvalidOperationException($"{FilePath}: {problem}.");
        }
    }
}

/// <summary>What the Azure AD B2C stub puts in a test user's token.</summary>
public sealed record SignedInUser(Guid UserId, string OrganisationReferenceNumber);
