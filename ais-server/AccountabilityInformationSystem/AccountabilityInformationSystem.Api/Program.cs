using AccountabilityInformationSystem.Api.Middleware;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.Api.Shared.Extensions;
using AccountabilityInformationSystem.Api.Shared.RateLimiting;
using AccountabilityInformationSystem.Api.Shared.Services.Clocking;
using AccountabilityInformationSystem.Aspire.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Wolverine;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder
    .AddServiceDefaults()
    .AddApiServices()
    .AddValidators()
    .AddErrorHandling()
    .AddDatabase()
    .AddObservability()
    .AddApplicationServices()
    .AddAuthenticationServices()
    .AddAzureBlobFilesStorage()
    .AddCorsPolicy()
    .AddTransportSecurity()
    .AddAuthRateLimiting()
    .AddMapster()
    .AddWolverine();

WebApplication app = builder.Build();
app.UseBusinessClockForWarranties();
app.LogRuntimeVersion();
app.WarnAboutUnsafeConnectionString(DatabasesConstants.ApplicationDatabase);

// Rate limits (AIS-004) partition by client IP, so take it from the App Service front end first.
app.UseClientAddressFromProxy();
app.UseStrictTransportSecurity();
app.MapDefaultEndpoints();
if (OpenApiExposure.IsEnabled(app.Configuration, app.Environment))
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

if (app.Environment.IsDevelopment())
{
    await app.ApplyMigrationAsync();
}

app.UseHttpsRedirection();
app.UseExceptionHandler();
app.UseCors(CorsOptions.PolicyName);
// CSRF (AIS-002): unsafe requests must come from the client's origin. Runs before authentication.
app.UseMiddleware<CsrfOriginValidationMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<UserWriteLimitMiddleware>();
app.UseAntiforgery();
app.MapControllers();
await app.RunAsync();
