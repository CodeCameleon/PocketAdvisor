using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PocketAdvisor.DbContexts;
using PocketAdvisor.DbContexts.Extensions;
using PocketAdvisor.DbContexts.Interfaces;
using PocketAdvisor.Entities;
using PocketAdvisor.Repositories.Extensions;
using PocketAdvisor.Requests.Users;
using PocketAdvisor.Services.Extensions;
using PocketAdvisor.WebApplication.Constants;
using PocketAdvisor.WebApplication.Extensions;
using PocketAdvisor.WebApplication.Middlewares;
using PocketAdvisor.WebApplication.Workers;

// Creates a new web application builder instance.
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Loads the application secrets from the secure store.
builder.AddPocketAdvisorSecrets();

// Reads the port that serves the metrics, so a missing setting stops the start right away.
int metricsPort = builder.Configuration.GetTelemetryMetricsPort();

// Adds the database context to the container.
builder.Services.AddPocketAdvisorDbContext(
    builder.Configuration.GetDefaultConnectionString()
);

// Adds the transaction manager to the container.
builder.Services.AddTransactionManager();

// Adds the repositories to the container.
builder.Services.AddRepositories();

// Adds the password hasher to the container.
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

// Adds the data seeder to the container.
builder.Services.AddDataSeeder();

// Adds the validators to the container.
builder.Services.AddValidatorsFromAssemblyContaining<CreateUserRequestValidator>();

// Adds the Resend client to the container.
builder.Services.AddResendClient(
    builder.Configuration.GetResendApiKey(),
    builder.Configuration.GetResendApiUrl()
);

// Adds the services to the container.
builder.Services.AddServices(builder.Configuration);

// Adds the background worker that keeps the exchange rates up to date to the container.
builder.Services.AddHostedService<ExchangeRateWorker>();

// Adds JWT Bearer authentication to the container.
builder.Services.AddPocketAdvisorAuthentication(
    builder.Configuration.GetJwtIssuer(),
    builder.Configuration.GetJwtAudience(),
    builder.Configuration.GetJwtSigningSecret()
);

// Adds the global CORS policy to the container.
builder.Services.AddPocketAdvisorCors(
    builder.Configuration.GetFrontendBaseUrl()
);

// Adds the rate limiter policies of the endpoints to the container.
builder.Services.AddPocketAdvisorRateLimiter(
    builder.Configuration.GetRateLimitingAuthenticationPermitLimit(),
    builder.Configuration.GetRateLimitingRefreshPermitLimit(),
    builder.Configuration.GetRateLimitingWindowSeconds()
);

// Adds the API controllers to the container.
builder.Services.AddControllers();

// Adds the Swagger services to the container in the development environment.
builder.Services.AddPocketAdvisorSwagger(builder.Environment);

// Adds the health checks to the container.
builder.Services.AddPocketAdvisorHealthChecks();

// Adds the metrics (OpenTelemetry, exported in the Prometheus format) to the container.
builder.Services.AddPocketAdvisorTelemetry();

// Builds the web application.
WebApplication app = builder.Build();

// Applies any pending migrations to the database, then seeds the test data in Development.
using (IServiceScope scope = app.Services.CreateScope())
{
    IServiceProvider serviceProvider = scope.ServiceProvider;
    PocketAdvisorDbContext context = serviceProvider.GetRequiredService<PocketAdvisorDbContext>();
    await context.Database.MigrateAsync();

    if (app.Environment.IsDevelopment())
    {
        IDataSeeder seeder = serviceProvider.GetRequiredService<IDataSeeder>();
        await seeder.SeedAsync();
    }
}

// Serves the metrics on the metrics port only. The metrics port serves nothing else,
// and its requests are neither logged nor counted as traffic of the API.
app.UsePocketAdvisorMetricsEndpoint(metricsPort);

// Adds the middleware that writes one structured log event for every request. It runs
// before the exception handling, so it logs the final status code, 500 included.
app.UseMiddleware<RequestLoggingMiddleware>();

// Adds the middleware for handling exceptions.
app.UseMiddleware<ExceptionHandlingMiddleware>();

// Adds the middleware for Swagger generation in the development environment.
app.UsePocketAdvisorSwagger();

// Adds the middleware for redirecting HTTP requests.
app.UseHttpsRedirection();

// Adds the middleware for the global CORS policy.
app.UseCors(CorsPolicyNames.Global);

// Adds the middleware for rate limiting.
app.UseRateLimiter();

// Adds the middleware for authentication.
app.UseAuthentication();

// Adds the middleware for authorization.
app.UseAuthorization();

// Adds the endpoints for controller actions.
app.MapControllers();

// Adds the endpoints for health checks.
app.MapPocketAdvisorHealthChecks();

// Starts the application.
app.Run();
