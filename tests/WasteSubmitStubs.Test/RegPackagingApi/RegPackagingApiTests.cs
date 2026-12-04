using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WasteSubmitStubs.Test.RegPackagingApi;

public class RegPackagingApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Prefix = "/waste-submit-reg-packaging-api";

    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task<JsonElement> GetJson(string path) =>
        JsonSerializer.Deserialize<JsonElement>(await _client.GetStringAsync(path, Token));

    [Fact]
    public async Task Describe_NamesTheService()
    {
        var body = await GetJson(Prefix + "/describe");

        Assert.Equal("waste-submit-reg-packaging-api", body.GetProperty("service").GetString());
    }

    [Theory]
    [InlineData("?submitterType=DirectProducer&producerSize=Large")]
    [InlineData("")]
    public async Task PackagingTiles_Returns2026H1OpenAnd2022H1Closed_WhateverTheQuery(string query)
    {
        var body = await GetJson(Prefix + "/submission-periods/packaging-tiles" + query);

        var tiles = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, tiles.Count);
        AssertJanuaryToJuneTile(tiles[0], 2026, "2026-H1", isOpen: true);
        AssertJanuaryToJuneTile(tiles[1], 2022, "2022-H1", isOpen: false);
    }

    private static void AssertJanuaryToJuneTile(JsonElement tile, int year, string code, bool isOpen)
    {
        Assert.Equal($"January to June {year}", tile.GetProperty("name").GetString());
        Assert.Equal(year, tile.GetProperty("year").GetInt32());
        Assert.Equal($"{year}-04-01T00:00:00+01:00", tile.GetProperty("openingDate").GetString());
        Assert.Equal($"{year}-10-01T23:59:00+01:00", tile.GetProperty("deadlineDate").GetString());
        Assert.Equal(isOpen, tile.GetProperty("isOpen").GetBoolean());

        var dataPeriod = Assert.Single(tile.GetProperty("dataPeriods").EnumerateArray());
        Assert.Equal(code, dataPeriod.GetProperty("code").GetString());
        Assert.Equal("H1", dataPeriod.GetProperty("shortCode").GetString());
        Assert.Equal($"January to June {year}", dataPeriod.GetProperty("description").GetString());
        Assert.Equal($"{year}-01-01", dataPeriod.GetProperty("startDate").GetString());
        Assert.Equal($"{year}-06-30", dataPeriod.GetProperty("endDate").GetString());
        Assert.Equal("Large", dataPeriod.GetProperty("producerSize").GetString());
    }

    [Fact]
    public async Task UnstubbedRoute_Returns501()
    {
        using var response = await _client.GetAsync(Prefix + "/submission-periods/packaging", Token);

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Fact]
    public async Task AdminInfo_ListsTheStubsRoutes()
    {
        var info = await GetJson("/admin/info");

        var routes = info.GetProperty("stubs").GetProperty("waste-submit-reg-packaging-api").GetProperty("routes")
            .EnumerateArray().Select(route => route.GetString());
        Assert.Equal(["/describe", "/submission-periods/packaging-tiles"], routes);
    }

    [Fact]
    public async Task AdminInfo_ListsTheOpenAndClosedDataPeriods()
    {
        var stub = (await GetJson("/admin/info")).GetProperty("stubs").GetProperty("waste-submit-reg-packaging-api");

        Assert.Equal(["2026-H1"], stub.GetProperty("openDataPeriods").EnumerateArray().Select(code => code.GetString()));
        Assert.Equal(["2022-H1"], stub.GetProperty("closedDataPeriods").EnumerateArray().Select(code => code.GetString()));
    }
}
