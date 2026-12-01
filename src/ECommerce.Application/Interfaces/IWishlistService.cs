using ECommerce.Application.DTO.Wishlist;

namespace ECommerce.Application.Interfaces;

public interface IWishlistService
{
    Task<IEnumerable<GetWishlistDTO>> GetWishlistByUserIdAsync(string userId);
    Task<GetWishlistDTO> AddToWishlistAsync(AddWishlistDTO dto, string userId);
    Task RemoveFromWishlistAsync(Guid id, string userId);
}
