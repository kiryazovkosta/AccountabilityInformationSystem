using System.Reflection;
using AccountabilityInformationSystem.Api.Domain.Entities;
using AccountabilityInformationSystem.Api.Domain.Entities.Excise;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Domain.Entities.Flow;
using AccountabilityInformationSystem.Api.Features.Administration.Users.Shared;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.ApCodes.Create;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.BrandNames.Create;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.CnCodes.Create;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.Create;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.CreateBatch;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Shared;
using AccountabilityInformationSystem.Api.Features.Flow.Ikunks.Shared;
using AccountabilityInformationSystem.Api.Features.Flow.MeasurementPoints.Shared;
using AccountabilityInformationSystem.Api.Features.Flow.MeasurementPointsData.Shared;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;
using AccountabilityInformationSystem.Api.Features.ProductTypes.Shared;
using AccountabilityInformationSystem.Api.Features.Warehouses.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Infrastructure.Data.Identity;
using AccountabilityInformationSystem.Api.Interceptors;
using AccountabilityInformationSystem.Api.Middleware;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.Api.Shared.Services.Clocking;
using AccountabilityInformationSystem.Api.Shared.Services.CurrentUserAccessing;
using AccountabilityInformationSystem.Api.Shared.Services.DataProtecting;
using AccountabilityInformationSystem.Api.Shared.Services.DataShaping;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using AccountabilityInformationSystem.Api.Shared.Services.Linking;
using AccountabilityInformationSystem.Api.Shared.Services.Messaging;
using AccountabilityInformationSystem.Api.Shared.Services.SecurityLogging;
using AccountabilityInformationSystem.Api.Shared.Services.Seeding;
using AccountabilityInformationSystem.Api.Shared.Services.Sorting;
using AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using Asp.Versioning;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Azure.Storage.Blobs;
using FluentValidation;
using JasperFx.CodeGeneration.Model;
using Mapster;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Options;
using Newtonsoft.Json.Serialization;
using Wolverine;

namespace AccountabilityInformationSystem.Api.Shared.Extensions;

public static class WebApplicationBuilderExtensions
{
    public static WebApplicationBuilder AddApiServices(this WebApplicationBuilder builder)
    {

        builder.Services
            .AddControllers(options =>
            {
                options.ReturnHttpNotAcceptable = true;
            })
            .AddNewtonsoftJson(options =>
            {
                options.SerializerSettings.ContractResolver = new CamelCasePropertyNamesContractResolver();
            });

        builder.Services.Configure<MvcOptions>(options =>
        {
            NewtonsoftJsonOutputFormatter formatter = options.OutputFormatters
                .OfType<NewtonsoftJsonOutputFormatter>()
                .First();
            formatter.SupportedMediaTypes.Add(CustomMediaTypeNames.Application.HateoasJson);
            formatter.SupportedMediaTypes.Add(CustomMediaTypeNames.Application.JsonV1);
            formatter.SupportedMediaTypes.Add(CustomMediaTypeNames.Application.JsonV2);
            formatter.SupportedMediaTypes.Add(CustomMediaTypeNames.Application.HateoasJsonV1);
            formatter.SupportedMediaTypes.Add(CustomMediaTypeNames.Application.HateoasJsonV2);

        });

        builder.Services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1);
                options.ReportApiVersions = true;
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ApiVersionSelector = new DefaultApiVersionSelector(options);
                options.ApiVersionReader = ApiVersionReader.Combine(
                    new UrlSegmentApiVersionReader(),
                    new MediaTypeApiVersionReader(),
                    new MediaTypeApiVersionReaderBuilder()
                        .Template("application/vnd.ais.hateoas.{version}+json")
                        .Build());
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'V";
                options.SubstituteApiVersionInUrl = true;
            });

        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
        });

        builder.Services.AddAntiforgery(options =>
        {
            options.Cookie.Name = ".AspNetCore.Antiforgery.AIS";
            options.Cookie.HttpOnly = true;
            options.Cookie.IsEssential = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.None;
            options.Cookie.Extensions.Add(PartitionedCookie.Attribute);
            options.Cookie.Path = "/";
            options.HeaderName = "X-XSRF-TOKEN";
        });

        return builder;
    }

    public static WebApplicationBuilder AddValidators(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatorsFromAssemblyContaining<Program>(includeInternalTypes: true);

        // Register generic batch validators for excise nomenclatures
        builder.Services.AddScoped<IValidator<CreateExciseNomenclatureBatchRequest<CreateApCodeNomenclatureRequest>>,
            CreateExciseNomenclatureBatchRequestValidator<CreateApCodeNomenclatureRequest>>();

        builder.Services.AddScoped<IValidator<CreateExciseNomenclatureBatchRequest<CreateCnCodeNomenclatureRequest>>,
            CreateExciseNomenclatureBatchRequestValidator<CreateCnCodeNomenclatureRequest>>();

        builder.Services.AddScoped<IValidator<CreateExciseNomenclatureBatchRequest<CreateBrandNameNomenclatureRequest>>,
            CreateExciseNomenclatureBatchRequestValidator<CreateBrandNameNomenclatureRequest>>();

        return builder;
    }

    public static WebApplicationBuilder AddErrorHandling(this WebApplicationBuilder builder)
    {
        builder.Services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = (context) =>
            {
                context.ProblemDetails.Extensions.TryAdd("requestId", context.HttpContext.TraceIdentifier);
            };
        });
        builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
        builder.Services.AddExceptionHandler<UniqueConstraintExceptionHandler>();
        builder.Services.AddExceptionHandler<DatabaseUnavailableExceptionHandler>();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

        return builder;
    }

    public static WebApplicationBuilder AddDatabase(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<SaveAuditableEntityInterceptor>();

        builder.AddSqlServerDbContext<ApplicationDbContext>(
            DatabasesConstants.ApplicationDatabase,
            configureDbContextOptions: options =>
            {
                options.UseSqlServer(sqlOptions =>
                    sqlOptions.MigrationsHistoryTable(HistoryRepository.DefaultTableName, SchemasConstants.Application));
            });

        builder.Services.ConfigureDbContext<ApplicationDbContext>((serviceProvider, options) =>
            options.AddInterceptors(serviceProvider.GetRequiredService<SaveAuditableEntityInterceptor>()));

        builder.AddSqlServerDbContext<ApplicationIdentityDbContext>(
            DatabasesConstants.ApplicationDatabase,
            configureDbContextOptions: options =>
            {
                options.UseSqlServer(sqlOptions =>
                    sqlOptions.MigrationsHistoryTable(HistoryRepository.DefaultTableName, SchemasConstants.Identity));
            });

        return builder;
    }

    public static WebApplicationBuilder AddObservability(this WebApplicationBuilder builder)
    {
        // OpenTelemetry tracing, metrics and logging are configured by AddServiceDefaults().
        if (builder.Environment.IsProduction())
        {
            builder.Services.AddOpenTelemetry().UseAzureMonitor();
        }

        return builder;
    }

    public static WebApplicationBuilder AddApplicationServices(this WebApplicationBuilder builder)
    {
        builder.Services.AddTransient<SortMappingProvider>();
        builder.Services
            .AddSingleton<ISortMappingDefinition, SortMappingDefinition<MeasurementPointResponse, MeasurementPoint>>(_ =>
                MeasurementPointMappings.SortMapping);
        builder.Services
            .AddSingleton<ISortMappingDefinition, SortMappingDefinition<WarehouseResponse, Warehouse>>(_ =>
                WarehouseMappings.SortMapping);
        builder.Services
            .AddSingleton<ISortMappingDefinition, SortMappingDefinition<IkunkResponse, Ikunk>>(_ =>
                IkunkMappings.SortMapping);
        builder.Services
            .AddSingleton<ISortMappingDefinition, SortMappingDefinition<MeasurementPointDataListResponse, MeasurementPointData>>(_ =>
                MeasurementPointDataMappings.SortMapping);
        builder.Services
            .AddSingleton<ISortMappingDefinition, SortMappingDefinition<ProductTypeResponse, ProductType>>(_ =>
                ProductTypeMappings.SortMapping);

        builder.Services
            .AddSingleton<ISortMappingDefinition, SortMappingDefinition<ExciseNomenclatureResponse, ApCode>>(_ =>
                ExciseNomenclatureMappings.SortMappingApCode);

        builder.Services
            .AddSingleton<ISortMappingDefinition, SortMappingDefinition<ExciseNomenclatureResponse, BrandName>>(_ =>
                ExciseNomenclatureMappings.SortMappingBrandName);

        builder.Services
            .AddSingleton<ISortMappingDefinition, SortMappingDefinition<ExciseNomenclatureResponse, CnCode>>(_ =>
                ExciseNomenclatureMappings.SortMappingCnCode);

        builder.Services
            .AddSingleton<ISortMappingDefinition, SortMappingDefinition<WarrantyRecordListResponse, WarrantyRecord>>(_ =>
                WarrantyRecordMappings.SortMapping);

        builder.Services.AddTransient<DataShapingService>();

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddTransient<LinkService>();
        builder.Services.AddTransient<MeasuringPointLinkService>();
        builder.Services.AddTransient<MeasuringPointDataLinkService>();

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddBusinessClock(builder.Configuration);
        builder.Services.AddTransient<TokenProvider>();

        builder.Services.AddMemoryCache();
        builder.Services.AddScoped<UserContext>();
        builder.Services.AddSingleton<CurrentUserAccessor>();


        builder.Services.Configure<SeedingOptions>(builder.Configuration.GetSection(SeedingOptions.SectionName));
        builder.Services.AddHostedService<ApplicationSeedingService>();

        builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
        if (builder.Environment.IsProduction())
        {
            builder.Services.AddScoped<IEmailSender, BrevoSmtpEmailSender>();
        }
        else
        {
            builder.Services.AddScoped<IEmailSender, MailKitEmailSender>();
        }

        builder.Services.Configure<FrontendOptions>(builder.Configuration.GetSection(FrontendOptions.SectionName));
        builder.Services.AddTransient<EmailConfirmationService>();
        builder.Services.AddTransient<PasswordResetEmailService>();
        builder.Services.AddScoped<IEmailJobProcessor, EmailJobProcessor>();
        builder.Services.AddSingleton<EmailQueue>();
        builder.Services.AddHostedService<EmailQueueWorker>();
        builder.Services.AddSingleton<SecurityLog>();
        builder.Services.AddScoped<AccessSessions>();
        builder.Services.AddScoped<AccountAdministration>();
        builder.Services
            .AddOptions<UserLimitsOptions>()
            .BindConfiguration(UserLimitsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return builder;
    }

    public static WebApplicationBuilder AddAuthenticationServices(this WebApplicationBuilder builder)
    {
        // AIS-007: keep the key ring in the database. It encrypts the stored authenticator secrets, so losing it
        // (new app, slot swap, container) would lock every 2FA user out. Keys from the old file-system folder are
        // copied in on first use.
        builder.Services.AddDataProtection()
            .SetApplicationName(ApplicationConstants.ApplicationName)
            .PersistKeysToDbContext<ApplicationIdentityDbContext>();
        string? legacyKeysDirectory = DataProtectionKeyStore.ResolveLegacyDirectory(builder.Configuration, Environment.GetEnvironmentVariable);
        if (legacyKeysDirectory is not null && Directory.Exists(legacyKeysDirectory))
        {
            builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(services =>
                new ConfigureOptions<KeyManagementOptions>(options =>
                {
                    ILoggerFactory loggerFactory = services.GetRequiredService<ILoggerFactory>();
                    options.XmlRepository = new LegacyKeyImportingXmlRepository(
                        options.XmlRepository!,
                        new FileSystemXmlRepository(new DirectoryInfo(legacyKeysDirectory), loggerFactory),
                        loggerFactory.CreateLogger<LegacyKeyImportingXmlRepository>());
                }));
        }

        AuthProtectionOptions authProtection =
            builder.Configuration.GetSection(AuthProtectionOptions.SectionName).Get<AuthProtectionOptions>() ?? new AuthProtectionOptions();

        builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
        {
            options.SignIn.RequireConfirmedEmail = true;

            // AIS-004: lock the account after repeated wrong passwords or codes.
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = authProtection.MaxFailedAccessAttempts;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(authProtection.LockoutMinutes);

            PasswordPolicy.Apply(options.Password);
            
        })
            .AddEntityFrameworkStores<ApplicationIdentityDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<SingleUseAuthenticatorTokenProvider>(TokenOptions.DefaultAuthenticatorProvider)
            .AddUserStore<EncryptedUserStore<IdentityUser>>();

        // AIS-048: wrong settings stop the start with a message that names them, instead of breaking the first login.
        builder.Services
            .AddOptions<JwtAuthOptions>()
            .BindConfiguration(JwtAuthOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        JwtAuthOptions jwtAuthOptions = builder.Configuration.GetSection(JwtAuthOptions.SectionName).Get<JwtAuthOptions>()
            ?? throw new InvalidOperationException("The Jwt settings (Issuer, Audience, Key) are missing.");

        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = AccessTokenValidation.CreateParameters(jwtAuthOptions);

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        context.Request.Cookies.TryGetValue("accessToken", out string? accessToken);
                        if (!string.IsNullOrEmpty(accessToken))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = AccessTokenValidation.RequireActiveSessionAsync
                };
            });

        builder.Services.AddAuthorization();

        return builder;
    }

    public static WebApplicationBuilder AddCorsPolicy(this WebApplicationBuilder builder)
    {
        CorsOptions corsOptions = builder.Configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>()!;
        // Also read by CsrfOriginValidationMiddleware: the same origins may send state-changing requests.
        builder.Services.Configure<CorsOptions>(builder.Configuration.GetSection(CorsOptions.SectionName));

        builder.Services.AddCors(options =>
        {
            options.AddPolicy(CorsOptions.PolicyName, policy =>
            {
                policy
                    .WithOrigins(corsOptions.AllowedOrigins)
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowCredentials();
            });
        });

        return builder;
    }

    public static WebApplicationBuilder AddMapster(this WebApplicationBuilder builder)
    {
        TypeAdapterConfig config = TypeAdapterConfig.GlobalSettings;
        config.Scan(Assembly.GetExecutingAssembly());
        return builder;
    }

    public static WebApplicationBuilder AddWolverine(this WebApplicationBuilder builder)
    {
        builder.Host
            .UseWolverine(opts =>
             {
                 opts.Durability.Mode = DurabilityMode.MediatorOnly;
                 opts.InvokeTracing = InvokeTracingMode.Full;
                 opts.UseRuntimeCompilation();
                 opts.ServiceLocationPolicy = ServiceLocationPolicy.AllowedButWarn;
                 opts.Discovery
                     .IncludeAssembly(typeof(Program).Assembly);
             }, ExtensionDiscovery.ManualOnly);
        return builder;
    }

    public static WebApplicationBuilder AddAzureBlobFilesStorage(this WebApplicationBuilder builder)
    {
        builder.Services
            .AddOptions<AzureStorageOptions>()
            .BindConfiguration(AzureStorageOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();


        builder.Services.AddSingleton(sp =>
        {
            AzureStorageOptions options = sp.GetRequiredService<IOptions<AzureStorageOptions>>().Value;
            string connectionString = builder.Configuration.GetConnectionString("blobs")
                ?? options.ConnectionString
                ?? throw new InvalidOperationException("Azure Storage connection string is not configured.");
            return new BlobServiceClient(connectionString);
        });
        builder.Services.AddSingleton<IFileStorage, AzureBlobFileStorage>();
        return builder;
    }
}
