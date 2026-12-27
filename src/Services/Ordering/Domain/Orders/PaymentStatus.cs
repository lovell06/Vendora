namespace Vendora.Services.Ordering.Domain.Orders;

public enum PaymentStatus
{
    Unpaid,
    Paid,
    RefundPending,
    Refunded
}
