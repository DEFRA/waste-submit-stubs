namespace WasteSubmitStubs.Stubs.WasteOrganisations.Organisations;

/// <summary>
/// Stubs <c>GET organisations/{referenceNumber}</c>: an organisation's details by its 6-digit reference number, with
/// the compliance schemes it operates or the one it has joined. <c>404</c> for a number that isn't in
/// <c>organisations.json</c>.
/// </summary>
/// <remarks>
/// Provisional: the real service has no lookup by reference number yet, so there is no route to copy.
/// <list type="bullet">
/// <item>Fields: SUB-497, and endpoint A of "Packaging submissions in CDP: data needed from waste organisations"
/// (draft, 18 December 2026).</item>
/// <item>Sample: <c>samples/waste-organisations/organisation-by-reference-number.md</c>.</item>
/// </list>
/// </remarks>
public static class OrganisationByReferenceNumber
{
    public const string Route = "/organisations/{referenceNumber}";

    public static RouteGroupBuilder MapOrganisationByReferenceNumber(this RouteGroupBuilder group)
    {
        group.MapGet(Route, (string referenceNumber, OrganisationsCatalogue organisations) =>
            organisations.Find(referenceNumber) is { } organisation ? Results.Ok(organisation) : Results.NotFound());

        return group;
    }
}
