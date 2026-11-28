using System.Globalization;
using ECommerce.Application.DTO.Notification;
using ECommerce.Application.Interfaces.Notifications;
using ECommerce.Domain.Enums.Notification;

namespace ECommerce.Application.Services.Notifications;

public class NotificationEventService : INotificationEventService
{
    private readonly INotificationService _notificationService;
    private readonly IUserNotificationPreferenceService _notificationPreferenceService;

    public NotificationEventService(
        INotificationService notificationService,
        IUserNotificationPreferenceService notificationPreferenceService)
    {
        _notificationService = notificationService;
        _notificationPreferenceService = notificationPreferenceService;
    }

    public async Task NotifyBackInStockAsync(string userId, string productName, string? link = null)
    {
        await SendIfEnabledAsync(
            userId,
            NotificationType.BackInStock,
            "Back in stock",
            $"{productName} is back in stock and ready to order.",
            link);
    }

    public async Task NotifyNewProductAsync(string userId, string productName, string? link = null)
    {
        await SendIfEnabledAsync(
            userId,
            NotificationType.NewProduct,
            "New product available",
            $"{productName} is now available in the store.",
            link);
    }

    public async Task NotifySecurityAlertAsync(string userId, string? deviceInfo = null, string? link = null)
    {
        var detail = string.IsNullOrWhiteSpace(deviceInfo)
            ? "A security event was detected on your account."
            : $"A security event was detected on your account from {deviceInfo}.";

        await SendIfEnabledAsync(
            userId,
            NotificationType.SecurityAlert,
            "Security alert",
            detail,
            link);
    }

    public async Task NotifyOrderPlacedAsync(string userId, string orderNumber, decimal totalAmount, string? link = null)
    {
        await SendIfEnabledAsync(
            userId,
            NotificationType.OrderPlaced,
            "Order placed",
            $"Your order #{orderNumber} for {totalAmount.ToString("C", CultureInfo.CurrentCulture)} has been placed successfully.",
            link, true);
    }

    public async Task NotifyOrderShippedAsync(string userId, string orderNumber, string? link = null)
    {
        await SendIfEnabledAsync(
            userId,
            NotificationType.OrderShipped,
            "Order shipped",
            $"Your order #{orderNumber} has been shipped and is on the way.",
            link, true);
    }

    public async Task NotifyOrderDeliveredAsync(string userId, string orderNumber, string? link = null)
    {
        await SendIfEnabledAsync(
            userId,
            NotificationType.OrderDelivered,
            "Order delivered",
            $"Your order #{orderNumber} has been delivered.",
            link, true);
    }

    public async Task NotifyPasswordChangedAsync(string userId, string? link = null)
    {
        await SendIfEnabledAsync(
            userId,
            NotificationType.PasswordChanged,
            "Password changed",
            "Your password was changed successfully. If this wasn’t you, secure your account immediately.",
            link);
    }

    public async Task NotifyLoginFromNewDeviceAsync(string userId, string deviceInfo, string? link = null)
    {
        await SendIfEnabledAsync(
            userId,
            NotificationType.LoginFromNewDevice,
            "New device login",
            $"We detected a sign-in from a new device: {deviceInfo}.",
            link);
    }

    public async Task NotifyPromotionAsync(string userId, string promotionName, string? link = null)
    {
        await SendIfEnabledAsync(
            userId,
            NotificationType.Promotion,
            "Special offer",
            $"A new promotion is available: {promotionName}.",
            link);
    }

    public async Task NotifyOrderCancelledAsync(string userId, string orderNumber, string? link = null)
    {
        await SendIfEnabledAsync(userId, NotificationType.OrderCancelled, "Order cancelled",
            $"Your order #{orderNumber} has been cancelled.", link, true);
    }

    public async Task NotifyPaymentSucceededAsync(string userId, string orderNumber, decimal amount, string? link = null)
    {
        await SendIfEnabledAsync(userId, NotificationType.PaymentSucceeded, "Payment received",
            $"We received your payment of {amount.ToString("C", CultureInfo.CurrentCulture)} for order #{orderNumber}.", link, true);
    }

    public async Task NotifyPaymentFailedAsync(string userId, string orderNumber, bool expired, string? link = null)
    {
        var detail = expired
            ? $"The payment session for order #{orderNumber} expired. No payment was taken."
            : $"The payment for order #{orderNumber} did not go through.";
        await SendIfEnabledAsync(userId, NotificationType.PaymentFailed, "Payment not completed", detail, link, true);
    }

    public async Task NotifyShipmentFailedAsync(string userId, string orderNumber, string? link = null)
    {
        await SendIfEnabledAsync(userId, NotificationType.ShipmentFailed, "Delivery problem",
            $"The delivery of your order #{orderNumber} could not be completed. We will arrange it again.", link, true);
    }

    public async Task NotifyCartCouponRemovedAsync(string userId, string couponCode, string? link = null)
    {
        await SendIfEnabledAsync(userId, NotificationType.CartCouponRemoved, "Coupon removed from your cart",
            $"Coupon {couponCode} no longer applies to your cart, so the discount was removed.", link, true);
    }

    public async Task NotifyReturnRequestedAsync(string userId, string returnNumber, string? link = null)
    {
        await SendIfEnabledAsync(userId, NotificationType.ReturnRequested, "Return request received",
            $"Your return request {returnNumber} was received and is waiting for review.", link, true);
    }

    public async Task NotifyReturnApprovedAsync(string userId, string returnNumber, string? link = null)
    {
        await SendIfEnabledAsync(userId, NotificationType.ReturnApproved, "Return approved",
            $"Your return request {returnNumber} was approved.", link, true);
    }

    public async Task NotifyReturnRejectedAsync(string userId, string returnNumber, string? reason, string? link = null)
    {
        var detail = string.IsNullOrWhiteSpace(reason)
            ? $"Your return request {returnNumber} was rejected."
            : $"Your return request {returnNumber} was rejected. Reason: {reason}";
        await SendIfEnabledAsync(userId, NotificationType.ReturnRejected, "Return rejected", detail, link, true);
    }

    public async Task NotifyRefundProcessedAsync(string userId, string returnNumber, decimal amount, string? link = null)
    {
        await SendIfEnabledAsync(userId, NotificationType.RefundProcessed, "Refund processed",
            $"A refund of {amount.ToString("C", CultureInfo.CurrentCulture)} was processed for return {returnNumber}.", link, true);
    }

    private async Task SendIfEnabledAsync(
        string userId,
        NotificationType type,
        string title,
        string message,
        string? link,
        bool sendWhenNoPreference = false)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User id is required.", nameof(userId));

        bool isEnabled;
        try
        {
            isEnabled = await _notificationPreferenceService.IsEnabledAsync(userId, type, NotificationChannel.InApp);
        }
        catch (NotFoundException) when (sendWhenNoPreference)
        {
            // Order-flow events work without a seeded preference row: no row means the
            // default (enabled). A row, once an admin creates one, is still honoured.
            isEnabled = true;
        }

        if (!isEnabled)
            return;

        await _notificationService.CreateAsync(new CreateNotificationDTO
        {
            UserId = userId,
            Type = type,
            Title = title,
            Message = message,
            Link = link
        });
    }
}
