namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// Every integration test joins this collection, so they all share one ApiFactory and with it
// one SQL Server container. Tests in a collection run sequentially.
[CollectionDefinition("Api")]
public class ApiCollection : ICollectionFixture<ApiFactory>;
