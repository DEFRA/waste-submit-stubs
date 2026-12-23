using WasteSubmitStubs.Admin;
using WasteSubmitStubs.Logging;
using WasteSubmitStubs.Stubs.AzureAdB2c;
using WasteSubmitStubs.Stubs.CdpUploader;
using WasteSubmitStubs.Stubs.CommonDataApi;
using WasteSubmitStubs.Stubs.RegPackagingApi;
using WasteSubmitStubs.Stubs.WasteOrganisations;

// .NET spins instead of exiting when it crashes as a container's main process, so exit here.
AppDomain.CurrentDomain.UnhandledException += (_, crash) =>
{
    Console.Error.WriteLine($"Unhandled exception. {crash.ExceptionObject}");
    Environment.Exit(1);
};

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
