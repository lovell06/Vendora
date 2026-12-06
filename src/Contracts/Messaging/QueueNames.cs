namespace Vendora.Contracts.Messaging;

public class QueueNames
{
    // public static string Main(string consumer, string source) => $"{consumer}.{source}-events";
    // public static string DeadLetter(string queue) => $"{queue}.dlq";

    public const string Cart = "cart.events";
    public const string Catalog = "catalog.events";
    public const string Identity = "identity.events";
    public const string Inventory = "inventory.events";
    public const string Ordering = "ordering.events";
}