namespace ECommerce.Domain.Enums.Notification;

public enum NotificationType
{
    // Security
    SecurityAlert,
    LoginFromNewDevice,
    PasswordChanged,

    // Products
    NewProduct,
    BackInStock,

    // Orders
    OrderPlaced,
    OrderShipped,
    OrderDelivered,
    OrderCancelled,

    // Promotions
    Promotion,

    // Order flow (appended after Promotion so stored numeric values do not change)
    PaymentSucceeded,
    PaymentFailed,
    ShipmentFailed,
    CartCouponRemoved,
    ReturnRequested,
    ReturnApproved,
    ReturnRejected,
    RefundProcessed
}
