using AccountabilityInformationSystem.Api.Shared.Extensions;
using AccountabilityInformationSystem.Api.Middleware;
using AccountabilityInformationSystem.Api.Settings;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Wolverine;
using AccountabilityInformationSystem.Aspire.ServiceDefaults;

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
    .AddMapster()
    .AddWolverine();

WebApplication app = builder.Build();

app.MapDefaultEndpoints();
app.MapOpenApi();
app.MapScalarApiReference();
if (app.Environment.IsDevelopment())
{
    await app.ApplyMigrationAsync();
}

app.UseHttpsRedirection();
app.UseExceptionHandler();
app.UseCors(CorsOptions.PolicyName);
// CSRF (AIS-002): unsafe requests must come from the client's origin. Runs before authentication.
app.UseMiddleware<CsrfOriginValidationMiddleware>();
app.UseResponseCaching();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapControllers();
await app.RunAsync();
