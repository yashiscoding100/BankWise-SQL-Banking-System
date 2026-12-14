using System.Text;
using Bankwise.Api.Data;
using Bankwise.Api.Repositories;
using Bankwise.Api.Services;
using Dapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

// Map MySQL snake_case columns directly to PascalCase C# DTO/Model properties
DefaultTypeMap.MatchNamesWithUnderscores = true;

var builder = WebApplication.CreateBuilder(args);

// Bind to PORT env var when running on cloud platforms (e.g., Railway)
var portEnv = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(portEnv))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{portEnv}");
}

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "BANKWISE API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT token obtained from POST /api/auth/login"
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            []
        }
    });
});

// Data & Repositories (explicit SQL via Dapper + MySqlConnector)
builder.Services.AddSingleton<MySqlConnectionFactory>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<AuthRepository>();
builder.Services.AddScoped<DashboardRepository>();
builder.Services.AddScoped<CustomerRepository>();
builder.Services.AddScoped<AccountRepository>();
builder.Services.AddScoped<TransactionRepository>();
builder.Services.AddScoped<LoanRepository>();
builder.Services.AddScoped<SuspiciousActivityRepository>();
builder.Services.AddScoped<AnalyticsRepository>();

// JWT Authentication
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "Bankwise.Api";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "Bankwise.Portal";
var jwtSecret = Environment.GetEnvironmentVariable("BANKWISE_JWT_SECRET")
                ?? builder.Configuration["Jwt:SecretKey"]
                ?? "Bankwise_Default_Runtime_Signing_Key_2026_ChangeInProd!";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

// Auto-initialize schema & seed data if running against a fresh cloud MySQL database
await DatabaseInitializer.EnsureInitializedAsync(
    app.Services.GetRequiredService<MySqlConnectionFactory>(),
    app.Environment.ContentRootPath,
    app.Logger);

// Global JSON error handler for business rule violations & unexpected errors
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (BusinessRuleException ex)
    {
        context.Response.StatusCode = ex.StatusCode;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Unhandled server error");
        context.Response.StatusCode = 500;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = "An internal database or server error occurred." });
    }
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();

// Serve the static frontend portal (supports both container ./frontend and repo ../../frontend)
var containerFrontend = Path.Combine(app.Environment.ContentRootPath, "frontend");
var repoFrontend = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "..", "frontend"));
var frontendPath = Directory.Exists(containerFrontend) ? containerFrontend : repoFrontend;

if (Directory.Exists(frontendPath))
{
    var fileProvider = new PhysicalFileProvider(frontendPath);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", async (MySqlConnectionFactory db) =>
{
    await using var conn = db.CreateConnection();
    var version = await conn.ExecuteScalarAsync<string>("SELECT VERSION();");
    return Results.Ok(new { status = "healthy", mysqlVersion = version });
});

app.MapControllers();

app.Run();
