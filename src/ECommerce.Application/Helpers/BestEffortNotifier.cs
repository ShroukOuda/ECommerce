using ECommerce.Application.Interfaces.Notifications;

namespace ECommerce.Application.Helpers;

// Notifications are a side effect of an order-flow action that already succeeded.
// A notification problem (for example a missing user row) must never fail the
// action or hide its result from the caller, so errors are swallowed here.
internal static class BestEffortNotifier
{
    public static async Task TryAsync(INotificationEventService? notifications, Func<INotificationEventService, Task> send)
    {
        if (notifications is null) return;
        try
        {
            await send(notifications);
        }
        catch (Exception)
        {
            // Intentionally ignored: see the note above.
        }
    }
}
