using System.Text;
using Metro.Notifications.Data;
using Metro.Notifications.Middleware;
using Metro.Notifications.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
IConfiguration configuration = builder.Configuration;

builder.Services.AddProblemDetails();

var postgresConnection = configuration["PostgreSQL:Connection"]
    ?? throw new InvalidOperationException("PostgreSQL:Connection is not configured.");

builder.Services.AddDbContext<NotificationsDbContext>(options =>
    options.UseNpgsql(postgresConnection, npgsql =>
        npgsql.MigrationsHistoryTable("__EFMigrationsHistory", NotificationsDbContext.SchemaName)));

builder.Services.AddSingleton<IRabbitMqHealthProbe, RabbitMqConnectionHealthProbe>();
builder.Services.AddHealthChecks()
    .AddNpgSql(postgresConnection, name: "postgresql")
    .AddCheck<RabbitMqHealthCheck>("rabbitmq");

builder.Services.AddScoped<INotificationEventStore, EfNotificationEventStore>();
builder.Services.AddScoped<INotificationEmailSender, BoundedSmtpNotificationEmailSender>();
builder.Services.AddScoped<NotificationEventProcessor>();

builder.Services.Configure<NotificationRabbitMqOptions>(
    configuration.GetSection(NotificationRabbitMqOptions.SectionName));
builder.Services.AddHostedService<EventConsumerBackgroundService>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    var isDeveloperEnvironment = bool.TryParse(configuration["DeveloperEnvironments"], out var devEnv) && devEnv;
    var jwtKey = configuration["Authentication:JWT:Key"]
        ?? throw new InvalidOperationException("Authentication:JWT:Key is not configured.");
    var issuer = configuration["Authentication:JWT:Issuer"]
        ?? throw new InvalidOperationException("Authentication:JWT:Issuer is not configured.");
    var audience = configuration["Authentication:JWT:Audience"]
        ?? throw new InvalidOperationException("Authentication:JWT:Audience is not configured.");

    options.RequireHttpsMetadata = !isDeveloperEnvironment;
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
    options.AddPolicy("Staff", policy => policy.RequireRole("Staff"));
    options.AddPolicy("Passenger", policy => policy.RequireRole("Passenger"));
    options.AddPolicy("Authenticated", policy => policy.RequireRole("Staff", "Passenger"));
});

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

builder.Services.AddControllers();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Metro Notifications API", Version = "v1" });
});

var app = builder.Build();

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
    db.Database.Migrate();
}

var enableSwagger = app.Environment.IsDevelopment()
    || (bool.TryParse(configuration["DeveloperEnvironments"], out var devFlag) && devFlag);

if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/swagger/v1/swagger.json", "Metro Notifications API v1"));
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseCors("Default");
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
