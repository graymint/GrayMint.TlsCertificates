using GrayMint.TlsCertificates.Test.Helper;

namespace GrayMint.TlsCertificates.Test;

// Every test class derives from it. A test takes its cancellation token here, once: the host it makes through these
// methods keeps the token and passes it on, so a test method names it only where it calls the module directly.
public abstract class TestBase
{
    public required TestContext TestContext { get; set; }

    protected CancellationToken TestCt => TestContext.CancellationToken;

    protected Task<TestTlsHost> CreateTestTlsHost(TestDatabaseProvider provider,
        Action<TlsCertificatesOptions>? configure = null, Action<TlsCertificateRenewalOptions>? configureRenewal = null,
        bool realAuthority = false)
    {
        return TestTlsHost.Create(provider, configure, configureRenewal, realAuthority, TestCt);
    }

    // only a name: a setup of the test's choice makes the database
    protected TestTlsHost CreateEmptyTestTlsHost(TestDatabaseProvider provider)
    {
        return TestTlsHost.CreateEmpty(provider, TestCt);
    }
}
