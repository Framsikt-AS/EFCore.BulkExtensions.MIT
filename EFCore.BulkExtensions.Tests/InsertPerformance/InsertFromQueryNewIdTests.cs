using EFCore.BulkExtensions.SqlAdapters;
using EFCore.BulkExtensions.Tests.BulkInsertOrUpdate;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Xunit;

namespace EFCore.BulkExtensions.Tests.InsertPerformance;

/// <summary>
/// InsertFromQuery with <see cref="InsertFromQueryFunctions.NewId"/>: every property assigned it gets a new id of its own on every row,
/// where the properties assigned <c>Guid.NewGuid()</c> share the row's one value, as before.
/// </summary>
public class InsertFromQueryNewIdTests : IClassFixture<InsertFromQueryNewIdTests.DatabaseFixture>, IAssemblyFixture<DbAssemblyFixture>
{
    private const int TenantId = 100;

    private readonly DatabaseFixture _dbFixture;

    public InsertFromQueryNewIdTests(DatabaseFixture dbFixture)
    {
        _dbFixture = dbFixture;
    }

    public class DatabaseFixture : BulkDbTestsFixture<InsertPerformanceContext>
    {
        protected override string DbName => nameof(InsertFromQueryNewIdTests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewId_GivesEveryPropertyAssignedIt_ItsOwnValue_OnEveryRow(bool isAsync)
    {
        using var db = await CreateContextAsync();
        var details = await SeedDetailsAsync(db);
        var query = db.QueryDetails.Where(d => d.TenantId == TenantId);
        Expression<Func<QueryDetail, QueryTransDetail>> selector = d => new QueryTransDetail
        {
            PkId = InsertFromQueryFunctions.NewId(),
            TransId = InsertFromQueryFunctions.NewId(),
            ParentTransId = InsertFromQueryFunctions.NewId(), // a nullable property
            DetailId = d.Id,
            Amount = d.Amount,
        };

        int inserted = isAsync ? await query.InsertFromQueryAsync(selector) : query.InsertFromQuery(selector);

        var expected = details.Where(a => a.TenantId == TenantId).ToList();
        var rows = await db.QueryTransDetails.AsNoTracking().ToListAsync();
        Assert.Equal(expected.Count, inserted);
        Assert.Equal(expected.Select(a => (a.Id, a.Amount)).OrderBy(a => a), rows.Select(a => (a.DetailId, a.Amount)).OrderBy(a => a));
        Assert.All(rows, a =>
        {
            Assert.NotNull(a.ParentTransId);
            Assert.DoesNotContain(Guid.Empty, new[] { a.PkId, a.TransId, a.ParentTransId!.Value });
            Assert.Equal(3, new[] { a.PkId, a.TransId, a.ParentTransId.Value }.Distinct().Count());
        });
        var ids = rows.SelectMany(a => new[] { a.PkId, a.TransId, a.ParentTransId!.Value }).ToList();
        Assert.Equal(3 * rows.Count, ids.Distinct().Count()); // no row shares one with another row either
    }

    [Fact]
    public async Task GuidNewGuid_StillGivesEveryPropertyAssignedIt_TheRowsOneValue()
    {
        using var db = await CreateContextAsync();
        var details = await SeedDetailsAsync(db);

        // EF Core projects Guid.NewGuid() once, so the three properties share its column
        int inserted = await db.QueryDetails.Where(d => d.TenantId == TenantId).InsertFromQueryAsync(d => new QueryTransDetail
        {
            PkId = Guid.NewGuid(),
            TransId = Guid.NewGuid(),
            ParentTransId = Guid.NewGuid(),
            DetailId = d.Id,
            Amount = d.Amount,
        });

        var rows = await db.QueryTransDetails.AsNoTracking().ToListAsync();
        Assert.Equal(details.Count(a => a.TenantId == TenantId), inserted);
        Assert.Equal(inserted, rows.Count);
        Assert.All(rows, a => Assert.Equal((a.PkId, (Guid?)a.PkId), (a.TransId, a.ParentTransId)));
        Assert.Equal(rows.Count, rows.Select(a => a.PkId).Distinct().Count()); // still a new value on every row
    }

    [Fact]
    public async Task NewId_AndGuidNewGuid_InOneSelector_EachKeepTheirOwnBehaviour()
    {
        using var db = await CreateContextAsync();
        await SeedDetailsAsync(db);

        await db.QueryDetails.Where(d => d.TenantId == TenantId).InsertFromQueryAsync(d => new QueryTransDetail
        {
            PkId = InsertFromQueryFunctions.NewId(),
            TransId = Guid.NewGuid(),
            ParentTransId = Guid.NewGuid(),
            DetailId = d.Id,
            Amount = d.Amount,
        });

        var rows = await db.QueryTransDetails.AsNoTracking().ToListAsync();
        Assert.NotEmpty(rows);
        Assert.All(rows, a => Assert.Equal(a.TransId, a.ParentTransId));
        Assert.All(rows, a => Assert.NotEqual(a.PkId, a.TransId));
        Assert.Equal(2 * rows.Count, rows.SelectMany(a => new[] { a.PkId, a.TransId }).Distinct().Count());
    }

    [Fact]
    public async Task NewId_WithAnOutputTable_GivesTheInsertedAndTheOutputRowsTheirOwnIds()
    {
        using var db = await CreateContextAsync();
        var details = await SeedDetailsAsync(db);

        int inserted = await db.QueryDetails.Where(d => d.TenantId == TenantId).InsertFromQueryAsync(
            d => new QueryTransDetail
            {
                PkId = InsertFromQueryFunctions.NewId(),
                TransId = InsertFromQueryFunctions.NewId(),
                ParentTransId = InsertFromQueryFunctions.NewId(),
                DetailId = d.Id,
                Amount = d.Amount,
            },
            (d, row) => new QueryTransDetailLog { LogId = InsertFromQueryFunctions.NewId(), TransDetailId = row.PkId, DetailId = d.Id });

        var rows = await db.QueryTransDetails.AsNoTracking().ToDictionaryAsync(a => a.PkId);
        var logs = await db.QueryTransDetailLogs.AsNoTracking().ToListAsync();
        Assert.Equal(details.Count(a => a.TenantId == TenantId), inserted);
        Assert.Equal((inserted, inserted), (rows.Count, logs.Count));
        Assert.All(logs, log => Assert.Equal(rows[log.TransDetailId].DetailId, log.DetailId)); // the inserted row's NEWID() reaches the output
        var ids = rows.Values.SelectMany(a => new[] { a.PkId, a.TransId, a.ParentTransId!.Value }).Concat(logs.Select(a => a.LogId)).ToList();
        Assert.Equal(4 * inserted, ids.Distinct().Count());
    }

    [Fact]
    public async Task NewId_AnywhereButAsAPropertysValue_OrOnAConvertedProperty_IsRejected()
    {
        using var db = await CreateContextAsync();
        await SeedDetailsAsync(db);
        var details = db.QueryDetails.Where(d => d.TenantId == TenantId);

        // part of another value
        await Assert.ThrowsAsync<NotSupportedException>(() => details.InsertFromQueryAsync(
            d => new QueryTransDetail { PkId = d.Id > 0 ? InsertFromQueryFunctions.NewId() : Guid.Empty, DetailId = d.Id }));
        // in the query
        await Assert.ThrowsAsync<NotSupportedException>(() => details.Select(d => new { Id = InsertFromQueryFunctions.NewId(), d.Amount })
                                                                     .InsertFromQueryAsync(x => new QueryTransDetail { PkId = x.Id, Amount = x.Amount }));
        // a property with a value converter: NEWID() would be inserted without the conversion
        await Assert.ThrowsAsync<NotSupportedException>(() => details.InsertFromQueryAsync(
            d => new QueryTransDetail { PkId = InsertFromQueryFunctions.NewId(), ExternalId = InsertFromQueryFunctions.NewId(), DetailId = d.Id }));
        // part of another value of an output row
        await Assert.ThrowsAsync<NotSupportedException>(() => details.InsertFromQueryAsync(
            d => new QueryTransDetail { PkId = InsertFromQueryFunctions.NewId(), DetailId = d.Id },
            (d, row) => new QueryTransDetailLog { LogId = d.Id > 0 ? InsertFromQueryFunctions.NewId() : Guid.Empty, TransDetailId = row.PkId }));
        // run on the client
        Assert.Throws<InvalidOperationException>(() => InsertFromQueryFunctions.NewId());

        Assert.Equal((0, 0), (await db.QueryTransDetails.CountAsync(), await db.QueryTransDetailLogs.CountAsync()));
    }

    [Fact]
    public void NewId_OnOtherProviders_FailsAsInsertFromQueryDoesThere()
    {
        var options = ContextUtil.GetOptions<SimpleBulkTestsContext>(DbServerType.SQLite, databaseName: nameof(InsertFromQueryNewIdTests));
        using var db = new SimpleBulkTestsContext(options);

        var plain = Assert.Throws<NotSupportedException>(() => db.SimpleItems.InsertFromQuery(a => new SimpleItem { Name = a.Name, BulkIdentifier = a.BulkIdentifier }));
        var marked = Assert.Throws<NotSupportedException>(() => db.SimpleItems.InsertFromQuery(
            a => new SimpleItem { Name = a.Name, BulkIdentifier = InsertFromQueryFunctions.NewId(), GuidProperty = InsertFromQueryFunctions.NewId() }));
        var markedWithOutput = Assert.Throws<NotSupportedException>(() => db.SimpleItems.InsertFromQuery(
            a => new SimpleItem { Name = a.Name, BulkIdentifier = InsertFromQueryFunctions.NewId() },
            (a, item) => new SimpleItem { Name = item.Name, BulkIdentifier = InsertFromQueryFunctions.NewId() }));

        Assert.Contains("SQL Server", plain.Message);
        Assert.Equal(plain.Message, marked.Message);
        Assert.Equal(plain.Message, markedWithOutput.Message);
    }

    private async Task<InsertPerformanceContext> CreateContextAsync()
    {
        _dbFixture.GetDb(DbServerType.SQLServer).Dispose(); // creates the database once
        var db = new InsertPerformanceContext(ContextUtil.GetOptions<InsertPerformanceContext>(DbServerType.SQLServer, databaseName: nameof(InsertFromQueryNewIdTests)));
        await Task.CompletedTask;
        return db;
    }

    private static async Task<List<QueryDetail>> SeedDetailsAsync(InsertPerformanceContext db)
    {
        await db.Database.ExecuteSqlRawAsync("DELETE FROM [QueryTransDetailLogs]; DELETE FROM [QueryTransDetails]; DELETE FROM [QueryDetails];");
        var details = Enumerable.Range(0, 300).Select(i => new QueryDetail
        {
            TenantId = i % 10 == 9 ? 1 : TenantId, // some of another tenant
            AccountCode = (3000 + i % 4).ToString(),
            DepartmentCode = "D" + i % 3,
            Description = "line " + i,
            Year = 2026,
            Period = 1 + i % 3,
            Amount = i * 1.25m,
            Updated = new DateTime(2026, 11, 1).AddMinutes(i),
        }).ToList();

        await db.BulkInsertAsync(details, new BulkConfig { SetOutputIdentity = true });
        return details;
    }
}
