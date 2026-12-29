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
/// (draft, 18 December 2026). <c>referenceNumbers</c>: the Manage Account team's shape, in a comment on SUB-497 of
/// 23 December 2026.</item>
/// <item>What the real service has today: DEFRA/waste-organisations, <c>src/Api/Endpoints/Organisations/</c>, <c>main</c>
/// at <c>175bcae</c>.</item>
/// <item>Local organisations and users: epr-local-environment,
/// <c>compose/epr-backend-account-microservice-migrations/seed.sql</c> and <c>mocks/B2CMock/users.json</c>.</item>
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
