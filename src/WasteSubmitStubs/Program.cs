using WasteSubmitStubs.Admin;
using WasteSubmitStubs.Logging;
using WasteSubmitStubs.Stubs.AzureAdB2c;
using WasteSubmitStubs.Stubs.CdpUploader;
using WasteSubmitStubs.Stubs.CommonDataApi;
using WasteSubmitStubs.Stubs.RegPackagingApi;
using WasteSubmitStubs.Stubs.WasteOrganisations;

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
app.MapWasteOrganisationsStub();
app.MapAdmin();
app.Run();

namespace WasteSubmitStubs
{
    public partial class Program;
}
