using GrayMint.TlsCertificates.Test.Helper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GrayMint.TlsCertificates.Test.Tests;

[TestClass]
public class SetupTest : TestBase
{
    // a host's start, which checks the tables
    private async Task Start(TestTlsHost host)
    {
        foreach (var hostedService in host.Services.GetServices<IHostedService>().OfType<TlsCertificatesStartup>())
            await hostedService.StartAsync(TestCt);
    }

    [TestMethod]
    [EveryDatabase]
    public async Task Setup_makes_the_database_its_tables_and_their_version_any_number_of_times(
        TestDatabaseProvider provider)
    {
        await using var host = CreateEmptyTestTlsHost(provider);

        await host.Services.UseGrayMintTlsCertificates(TestCt);
        await host.Services.UseGrayMintTlsCertificates(TestCt);
        await Start(host);

        await using var dbContext = host.CreateDbContext();
        var metadata = await dbContext.Metadata.AsNoTracking().SingleAsync();
        Assert.AreEqual(TlsCertificatesSchema.Version, metadata.SchemaVersion);
    }

    [TestMethod]
    [EveryDatabase]
    public async Task Setup_puts_the_tables_beside_the_hosts_own(TestDatabaseProvider provider)
    {
        await using var host = CreateEmptyTestTlsHost(provider);
        await using var dbContext = host.CreateDbContext();
        await dbContext.GetService<IRelationalDatabaseCreator>().CreateAsync();
        await dbContext.Database.ExecuteSqlRawAsync("CREATE TABLE HostOrders (OrderId int PRIMARY KEY)");

        await host.Services.UseGrayMintTlsCertificates(TestCt);
        await Start(host);

        var hostRows = await dbContext.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM HostOrders")
            .SingleAsync();

        Assert.AreEqual(0, hostRows, "the host's table is left as it was");
    }

    [TestMethod]
    [EveryDatabase]
    public async Task Start_refuses_a_database_without_the_tables(TestDatabaseProvider provider)
    {
        await using var host = CreateEmptyTestTlsHost(provider);
        await using var dbContext = host.CreateDbContext();
        await dbContext.GetService<IRelationalDatabaseCreator>().CreateAsync();

        var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Start(host));
        Assert.Contains("UseGrayMintTlsCertificates", ex.Message);
    }

    [TestMethod]
    [EveryDatabase]
    public async Task Start_refuses_tables_of_another_version(TestDatabaseProvider provider)
    {
        await using var host = await CreateTestTlsHost(provider);
        await using var dbContext = host.CreateDbContext();
        await dbContext.Metadata.ExecuteUpdateAsync(x => x.SetProperty(y => y.SchemaVersion, 2));

        var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Start(host));
        Assert.Contains("of version 2", ex.Message);
    }

    [TestMethod]
    [EveryDatabase]
    public async Task Setup_refuses_some_of_the_tables_and_changes_nothing(TestDatabaseProvider provider)
    {
        await using var host = await CreateTestTlsHost(provider);
        await using var dbContext = host.CreateDbContext();
        await dbContext.Database.ExecuteSqlRawAsync(provider == TestDatabaseProvider.PostgreSql
            ? $"DROP TABLE {TlsCertificatesSchema.Name}.\"{TlsCertificatesSchema.AccountsTable}\""
            : $"DROP TABLE {TlsCertificatesSchema.Name}.[{TlsCertificatesSchema.AccountsTable}]");

        var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            host.Services.UseGrayMintTlsCertificates(TestCt));

        Assert.Contains("Only some", ex.Message);

        Assert.AreEqual(0, await dbContext.Certificates.CountAsync(), "the other tables are there still");
    }

    [TestMethod]
    [EveryDatabase]
    public async Task Start_refuses_a_host_that_registered_no_domains(TestDatabaseProvider provider)
    {
        await using var host = await CreateTestTlsHost(provider);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITlsCertificateProtector>(host.Protector);
        services.AddGrayMintTlsCertificates();
        // the provider that calls it is disposed before host
        // ReSharper disable once AccessToDisposedClosure
        services.AddGrayMintTlsCertificatesDb(options => host.UseDatabase(options));
        await using var serviceProvider = services.BuildServiceProvider();

        var startup = serviceProvider.GetServices<IHostedService>().OfType<TlsCertificatesStartup>().Single();
        var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => startup.StartAsync(TestCt));
        Assert.Contains(nameof(ITlsCertificateDomains), ex.Message);
    }
}
