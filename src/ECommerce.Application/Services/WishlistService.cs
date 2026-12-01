using ECommerce.Application.DTO.Wishlist;
using ECommerce.Domain.Entities.Wishlists;
using ECommerce.Domain.Interfaces.Repositories;
using ECommerce.Application.Specifications.Wishlists;

namespace ECommerce.Application.Services;

public class WishlistService : IWishlistService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IValidator<AddWishlistDTO> _addValidator;

    public WishlistService(IUnitOfWork unitOfWork, IMapper mapper, IValidator<AddWishlistDTO> addValidator)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _addValidator = addValidator;
    }

    public async Task<IEnumerable<GetWishlistDTO>> GetWishlistByUserIdAsync(string userId)
    {
        var spec = new WishlistsByUserSpecification(userId);
        var items = await _unitOfWork.GetRepository<Wishlist, Guid>().GetAllAsync(spec);
        return _mapper.Map<IEnumerable<GetWishlistDTO>>(items);
    }

    public async Task<GetWishlistDTO> AddToWishlistAsync(AddWishlistDTO dto, string userId)
    {
        var result = await _addValidator.ValidateAsync(dto);
        if (!result.IsValid) throw new ValidationException(result.Errors);

        var spec = new WishlistSpecification(dto.ProductId, userId);
        bool exists = await _unitOfWork.GetRepository<Wishlist, Guid>().ExistsAsync(spec);
        if (exists) throw new BusinessRuleException("Product already in wishlist.");

        var wishlist = _mapper.Map<Wishlist>(dto);
        wishlist.UserId = userId;
        await _unitOfWork.GetRepository<Wishlist, Guid>().AddAsync(wishlist);
        await _unitOfWork.SaveChangesAsync();
        return _mapper.Map<GetWishlistDTO>(wishlist);
    }

    public async Task RemoveFromWishlistAsync(Guid id, string userId)
    {
        var spec = new WishlistSpecification(id);
        var item = await _unitOfWork.GetRepository<Wishlist, Guid>().GetFirstOrDefaultAsync(spec);

        if (item is null || item.UserId != userId)
            throw new KeyNotFoundException($"Wishlist item with ID {id} not found.");

        _unitOfWork.GetRepository<Wishlist, Guid>().Delete(item);
        await _unitOfWork.SaveChangesAsync();
    }
}
