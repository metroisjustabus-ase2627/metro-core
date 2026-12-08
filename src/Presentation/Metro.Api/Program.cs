using Microsoft.OpenApi;
using Metro.Application.Users.Commands;
using Metro.Application;
using Metro.Infrastructure.PostgreSQL.Extensions;
using Metro.Infrastructure.PostgreSQL.Dapper.Extensions;
using Microsoft.Extensions.FileProviders;
using Metro.Infrastructure.PostgreSQL.Initializers;
using Metro.Infrastructure.PostgreSQL.Contexts;
using Metro.Domain.Services;
using Metro.Infrastructure.File.Extensions;
using Metro.Infrastructure.Email.Services;
using Metro.Domain.Auth;
using Metro.Domain.Auth.Services;
using Metro.Domain.Users;
using Metro.Infrastructure.Auth.Services;
using Metro.Api.Exceptions;
using Metro.Api.Middleware;
using Metro.Domain.Messaging;
using Metro.Infrastructure.RabbitMQ;
using Prometheus;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Structured JSON logs; scopes carry CorrelationId on every line of a request (NFR-OBS-02).
builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICorrelationContext, HttpCorrelationContext>();

builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddSingleton<IPasswordRecoverySettings, PasswordRecoverySettings>();

IConfiguration configuration = builder.Configuration;

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
    .AddJwtBearer(options =>
    {
        var isDeveloperEnvironment = bool.TryParse(configuration["DeveloperEnvironments"], out var developerEnvironments)
            && developerEnvironments;
        var jwtKey = configuration["Authentication:JWT:Key"]
            ?? throw new InvalidOperationException("Authentication:JWT:Key is not configured.");
        var issuer = configuration["Authentication:JWT:Issuer"]
            ?? throw new InvalidOperationException("Authentication:JWT:Issuer is not configured.");
        var audience = configuration["Authentication:JWT:Audience"]
            ?? throw new InvalidOperationException("Authentication:JWT:Audience is not configured.");

        options.RequireHttpsMetadata = !isDeveloperEnvironment;
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(jwtKey)),
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Staff", policy =>
        policy.RequireRole(UserRoles.Staff));
    options.AddPolicy("Passenger", policy =>
        policy.RequireRole(UserRoles.Passenger));
    options.AddPolicy("Authenticated", policy =>
        policy.RequireRole(UserRoles.Staff, UserRoles.Passenger));
});

ConfigureServices(builder.Services);

var corsOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Default", policy =>
    {
        if (corsOrigins.Length > 0)
        {
            policy.WithOrigins(corsOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else if (builder.Environment.IsDevelopment())
        {
            policy.AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else
        {
            policy.SetIsOriginAllowed(_ => false);
        }
    });
});

var createUserPermitLimit = int.Parse(configuration["RateLimit:CreateUser:PermitLimit"] ?? "5");
var createUserWindowMinutes = int.Parse(configuration["RateLimit:CreateUser:WindowMinutes"] ?? "15");
var loginPermitLimit = int.Parse(configuration["RateLimit:Login:PermitLimit"] ?? "10");
var loginWindowMinutes = int.Parse(configuration["RateLimit:Login:WindowMinutes"] ?? "15");
var passwordRecoveryPermitLimit = int.Parse(configuration["RateLimit:PasswordRecovery:PermitLimit"] ?? "5");
var passwordRecoveryWindowMinutes = int.Parse(configuration["RateLimit:PasswordRecovery:WindowMinutes"] ?? "15");

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("create-user", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = createUserPermitLimit,
                Window = TimeSpan.FromMinutes(createUserWindowMinutes),
                QueueLimit = 0
            }));
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = loginPermitLimit,
                Window = TimeSpan.FromMinutes(loginWindowMinutes),
                QueueLimit = 0
            }));
    options.AddPolicy("password-recovery", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = passwordRecoveryPermitLimit,
                Window = TimeSpan.FromMinutes(passwordRecoveryWindowMinutes),
                QueueLimit = 0
            }));
});

builder.Services.AddApplication();
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(CreateUserCommand).Assembly);
});

builder.Services.AddControllers();

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("ApiV1", new OpenApiInfo { Title = "Metro API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT in Authorization header. Example: Bearer {token}"
    });
    c.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer", doc),
            new List<string>()
        }
    });
});

builder.Services.AddPostgreSQL(builder.Configuration);
builder.Services.AddPostgreSQLDapper(builder.Configuration);
builder.Services.AddFileStorage();
builder.Services.AddRabbitMqOutboxRelay(builder.Configuration);

var postgresConnection = configuration["PostgreSQL:Connection"]
    ?? throw new InvalidOperationException("PostgreSQL:Connection is not configured.");

builder.Services.AddHealthChecks()
    .AddNpgSql(postgresConnection, name: "postgresql");

var app = builder.Build();

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<PostgreSQLContext>();
    context.MigrateDatabase();

    var staffPassword = configuration["Seed:StaffPassword"];
    if (!string.IsNullOrWhiteSpace(staffPassword))
    {
        if (!PasswordPolicy.IsValid(staffPassword))
        {
            throw new InvalidOperationException($"Seed:StaffPassword does not meet policy: {PasswordPolicy.RequirementsMessage}");
        }

        var staffEmail = string.IsNullOrWhiteSpace(configuration["Seed:StaffEmail"])
            ? "staff@metroisjustabus.local"
            : configuration["Seed:StaffEmail"]!;
        var passwordService = scope.ServiceProvider.GetRequiredService<IPasswordService>();
        var hashedPassword = passwordService.HashPassword(staffPassword);
        context.SeedStaffUser(staffEmail, hashedPassword);
    }
    else
    {
        app.Logger.LogInformation("Skipping initial Staff user seed because Seed:StaffPassword is not configured.");
    }
}

var enableSwagger = app.Environment.IsDevelopment()
    || (bool.TryParse(configuration["DeveloperEnvironments"], out var developerEnvironments) && developerEnvironments);

if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/ApiV1/swagger.json", "Metro API v1");
    });
}

app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseCors("Default");
app.UseRouting();
app.UseHttpMetrics();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

var storageRoot = Path.IsPathRooted(configuration["Storage:RootPath"])
    ? configuration["Storage:RootPath"]!
    : Path.Combine(Directory.GetCurrentDirectory(), configuration["Storage:RootPath"] ?? Path.Combine("Public", "Storage"));
Directory.CreateDirectory(storageRoot);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(storageRoot),
    RequestPath = configuration["Storage:RequestPath"] ?? "/Storage"
});

void ConfigureServices(IServiceCollection services)
{
    services.AddTransient<IEmailService, EmailService>();
}

app.MapControllers();

// Prometheus scrape endpoint (NFR-OBS-03): no auth and no rate-limit policy, scraped on the internal network.
app.MapMetrics("/metrics");

app.Run();

public partial class Program { }
