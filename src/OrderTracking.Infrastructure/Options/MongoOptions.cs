namespace OrderTracking.Infrastructure.Options;

public sealed class MongoOptions
{
    public const string SectionName = "Mongo";

    public string? ConnectionString { get; set; }
    public string? Database { get; set; }
    public string OrdersCollection { get; set; } = "orderReadCache";
}
