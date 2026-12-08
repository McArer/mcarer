using McArer.TestSupport;
using Microsoft.AspNetCore.Hosting;

namespace McArer.Identity.Tests;

public class IdentityFactory : ServiceFactory<Program>
{
    readonly string _privateKeyPath = Path.Combine(Path.GetTempPath(), $"mcarer-test-{Guid.NewGuid():N}.pem");

    public IdentityFactory(string connectionString) : base(connectionString)
    {
        File.WriteAllText(_privateKeyPath, TestJwt.PrivateKeyPem);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Jwt:PrivateKeyPath", _privateKeyPath);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) File.Delete(_privateKeyPath);
    }
}
