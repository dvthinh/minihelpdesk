using Xunit;

namespace MiniHelpdesk.IntegrationTests;

[CollectionDefinition("SqlServerIntegration")]
public class IntegrationTestCollection : ICollectionFixture<HelpdeskWebAppFactory>;
