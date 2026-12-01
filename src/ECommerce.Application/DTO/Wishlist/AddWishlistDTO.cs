namespace ECommerce.Application.DTO.Wishlist;

/// <summary>
/// Add-to-wishlist request. The owner is the authenticated user from the JWT;
/// the client cannot set or override it.
/// </summary>
public class AddWishlistDTO
{
    public Guid ProductId { get; set; }
}
