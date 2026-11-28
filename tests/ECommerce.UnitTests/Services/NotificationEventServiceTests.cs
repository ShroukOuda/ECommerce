using ECommerce.Application.DTO.Notification;
using ECommerce.Application.Interfaces.Notifications;
using ECommerce.Application.Services.Notifications;
using ECommerce.Domain.Enums.Notification;
using FluentAssertions;
using Moq;

namespace ECommerce.UnitTests.Services;

public class NotificationEventServiceTests
{
    private readonly Mock<INotificationService> _notificationServiceMock;
    private readonly Mock<INotificationPreferenceService> _preferenceServiceMock;
    private readonly NotificationEventService _service;

    public NotificationEventServiceTests()
    {
        _notificationServiceMock = new Mock<INotificationService>();
        _preferenceServiceMock = new Mock<INotificationPreferenceService>();
        _service = new NotificationEventService(_notificationServiceMock.Object, _preferenceServiceMock.Object);
    }

    [Fact]
    public async Task NotifyNewProductAsync_WhenEnabled_ShouldCreateNotification()
    {
        _preferenceServiceMock.Setup(p => p.IsEnabledAsync("user-1", NotificationType.NewProduct, NotificationChannel.InApp)).ReturnsAsync(true);
        _notificationServiceMock.Setup(n => n.CreateAsync(It.IsAny<CreateNotificationDTO>())).ReturnsAsync(new NotificationDTO());

        await _service.NotifyNewProductAsync("user-1", "Gaming Laptop");

        _notificationServiceMock.Verify(n => n.CreateAsync(It.Is<CreateNotificationDTO>(dto =>
            dto.UserId == "user-1" &&
            dto.Type == NotificationType.NewProduct &&
            dto.Title == "New product available")), Times.Once);
    }

    [Fact]
    public async Task NotifySecurityAlertAsync_WhenDisabled_ShouldNotCreateNotification()
    {
        _preferenceServiceMock.Setup(p => p.IsEnabledAsync("user-1", NotificationType.SecurityAlert, NotificationChannel.InApp)).ReturnsAsync(false);

        await _service.NotifySecurityAlertAsync("user-1", "Chrome on Windows");

        _notificationServiceMock.Verify(n => n.CreateAsync(It.IsAny<CreateNotificationDTO>()), Times.Never);
    }

    [Fact]
    public async Task OrderFlowEvent_WithoutPreferenceRow_StillCreatesNotification()
    {
        _preferenceServiceMock.Setup(p => p.IsEnabledAsync("user-1", NotificationType.PaymentSucceeded, NotificationChannel.InApp))
            .ThrowsAsync(new ECommerce.Domain.Exceptions.NotFoundException("no preference row"));
        _notificationServiceMock.Setup(n => n.CreateAsync(It.IsAny<CreateNotificationDTO>())).ReturnsAsync(new NotificationDTO());

        await _service.NotifyPaymentSucceededAsync("user-1", "ORD-1", 10m);

        _notificationServiceMock.Verify(n => n.CreateAsync(It.Is<CreateNotificationDTO>(dto =>
            dto.Type == NotificationType.PaymentSucceeded && dto.UserId == "user-1")), Times.Once);
    }

    [Fact]
    public async Task OrderFlowEvent_WhenUserTurnedItOff_ShouldNotCreateNotification()
    {
        _preferenceServiceMock.Setup(p => p.IsEnabledAsync("user-1", NotificationType.OrderCancelled, NotificationChannel.InApp)).ReturnsAsync(false);

        await _service.NotifyOrderCancelledAsync("user-1", "ORD-1");

        _notificationServiceMock.Verify(n => n.CreateAsync(It.IsAny<CreateNotificationDTO>()), Times.Never);
    }

    [Fact]
    public async Task SecurityAlert_WithoutPreferenceRow_StillFailsAsBefore()
    {
        _preferenceServiceMock.Setup(p => p.IsEnabledAsync("user-1", NotificationType.SecurityAlert, NotificationChannel.InApp))
            .ThrowsAsync(new ECommerce.Domain.Exceptions.NotFoundException("no preference row"));

        var act = () => _service.NotifySecurityAlertAsync("user-1");

        await act.Should().ThrowAsync<ECommerce.Domain.Exceptions.NotFoundException>();
    }

    [Fact]
    public void NewNotificationTypes_KeepExistingNumericValues()
    {
        ((int)NotificationType.Promotion).Should().Be(9);
        ((int)NotificationType.PaymentSucceeded).Should().Be(10);
    }
}
