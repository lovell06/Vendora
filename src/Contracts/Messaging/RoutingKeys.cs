namespace Vendora.Contracts.Messaging;

public static class RoutingKeys
{
    public static class Catalog
    {
        public const string ProductCreated = "catalog.product-created";
        public const string ProductVariantAdded = "catalog.product-variant-added";
    }

    public static class Identity
    {
        public const string CustomerRegistered = "identity.customer-registered";
    }

    public static class Ordering
    {
        public const string OrderPlaced = "ordering.order-placed";
        public const string OrderConfirmed = "ordering.order-confirmed";
        public const string OrderCancelled = "ordering.order-cancelled";
        public const string OrderRejected = "ordering.order-rejected";
    }
}
