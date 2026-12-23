using WasteSubmitStubs.Admin;
using WasteSubmitStubs.Logging;
using WasteSubmitStubs.Stubs.AzureAdB2c;
using WasteSubmitStubs.Stubs.CdpUploader;
using WasteSubmitStubs.Stubs.CommonDataApi;
using WasteSubmitStubs.Stubs.RegPackagingApi;
using WasteSubmitStubs.Stubs.WasteOrganisations;
using WasteSubmitStubs.Stubs.WasteOrganisations.Organisations;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables();
builder.ConfigureLoggingAndTracing();
builder.Services.AddHealthChecks();
builder.Services.AddCommonDataApiStub();
builder.Services.AddAzureAdB2cStub();
builder.Services.AddRegPackagingApiStub();
builder.Services.AddCdpUploaderStub();
builder.Services.AddWasteOrganisationsStub();

var app = builder.Build();
app.MapHealthChecks("/health");
app.MapCommonDataApiStub();
app.MapAzureAdB2cStub();
app.MapRegPackagingApiStub();
app.MapCdpUploaderStub();
try
{
    app.MapWasteOrganisationsStub();
}
catch (OrganisationsFileException exception)
{
    // Left unhandled, .NET spins instead of exiting when it's a container's main process.
    app.Logger.LogCritical("{Problem}", exception.Message);
    return 1;
}

app.MapAdmin();
app.Run();
return 0;

namespace WasteSubmitStubs
{
    public partial class Program;
}
