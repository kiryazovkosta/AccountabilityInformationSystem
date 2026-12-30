using System.Dynamic;
using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Create;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Delete;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.GetAll;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.GetById;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Models;
using AccountabilityInformationSystem.Api.Shared.Services.DataShaping;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using AccountabilityInformationSystem.Api.Shared.Services.Sorting;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace AccountabilityInformationSystem.UnitTests.Handlers.Family;

public sealed class WarrantyRecordQueryExtensionsTests
{
    private static readonly WarrantyRecord[] Records =
    [
        new() { Id = "wr_1", OwnerId = "u_alice", Model = "TV" },
        new() { Id = "wr_2", OwnerId = "u_bob", Model = "Phone" },
        new() { Id = "wr_3", OwnerId = "u_alice", Model = "Laptop" },
        new() { Id = "wr_4", OwnerId = null, Model = "Legacy without owner" },
    ];

    [Fact]
    public void OwnedBy_ShouldReturnOnlyTheUsersRecords()
    {
        string[] ids = [.. Records.AsQueryable().OwnedBy("u_alice").Select(r => r.Id)];

        Assert.Equal(["wr_1", "wr_3"], ids);
    }

    [Fact]
    public void OwnedBy_ShouldReturnNothing_WhenUserOwnsNoRecords()
    {
        Assert.Empty(Records.AsQueryable().OwnedBy("u_carol"));
    }

    [Fact]
    public void OwnedBy_ShouldNeverReturnRecordsWithoutOwner()
    {
        Assert.DoesNotContain(
            Records.AsQueryable().OwnedBy("u_bob"),
            r => r.OwnerId is null);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void OwnedBy_ShouldThrow_WhenUserIdIsBlank(string userId)
    {
        Assert.Throws<ArgumentException>(() => Records.AsQueryable().OwnedBy(userId));
    }

    [Fact]
    public void OwnedBy_ShouldThrow_WhenUserIdIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => Records.AsQueryable().OwnedBy(null!));
    }
}

/// <summary>
/// Without a signed-in user every warranty record handler must stop before it reads the
/// database or touches stored files. The DbContext points at an unreachable server, and the
/// file storage throws, so any access would fail the test.
/// </summary>
public sealed class WarrantyRecordHandlersWithoutUserTests : IDisposable
{
    private readonly ApplicationDbContext _dbContext = new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=unreachable.invalid;Database=none;Connect Timeout=1")
            .Options);

    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly ThrowingFileStorage _fileStorage = new();

    private UserContext AnonymousUserContext() =>
        new(new HttpContextAccessor { HttpContext = new DefaultHttpContext() }, _dbContext, _cache);

    [Fact]
    public async Task GetById_ShouldReturnUnauthorized_WhenNoUserIsSignedIn()
    {
        GetWarrantyRecordRequestHandler handler = new(_dbContext, new DataShapingService(), _fileStorage, AnonymousUserContext());

        Result<ExpandoObject> result = await handler.Handle(new GetWarrantyRecordRequest("wr_1", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ResultFailureType.Unauthorized, result.FailureType);
    }

    [Fact]
    public async Task GetAll_ShouldReturnUnauthorized_WhenNoUserIsSignedIn()
    {
        SortMappingProvider sortMappingProvider = new([WarrantyRecordMappings.SortMapping]);
        GetWarrantyRecordsRequestHandler handler = new(_dbContext, sortMappingProvider, new DataShapingService(), AnonymousUserContext());

        Result<PaginationResponse<ExpandoObject>> result = await handler.Handle(new GetWarrantyRecordsRequest(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ResultFailureType.Unauthorized, result.FailureType);
    }

    [Fact]
    public async Task Delete_ShouldReturnUnauthorized_WhenNoUserIsSignedIn()
    {
        DeleteWarrantyRecordRequestHandler handler = new(_dbContext, _fileStorage, AnonymousUserContext(), NullLogger<DeleteWarrantyRecordRequestHandler>.Instance);

        Result result = await handler.Handle(new DeleteWarrantyRecordRequest("wr_1"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ResultFailureType.Unauthorized, result.FailureType);
    }

    [Fact]
    public async Task Create_ShouldReturnUnauthorized_WhenNoUserIsSignedIn()
    {
        CreateWarrantyRecordRequestHandler handler = new(_dbContext, AnonymousUserContext(), _fileStorage, Microsoft.Extensions.Options.Options.Create(new UserLimitsOptions()), NullLogger<CreateWarrantyRecordRequestHandler>.Instance);

        Result<WarrantyRecordResponse> result = await handler.Handle(
            new CreateWarrantyRecordRequest
            {
                WarrantyBrandId = "wb_1",
                Model = "TV",
                PurchaseDate = new DateOnly(2025, 1, 1),
                Duration = 24
            },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ResultFailureType.Unauthorized, result.FailureType);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _cache.Dispose();
    }

    private sealed class ThrowingFileStorage : IFileStorage
    {
        public Task<string> UploadAsync(Stream content, string fileName, string contentType, bool isPrivate, CancellationToken cancellationToken)
            => throw new InvalidOperationException("File storage must not be used without a signed-in user.");

        public Uri GetReadUrl(string blobName, bool isPrivate)
            => throw new InvalidOperationException("File storage must not be used without a signed-in user.");

        public Task DeleteAsync(string blobName, bool isPrivate, CancellationToken cancellationToken)
            => throw new InvalidOperationException("File storage must not be used without a signed-in user.");

        public Task<StorageFile?> UploadAsStorageFileAsync(IFormFile? file, string username, bool isPrivate = true, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("File storage must not be used without a signed-in user.");
    }
}
