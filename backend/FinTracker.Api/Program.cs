using System.Text.Json.Serialization;
using FinTracker.Api.Data;
using FinTracker.Api.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("FinTracker")
    ?? throw new InvalidOperationException("ConnectionStrings:FinTracker is missing in appsettings.json.");

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connectionString));
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<TrackerService>();
builder.Services.AddScoped<ExcelService>();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never);
builder.Services.AddOpenApi();

builder.Services.AddCors(o => o.AddPolicy("dev", p => p
    .WithOrigins(builder.Configuration.GetSection("App:CorsOrigins").Get<string[]>() ?? new[] { "http://localhost:5173" })
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders("Content-Disposition")));

var app = builder.Build();

// ---------- Create database / tables on first run ----------
if (app.Configuration.GetValue("Database:AutoInitialize", true))
{
    try
    {
        await DatabaseInitializer.InitializeAsync(connectionString, app.Logger);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex,
            "Could not initialise the database. Check ConnectionStrings:FinTracker in appsettings.json " +
            "and that SQL Server is running. You can also run database/01_create_database.sql and 02_schema.sql manually.");
        throw;
    }
}

// ---------- Errors → JSON { message } ----------
app.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (status, message) = ex switch
    {
        ArgumentException a => (400, a.Message),
        KeyNotFoundException k => (404, k.Message),
        InvalidOperationException i => (409, i.Message),
        DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } =>
            (409, "A record with the same value already exists."),
        DbUpdateException { InnerException: SqlException { Number: 547 } } =>
            (409, "This change conflicts with related records."),
        _ => (500, "Unexpected error: " + ex?.Message)
    };
    if (status == 500) app.Logger.LogError(ex, "Unhandled error");
    ctx.Response.StatusCode = status;
    await ctx.Response.WriteAsJsonAsync(new { message });
}));

app.MapOpenApi();                                   // /openapi/v1.json
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/openapi/v1.json", "FinTracker API");
    o.RoutePrefix = "swagger";                      // /swagger
});

app.UseCors("dev");

// Serves the built React app (frontend `npm run build` writes into wwwroot).
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();
app.MapFallbackToFile("index.html");

app.Run();
