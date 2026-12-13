using System.Threading.RateLimiting;
using Message_Backend.Application.Helpers;
using Message_Backend.Application.Interfaces;
using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Application.Services;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Models.RSA;
using Message_Backend.Infrastructure.Data;
using Message_Backend.Infrastructure.Repository;
using Message_Backend.Presentation.Controllers;
using Message_Backend.Presentation.Helpers;
using Message_Backend.Presentation.Hubs;
using Message_Backend.Presentation.Realtime;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

// `dotnet Message-Backend.dll --healthcheck` is used by the Docker HEALTHCHECK
// (the runtime image has no curl/wget).
if (args.Contains("--healthcheck"))
    return await HealthProbe.Run();

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Application services ----------
builder.Services.AddScoped(typeof(IRepository<,>), typeof(Repository<,>));
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IAccessService, AccessService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IGroupService, GroupService>();
builder.Services.AddScoped<IChatService, ChatService>();
builder.Services.AddScoped<IFriendsService, FriendsService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IMessageService, MessageService>();
builder.Services.AddScoped<IUserChatService, UserChatService>();
builder.Services.AddScoped<IRealtimeNotifier, SignalRNotifier>();
builder.Services.AddSingleton<PresenceTracker>();
builder.Services.AddSingleton<AuthCookie>();

builder.Services.Configure<JwtOptions>(config.GetSection(JwtOptions.SectionName));
builder.Services.AddSingleton<JwtKeyProvider>();

// ---------- SignalR ----------
builder.Services.AddSignalR(o =>
{
    o.EnableDetailedErrors = builder.Environment.IsDevelopment();
    o.MaximumReceiveMessageSize = 5_000_000;   // images (max 3.5 MB) travel as base64
    o.AddFilter<DomainExceptionHubFilter>();
});

// ---------- CORS (only needed when the frontend runs on another origin, e.g. ng serve) ----------
var corsOrigins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(corsOrigins)
    .AllowAnyHeader()
    .WithMethods("GET", "POST", "DELETE", "PUT")
    .AllowCredentials()));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "JWT Authentication",
        Description = "Enter your JWT token in this field",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
    });
    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
    });
    c.AddSignalRSwaggerGen();
});
builder.Services.AddOpenApi();

// ---------- Database ----------
builder.Services.AddDbContextPool<MessageContext>(opt => opt.UseNpgsql(
    config.GetConnectionString("MessageDb"),
    sql =>
    {
        sql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null);
        sql.MigrationsAssembly("Message-Backend");
    }));

builder.Services.AddIdentityCore<User>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.User.AllowedUserNameCharacters =
            "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789ąĄćĆęĘłŁńŃóÓśŚźŹżŻ";
        options.User.RequireUniqueEmail = true;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<MessageContext>();

// ---------- Authentication ----------
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JwtKeyProvider>((options, keys) =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = keys.ValidationKey,
            ValidateIssuer = true,
            ValidIssuer = keys.Options.Issuer,
            ValidateAudience = true,
            ValidAudience = keys.Options.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
        options.Events = new JwtBearerEvents
        {
            // The token lives in an HttpOnly cookie, not in the Authorization header.
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue(AuthCookie.Name, out var token))
                    context.Token = token;
                return Task.CompletedTask;
            },
            // Sliding session: when less than half of the lifetime is left, issue a fresh cookie.
            OnTokenValidated = context =>
            {
                if (context.Request.Path.StartsWithSegments("/ChatHub")) return Task.CompletedTask;
                var lifetime = TimeSpan.FromMinutes(keys.Options.MinutesBeforeExpiry);
                if (context.SecurityToken.ValidTo - DateTime.UtcNow > lifetime / 2) return Task.CompletedTask;

                var services = context.HttpContext.RequestServices;
                var principal = context.Principal!;
                var (token, expiresAt) = services.GetRequiredService<IAuthService>()
                    .GenerateToken(principal.GetUserId(), principal.GetUserName());
                services.GetRequiredService<AuthCookie>().Set(context.Response, token, expiresAt);
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();

// ---------- Rate limiting for login/register ----------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, token) =>
        new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Too many attempts. Please wait a minute and try again." }, token));
    options.AddPolicy(RateLimitPolicies.Auth, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

// ---------- Reverse proxy (Docker: nginx terminates TLS) ----------
var behindProxy = config.GetValue<bool>("ReverseProxy:Enabled");
if (behindProxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        // The API is only reachable inside the Docker network, from the nginx container.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<MessageContext>();
    await context.Database.MigrateAsync();
    // Nobody is connected right after a (re)start.
    await scope.ServiceProvider.GetRequiredService<IUserService>().ResetPresence();
}

if (behindProxy)
    app.UseForwardedHeaders();

app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    var status = exception switch
    {
        NotFoundException or UserNotInGroupException => StatusCodes.Status404NotFound,
        ForbiddenException => StatusCodes.Status403Forbidden,
        AuthenticationFailedException => StatusCodes.Status401Unauthorized,
        EntityAlreadyExistsException or UserAlreadyInGroupException => StatusCodes.Status409Conflict,
        InviteNotValidException or InvalidRequestException or EntityAlreadyDeleted => StatusCodes.Status400BadRequest,
        BadHttpRequestException bad => bad.StatusCode,
        _ => StatusCodes.Status500InternalServerError,
    };
    string message;
    if (status == StatusCodes.Status500InternalServerError)
    {
        app.Logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        message = "Something went wrong on the server. Please try again later.";
    }
    else
        message = exception?.Message ?? "Request failed";

    context.Response.StatusCode = status;
    await context.Response.WriteAsJsonAsync(new { error = message });
}));

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ChatHub>("/ChatHub", options => options.CloseOnAuthenticationExpiration = true);
app.MapHealthChecks("/health");

app.Run();
return 0;

/// <summary>Healthy when the database answers.</summary>
internal sealed class DatabaseHealthCheck(MessageContext context) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext _, CancellationToken token = default) =>
        await context.Database.CanConnectAsync(token)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Database is not reachable");
}

internal static class HealthProbe
{
    public static async Task<int> Run()
    {
        var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';')[0] ?? "8080";
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var response = await client.GetAsync($"http://localhost:{port}/health");
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch
        {
            return 1;
        }
    }
}
