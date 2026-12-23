namespace WasteSubmitStubs.Stubs.WasteOrganisations.Organisations;

/// <summary>What the organisation lookup returns. Field names are provisional: see the sample.</summary>
public record Organisation
{
    public required Guid OrganisationId { get; init; }

    public required string Name { get; init; }

    /// <summary>The organisation's number in each service. The lookup is by the <c>rpd</c> one.</summary>
    public required IReadOnlyList<ServiceReferenceNumber> ReferenceNumbers { get; init; }

    /// <summary>England, Scotland, Wales or Northern Ireland.</summary>
    public required string Nation { get; init; }

    public required bool OperatesComplianceSchemes { get; init; }

    /// <summary>The schemes an operator runs. Empty for a producer.</summary>
    public required IReadOnlyList<ComplianceScheme> ComplianceSchemes { get; init; }

    /// <summary>The scheme a producer has joined, or null.</summary>
    public required JoinedComplianceScheme? MemberOfComplianceScheme { get; init; }
}

/// <summary>A reference number, and the service it applies to.</summary>
public sealed record ServiceReferenceNumber
{
    /// <summary>Report Packaging Data, the service Submit Data belongs to.</summary>
    public const string Rpd = "rpd";

    public required string Service { get; init; }

    /// <summary>6 digits for <see cref="Rpd"/>.</summary>
    public required string ReferenceNumber { get; init; }
}

public sealed record ComplianceScheme
{
    public required Guid ComplianceSchemeId { get; init; }

    public required string Name { get; init; }

    public required string Nation { get; init; }
}

/// <summary>A member's scheme, and the organisation that operates it.</summary>
public sealed record JoinedComplianceScheme
{
    public required Guid ComplianceSchemeId { get; init; }

    public required string Name { get; init; }

    public required Guid OperatorOrganisationId { get; init; }

    public required string OperatorName { get; init; }
}

/// <summary>
/// One entry in <c>organisations.json</c>: the organisation, and the users who sign in to it through the
/// Azure AD B2C stub. The lookup returns <see cref="Organisation"/> only, never the users.
/// </summary>
public sealed record TestOrganisation : Organisation
{
    /// <summary>Empty for an organisation whose users sign in through a real B2C tenant.</summary>
    public required IReadOnlyList<TestUser> TestUsers { get; init; }

    public Organisation WithoutTestUsers() => new()
    {
        OrganisationId = OrganisationId,
        Name = Name,
        ReferenceNumbers = ReferenceNumbers,
        Nation = Nation,
        OperatesComplianceSchemes = OperatesComplianceSchemes,
        ComplianceSchemes = ComplianceSchemes,
        MemberOfComplianceScheme = MemberOfComplianceScheme
    };
}

/// <summary>A user the Azure AD B2C stub signs in to an organisation. There is no password: the stub accepts any.</summary>
public sealed record TestUser
{
    public required string Email { get; init; }

    /// <summary>The token's <c>sub</c> and <c>oid</c>, the same as this user has in epr-local-environment.</summary>
    public required Guid UserId { get; init; }
}
