using System.Net;
using Microsoft.Extensions.FileProviders;
using System.Security.Cryptography;
using System.Text.Json;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Register EF Core Database Context
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

var portable = !string.Equals(builder.Configuration["Database:Provider"], "SqlServer", StringComparison.OrdinalIgnoreCase);
if (portable)
{
    var localData = Path.Combine(builder.Environment.ContentRootPath, "LocalData");
    Directory.CreateDirectory(localData);
    var dbPath = Path.Combine(localData, "CampusBazaar.db");
    builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite($"Data Source={dbPath}"));
}
else
{
    builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));
}

// Register Application Services
builder.Services.AddSingleton<JwtTokenService>();
var pythonBaseUrl = builder.Configuration["PythonAnalytics:BaseUrl"] ?? "http://localhost:8000";

builder.Services.AddHttpClient<Campus_Bazaar_v1.Services.PythonAnalyticsService>(client =>
{
    client.BaseAddress = new Uri(pythonBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
});

// Register Controllers and MVC Views
builder.Services.AddControllersWithViews();

// Configure CORS for Frontend (http://localhost:5500)
var allowedOrigins = new[] { "http://localhost:5500", "http://127.0.0.1:5500", "http://localhost:5501", "http://127.0.0.1:5501", "http://localhost:5195", "http://127.0.0.1:5195", "https://localhost:7195" };
if (allowedOrigins == null || allowedOrigins.Length == 0)
{
    allowedOrigins = new[] { "http://localhost:5500" };
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendCorsPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Persistent local signing key means remembered sessions survive server restarts; never commit this file.
if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Jwt__Key")))
{
    var keyDirectory=Path.Combine(builder.Environment.ContentRootPath,"LocalData");
    Directory.CreateDirectory(keyDirectory);
    var keyPath=Path.Combine(keyDirectory,"jwt-local.key");
    if (!File.Exists(keyPath)) File.WriteAllText(keyPath,Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    builder.Configuration["Jwt:Key"]=File.ReadAllText(keyPath).Trim();
}
var app = builder.Build();
if (portable)
{
    using var scope = app.Services.CreateScope();
    await LocalDatabase.InitializeAsync(scope.ServiceProvider, app.Environment);
    await PortalUpgrade.InitializeAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    await TeacherDirectoryUpgrade.InitializeAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    await InvitationStore.InitializeAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),app.Environment);
}
else
{
    using var scope=app.Services.CreateScope();
    await PortalUpgrade.InitializeAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    await TeacherDirectoryUpgrade.InitializeAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    await InvitationStore.InitializeAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),app.Environment);
}


// Global Exception Handling Middleware
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.ContentType = "application/json";

        var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
        var errorMessage = "An unexpected internal server error occurred.";

        List<string> errors = new();
        if (exceptionFeature != null && app.Environment.IsDevelopment())
        {
            errors.Add(exceptionFeature.Error.Message);
        }

        var response = ApiResponse<object>.FailureResult(errorMessage, errors);
        var jsonResponse = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(jsonResponse);
    });
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
var frontendPath = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "frontend"));
if (Directory.Exists(frontendPath))
{
    var provider = new PhysicalFileProvider(frontendPath);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = provider });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = provider });
}


app.UseRouting();

// Must be placed after UseRouting and before UseAuthorization
app.UseCors("FrontendCorsPolicy");

// Parse & validate Bearer JWT token onto HttpContext.User when provided
app.Use(async (context, next) =>
{
    var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(authHeader) &&
        authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        var token = authHeader["Bearer ".Length..].Trim();
        var jwtService = context.RequestServices.GetService<JwtTokenService>();
        if (jwtService != null)
        {
            var principal = jwtService.ValidateToken(token);
            if (principal != null)
            {
                var idClaim = principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(idClaim, out var userId))
                {
                    var db = context.RequestServices.GetRequiredService<ApplicationDbContext>();
                    if (await db.Users.AsNoTracking().AnyAsync(u => u.UserId == userId && u.AccountStatus == "Active"))
                        context.User = principal;
                }
            }
        }
    }

    await next();
});

app.UseAuthorization();

app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();