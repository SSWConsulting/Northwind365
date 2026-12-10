using Northwind.Application;
using Northwind.Infrastructure;
using Northwind.Infrastructure.Identity;
using Northwind.WebUI;
using Northwind.WebUI.Endpoints;
using Northwind.WebUI.Extensions;
using Northwind.WebUI.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddCustomProblemDetails();

builder.Services.AddWebUI(builder.Configuration);
builder.Services.AddApplication();
builder.AddInfrastructure();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    // First, so it also covers errors from the middleware below
    app.UseExceptionHandler();

    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Health checks are middleware before the path base, so /health (and /health-report in Development) stay at the site root
app.UseHealthChecks();
app.UseHttpsRedirection();

// The marketing site answers every path outside /app, including a 404 page, so nothing at the root reaches routing.
// UseRouting is explicit and after UsePathBase: otherwise WebApplication adds it at the start of the pipeline,
// before the path base is stripped, and no endpoint under /app would match.
app.UseMarketingSite(SitePaths.App);
app.UsePathBase(SitePaths.App);
app.UseAppCanonicalPath();
app.UseRouting();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapCustomScalarApiReference();

app
    .MapApiGroup("auth")
    .MapIdentityApi<ApplicationUser>();

app.MapCategoryEndpoints();
app.MapConfigEndpoints();
app.MapCustomerEndpoints();
app.MapOrderEndpoints();
app.MapProductEndpoints();
app.UseEventualConsistencyMiddleware();

app.MapDefaultEndpoints();

app.MapFallbackToFile("index.html");

app.Run();
