using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using SamplesBlazor;
using SamplesBlazor.Components;
using TatukGIS.NDK.ASPNET.Extensions;

var builder = WebApplication.CreateBuilder(args);

// TatukGIS: the viewers belong to the session of the browser
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(o =>
{
    o.IdleTimeout = TimeSpan.FromMinutes(20);
    o.Cookie.IsEssential = true;
});
// TatukGIS: the service of the viewers; a map of a Blazor page keeps its viewer while the page is shown
builder.Services.AddGISService(o => o.IdleTimeout = TimeSpan.FromMinutes(21));
// TatukGIS: the api of the maps (api/tatukgis), which the maps of the pages use
builder.Services.AddControllers();
// /health: the viewers kept by the service
builder.Services.AddHealthChecks().AddGisHealthCheck();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// TatukGIS: the sample data is downloaded at the first start and copied to App_Data
SampleData.Init(app.Environment.ContentRootPath, app.Logger);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

// TatukGIS: the session, and the scripts and images of the library (/TatukGIS.NDK.ASPNET/)
app.UseSession();
app.UseGISHelper();

app.UseAntiforgery();

app.MapStaticAssets();
// TatukGIS
app.MapControllers();
// /health: the state and the viewers kept by the service (data viewers), as JSON
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
    {
        status = report.Status.ToString(),
        checks = report.Entries.Select(e => new
        {
            name = e.Key,
            status = e.Value.Status.ToString(),
            description = e.Value.Description,
            data = e.Value.Data,
        }),
    }),
});
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
