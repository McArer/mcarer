using McArer.TestSupport;

namespace McArer.Identity.Tests;

public class IdentityFactory(string connectionString) : ServiceFactory<Program>(connectionString);
