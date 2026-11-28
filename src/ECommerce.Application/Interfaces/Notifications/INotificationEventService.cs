namespace ECommerce.Application.Interfaces.Notifications;

public interface INotificationEventService
{
    Task NotifyBackInStockAsync(string userId, string productName, string? link = null);
    Task NotifyNewProductAsync(string userId, string productName, string? link = null);
    Task NotifySecurityAlertAsync(string userId, string? deviceInfo = null, string? link = null);
    Task NotifyOrderPlacedAsync(string userId, string orderNumber, decimal totalAmount, string? link = null);
    Task NotifyOrderShippedAsync(string userId, string orderNumber, string? link = null);
    Task NotifyOrderDeliveredAsync(string userId, string orderNumber, string? link = null);
    Task NotifyPasswordChangedAsync(string userId, string? link = null);
    Task NotifyLoginFromNewDeviceAsync(string userId, string deviceInfo, string? link = null);
    Task NotifyPromotionAsync(string userId, string promotionName, string? link = null);
    Task NotifyOrderCancelledAsync(string userId, string orderNumber, string? link = null);
    Task NotifyPaymentSucceededAsync(string userId, string orderNumber, decimal amount, string? link = null);
    Task NotifyPaymentFailedAsync(string userId, string orderNumber, bool expired, string? link = null);
    Task NotifyShipmentFailedAsync(string userId, string orderNumber, string? link = null);
    Task NotifyCartCouponRemovedAsync(string userId, string couponCode, string? link = null);
    Task NotifyReturnRequestedAsync(string userId, string returnNumber, string? link = null);
    Task NotifyReturnApprovedAsync(string userId, string returnNumber, string? link = null);
    Task NotifyReturnRejectedAsync(string userId, string returnNumber, string? reason, string? link = null);
    Task NotifyRefundProcessedAsync(string userId, string returnNumber, decimal amount, string? link = null);
}
