using ECommerce.Application.Interfaces.Notifications;
using ECommerce.Application.Helpers;
using AutoMapper;
using ECommerce.Application.Interfaces.Services;
using FluentValidation;
using ECommerce.Application.DTO.Coupon;
using ECommerce.Application.DTO.Order;
using ECommerce.Application.Interfaces;
using ECommerce.Application.Specifications.Carts;
using ECommerce.Application.Specifications.Orders;
using ECommerce.Application.Specifications.Coupons;
using ECommerce.Application.Specifications.Products;
using ECommerce.Domain.Entities.Carts;
using ECommerce.Domain.Entities.Coupons;
using ECommerce.Domain.Entities.Orders;
using ECommerce.Domain.Entities.Products;
using ECommerce.Domain.Enums.Cart;
using ECommerce.Domain.Enums.Inventory;
using ECommerce.Domain.Enums.Order;
using ECommerce.Domain.Enums.Product;
using ECommerce.Domain.Interfaces.Repositories;

namespace ECommerce.Application.Services;

public class OrderService : IOrderService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IValidator<CreateOrderDTO> _createValidator;
    private readonly ICouponService _couponService;
    private readonly INotificationEventService? _notifications;
    private readonly ICheckoutCurrencyProvider _currencyProvider;

    public OrderService(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IValidator<CreateOrderDTO> createValidator,
        ICouponService couponService,
        ICheckoutCurrencyProvider currencyProvider,
        INotificationEventService? notifications = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _createValidator = createValidator;
        _couponService = couponService;
        _currencyProvider = currencyProvider;
        _notifications = notifications;
    }

    // =========================================================
    // CUSTOMER
    // =========================================================

    public async Task<IEnumerable<GetOrderDTO>> GetMyOrdersAsync(
        string userId)
    {
        var specification =
            new OrdersByUserSpecification(userId);

        var orders =
            await _unitOfWork
                .GetRepository<Order, Guid>()
                .GetAllAsync(specification);

        return _mapper.Map<IEnumerable<GetOrderDTO>>(orders);
    }

    public async Task<GetOrderDTO> GetMyOrderByIdAsync(
        Guid orderId,
        string userId)
    {
        var specification =
            new OrderByUserSpecification(
                orderId,
                userId);

        var order =
            await _unitOfWork
                .GetRepository<Order, Guid>()
                .GetFirstOrDefaultAsync(specification);

        if (order is null)
        {
            throw new KeyNotFoundException(
                $"Order with ID {orderId} not found.");
        }

        return _mapper.Map<GetOrderDTO>(order);
    }

    public async Task<GetOrderDTO> CreateOrderAsync(
        string userId,
        CreateOrderDTO dto)
    {
        var validationResult =
            await _createValidator.ValidateAsync(dto);

        if (!validationResult.IsValid)
        {
            throw new ValidationException(
                validationResult.Errors);
        }

        // Currency is server-owned. The legacy DTO field cannot select or relabel prices.
        var currency = _currencyProvider.Currency;

        // Checkout converts the cart: items, quantities and
        // prices all come from the server-side cart and catalog,
        // never from client-supplied order lines.
        var cart = await _unitOfWork
            .GetRepository<Cart, Guid>()
            .GetFirstOrDefaultAsync(
                new CartDetailsSpecification(dto.CartId));

        if (cart is null || cart.UserId != userId)
        {
            throw new KeyNotFoundException(
                $"Cart with ID {dto.CartId} not found.");
        }

        if (cart.Status != CartStatus.Active ||
            cart.ExpiresAt <= DateTime.UtcNow)
        {
            throw new BusinessRuleException(
                "Cart is no longer active.");
        }

        if (cart.CartItems.Count == 0)
        {
            throw new BusinessRuleException(
                "Cannot checkout an empty cart.");
        }

        foreach (var addressId in new[] { dto.ShippingAddressId, dto.BillingAddressId }.Where(id => id.HasValue).Distinct())
        {
            var address = await _unitOfWork.GetRepository<ECommerce.Domain.Entities.Users.Address, Guid>().GetByIdAsync(addressId!.Value);
            if (address is null || address.UserId != userId)
                throw new NotFoundException("The selected address was not found for this customer.");
        }

        var order = new Order
        {
            // Generated here so the coupon usage can reference
            // the order before it is saved.
            Id = Guid.NewGuid(),

            UserId = userId,

            OrderNumber =
                $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}-" +
                $"{Guid.NewGuid().ToString()[..4].ToUpper()}",

            OrderType = OrderType.Standard,

            OrderStatus = OrderStatus.Pending,

            Currency = currency,

            ShippingAddressId = dto.ShippingAddressId,

            BillingAddressId = dto.BillingAddressId
        };

        var variantRepository =
            _unitOfWork.GetRepository<ProductVariant, Guid>();

        foreach (var cartItem in cart.CartItems)
        {
            if (cartItem.Quantity <= 0)
                throw new BadRequestException("Order quantities must be positive.");
            // Trusted server-side pricing: catalog values only.
            var product = await _unitOfWork
                .GetRepository<Product, Guid>()
                .GetByIdAsync(cartItem.ProductId);

            if (product is null ||
                product.Status != ProductStatus.Published)
            {
                throw new ArgumentException(
                    $"Product {cartItem.ProductId} is not available.");
            }

            ProductVariant? variant = null;
            if (cartItem.VariantId.HasValue)
            {
                variant = await variantRepository.GetFirstOrDefaultAsync(new ProductVariantSpecification(cartItem.VariantId.Value));
                if (variant is null || variant.ProductId != product.Id || variant.Status != ProductVariantStatus.Active)
                    throw new ArgumentException("Choose an active variant belonging to this product.");
            }
            else if (await variantRepository.ExistsAsync(new ProductVariantsByProductSpecification(product.Id)))
                throw new BadRequestException("This product has variants. Choose a variant.");

            var available = variant?.StockQuantity ?? product.StockQuantity;
            if (available < cartItem.Quantity)
                throw new ArgumentException("Insufficient stock for the selected product or variant.");
            var unitPrice = (product.IsOnSale ? product.SalePrice : product.BasePrice) + (variant?.PriceAdjustment ?? 0m);
            order.OrderItems.Add(new OrderItem
            {
                ProductId = product.Id, ProductVariantId = variant?.Id, ProductName = product.Name,
                VariantName = variant?.VariantName ?? string.Empty, VariantAttributes = variant?.Attributes,
                Quantity = cartItem.Quantity, UnitPrice = unitPrice, TotalPrice = unitPrice * cartItem.Quantity
            });
            if (variant is not null)
            {
                variant.StockQuantity -= cartItem.Quantity;
                if (variant.StockQuantity == 0) variant.StockStatus = StockStatus.OutOfStock;
                variantRepository.Update(variant);
            }
            else
            {
                product.StockQuantity -= cartItem.Quantity;
                if (product.StockQuantity == 0) product.StockStatus = StockStatus.OutOfStock;
                _unitOfWork.GetRepository<Product, Guid>().Update(product);
            }
        }

        order.SubTotal =
            order.OrderItems.Sum(oi => oi.TotalPrice);

        // No tax or shipping rules are configured anywhere in
        // the project yet, so both default to zero until real
        // rules are provided. Placeholders, not legal/tax
        // determinations.
        order.TaxAmount = 0m;
        order.ShippingCost = 0m;

        // An applied cart discount must be verifiable end to
        // end: revalidate the recorded coupon under the current
        // coupon rules against the live cart, then record the
        // usage. An unverifiable discount rejects checkout
        // rather than silently charging the undiscounted total.
        decimal discount = 0m;

        if (cart.DiscountAmount > 0)
        {
            if (string.IsNullOrWhiteSpace(cart.CouponCode))
            {
                throw new BusinessRuleException(
                    "The cart has a discount that cannot be verified. Re-apply the coupon before checkout.");
            }

            // Eligibility and discount are both measured on the
            // order's own subtotal (catalog prices at order time),
            // never on the cart's stored price snapshot.
            var couponResult =
                await _couponService.ValidateCouponForSubtotalAsync(
                    userId,
                    cart.Id,
                    cart.CouponCode,
                    order.SubTotal);

            var coupon = await _unitOfWork
                .GetRepository<Coupon, Guid>()
                .GetFirstOrDefaultAsync(
                    new CouponByCodeSpecification(cart.CouponCode));

            if (coupon is null)
            {
                throw new BusinessRuleException(
                    "The coupon applied to this cart no longer exists. Re-apply a valid coupon before checkout.");
            }

            discount = Math.Min(
                couponResult.DiscountAmount,
                order.SubTotal);

            coupon.UsedCount += 1;
            _unitOfWork
                .GetRepository<Coupon, Guid>()
                .Update(coupon);

            order.CouponCode = coupon.Code;

            await _unitOfWork
                .GetRepository<CouponUsage, Guid>()
                .AddAsync(new CouponUsage
                {
                    CouponId = coupon.Id,
                    OrderId = order.Id,
                    UserId = userId,
                    DiscountAmount = discount
                });
        }

        order.DiscountAmount = discount;

        order.TotalAmount = Math.Max(
                0m,
                order.SubTotal - discount)
            + order.TaxAmount
            + order.ShippingCost;

        // Consuming the cart prevents replaying it into a
        // second order.
        cart.Status = CartStatus.Converted;
        _unitOfWork.GetRepository<Cart, Guid>().Update(cart);

        order.OrderStatusHistories.Add(
            new OrderStatusHistory
            {
                OrderStatus = OrderStatus.Pending,
                Source = "Customer",
                CreatedBy = userId,
                Reason = "Order placed"
            });

        await _unitOfWork
            .GetRepository<Order, Guid>()
            .AddAsync(order);

        await _unitOfWork.SaveChangesAsync();

        await BestEffortNotifier.TryAsync(_notifications,
            n => n.NotifyOrderPlacedAsync(userId, order.OrderNumber, order.TotalAmount));

        return _mapper.Map<GetOrderDTO>(order);
    }

    public async Task CancelOrderAsync(
        Guid orderId,
        string userId)
    {
        var specification =
            new OrderByUserSpecification(
                orderId,
                userId);

        var order =
            await _unitOfWork
                .GetRepository<Order, Guid>()
                .GetFirstOrDefaultAsync(specification);

        if (order is null)
        {
            throw new KeyNotFoundException(
                $"Order with ID {orderId} not found.");
        }

        if (order.OrderStatus != OrderStatus.Pending)
        {
            throw new BusinessRuleException(
                "Only pending orders can be cancelled.");
        }

        order.OrderStatus = OrderStatus.Cancelled;

        order.OrderStatusHistories.Add(
            new OrderStatusHistory
            {
                OrderStatus = OrderStatus.Cancelled,
                Source = "Customer",
                CreatedBy = userId,
                Reason = "Cancelled by customer"
            });

        await RestockOrderAsync(order);
        await ReleaseCouponAsync(order);

        _unitOfWork
            .GetRepository<Order, Guid>()
            .Update(order);

        await _unitOfWork.SaveChangesAsync();

        await BestEffortNotifier.TryAsync(_notifications,
            n => n.NotifyOrderCancelledAsync(userId, order.OrderNumber));
    }

    // A cancelled order never consumed its coupon: give the use back so the
    // coupon limit and the customer's per-user limit are not lost by mistake.
    // The order keeps CouponCode/DiscountAmount as a record of what was applied.
    private async Task ReleaseCouponAsync(Order order)
    {
        var usageRepository = _unitOfWork.GetRepository<CouponUsage, Guid>();
        var usages = await usageRepository.GetAllAsync(new CouponUsagesByOrderSpecification(order.Id));
        if (usages.Count == 0) return;

        var couponRepository = _unitOfWork.GetRepository<Coupon, Guid>();
        foreach (var usage in usages)
        {
            var coupon = await couponRepository.GetByIdAsync(usage.CouponId);
            if (coupon is not null)
            {
                coupon.UsedCount = Math.Max(0, coupon.UsedCount - 1);
                couponRepository.Update(coupon);
            }
        }
        usageRepository.DeleteRange(usages);
    }

    // Restores the variant stock reserved at placement. Only
    // called when an order transitions into Cancelled.
    private async Task RestockOrderAsync(Order order)
    {
        var variantRepository =
            _unitOfWork.GetRepository<ProductVariant, Guid>();

        foreach (var item in order.OrderItems)
        {
            if (item.ProductVariantId.HasValue)
            {
                var variant = await variantRepository.GetFirstOrDefaultAsync(new ProductVariantSpecification(item.ProductVariantId.Value));
                if (variant is null) throw new NotFoundException("Reserved product variant no longer exists.");
                variant.StockQuantity = checked(variant.StockQuantity + item.Quantity);
                if (variant.StockQuantity > 0) variant.StockStatus = StockStatus.InStock;
                variantRepository.Update(variant);
            }
            else
            {
                var repo = _unitOfWork.GetRepository<Product, Guid>();
                var product = await repo.GetByIdAsync(item.ProductId);
                if (product is null) throw new NotFoundException("Reserved product no longer exists.");
                product.StockQuantity = checked(product.StockQuantity + item.Quantity);
                if (product.StockQuantity > 0) product.StockStatus = StockStatus.InStock;
                repo.Update(product);
            }
        }
    }

    // =========================================================
    // ADMIN
    // =========================================================

    public async Task<IEnumerable<GetAdminOrderDTO>>
        GetAllOrdersAsync()
    {
        var orders =
            await _unitOfWork
                .GetRepository<Order, Guid>()
                .GetAllAsync();

        return _mapper.Map<IEnumerable<GetAdminOrderDTO>>(
            orders);
    }

    public async Task<GetAdminOrderDTO> GetOrderByIdAsync(
        Guid orderId)
    {
        var specification =
            new OrderDetailsSpecification(orderId);

        var order =
            await _unitOfWork
                .GetRepository<Order, Guid>()
                .GetFirstOrDefaultAsync(specification);

        if (order is null)
        {
            throw new KeyNotFoundException(
                $"Order with ID {orderId} not found.");
        }

        return _mapper.Map<GetAdminOrderDTO>(order);
    }

    public async Task<GetAdminOrderDTO>
        UpdateOrderStatusAsync(
            Guid orderId,
            UpdateOrderStatusDTO dto,
            string? changedBy = null)
    {
        var specification =
            new OrderDetailsSpecification(orderId);

        var order =
            await _unitOfWork
                .GetRepository<Order, Guid>()
                .GetFirstOrDefaultAsync(specification);

        if (order is null)
        {
            throw new KeyNotFoundException(
                $"Order with ID {orderId} not found.");
        }

        if (!Enum.TryParse<OrderStatus>(
                dto.OrderStatus,
                true,
                out var newStatus) || !Enum.IsDefined(newStatus))
        {
            throw new ArgumentException(
                $"Invalid order status: {dto.OrderStatus}");
        }

        if (order.OrderStatus == newStatus)
        {
            return _mapper.Map<GetAdminOrderDTO>(order);
        }

        // Admin owns only the fulfillment decision. Shipment progress and delivery
        // belong to the shipment; Delivered is set by the shipment, not typed here.
        // Orders already stored in an old shipping-style status can still be closed as Delivered.
        var allowed = order.OrderStatus switch
        {
            OrderStatus.Pending => newStatus is OrderStatus.Confirmed or OrderStatus.Cancelled or OrderStatus.OnHold,
            OrderStatus.Confirmed => newStatus is OrderStatus.Processing or OrderStatus.OnHold or OrderStatus.Cancelled,
            OrderStatus.Processing => newStatus is OrderStatus.OnHold or OrderStatus.Cancelled,
            OrderStatus.ReadyForShipping or OrderStatus.PartiallyShipped or OrderStatus.Shipped or OrderStatus.OutForDelivery
                => newStatus == OrderStatus.Delivered && order.Shippings.Count == 0,
            OrderStatus.OnHold => newStatus is OrderStatus.Pending or OrderStatus.Cancelled
                || (newStatus == OrderStatus.Processing && order.Payments.Any(p => p.Status == ECommerce.Domain.Enums.Payment.PaymentStatus.Paid)),
            _ => false
        };
        if (!allowed)
            throw new BadRequestException("This order status transition is not allowed.");
        if (newStatus == OrderStatus.Confirmed && !order.Payments.Any(p => p.Status == ECommerce.Domain.Enums.Payment.PaymentStatus.Paid))
            throw new BadRequestException("An order cannot be confirmed before successful payment.");
        if (newStatus is OrderStatus.Cancelled or OrderStatus.OnHold
            && order.Shippings.Any(sh => sh.Status != ECommerce.Domain.Enums.Shipping.ShippingStatus.Failed))
            throw new ConflictException("This order already has a shipment. Resolve the shipment first.");
        if (newStatus == OrderStatus.Cancelled)
        {
            // Ordinary admin cancellation must not release reserved stock while money is still Paid.
            // Manual review/refund is a separate operational decision, not a status override here.
            if (order.Payments.Any(p => p.Status == ECommerce.Domain.Enums.Payment.PaymentStatus.Paid))
                throw new ConflictException("A paid order requires manual review before cancellation. No cancellation or refund has been performed.");
            await RestockOrderAsync(order);
            await ReleaseCouponAsync(order);
        }

        if (dto.Reason is { Length: > 500 })
            throw new BadRequestException("Reason cannot be longer than 500 characters.");

        order.OrderStatus = newStatus;

        order.OrderStatusHistories.Add(
            new OrderStatusHistory
            {
                OrderStatus = newStatus,
                Source = "Admin",
                CreatedBy = changedBy,
                Reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim()
            });

        _unitOfWork
            .GetRepository<Order, Guid>()
            .Update(order);

        await _unitOfWork.SaveChangesAsync();

        if (newStatus == OrderStatus.Cancelled)
            await BestEffortNotifier.TryAsync(_notifications,
                n => n.NotifyOrderCancelledAsync(order.UserId, order.OrderNumber));

        return _mapper.Map<GetAdminOrderDTO>(order);
    }
}
