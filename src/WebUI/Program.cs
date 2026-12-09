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

app.MapOpenApi();
app.MapCustomScalarApiReference();
app.UseHealthChecks();
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app
    .MapApiGroup("auth")
    .MapIdentityApi<ApplicationUser>();

app.MapCategoryEndpoints();
app.MapCustomerEndpoints();
app.MapProductEndpoints();
app.UseEventualConsistencyMiddleware();

app.MapDefaultEndpoints();

app.MapFallbackToFile("index.html");

app.Run();
