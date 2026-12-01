using AutoMapper;
using ECommerce.Application.DTO.Wishlist;
using ECommerce.Application.Interfaces;
using ECommerce.Application.Services;
using ECommerce.Application.Specifications.Wishlists;
using ECommerce.Domain.Entities.Wishlists;
using ECommerce.Domain.Interfaces.Repositories;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Moq;

namespace ECommerce.UnitTests.Services;

public class WishlistServiceTests
{
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IMapper> _mapperMock;
    private readonly Mock<IValidator<AddWishlistDTO>> _addValidatorMock;
    private readonly IWishlistService _wishlistService;

    public WishlistServiceTests()
    {
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _mapperMock = new Mock<IMapper>();
        _addValidatorMock = new Mock<IValidator<AddWishlistDTO>>();
        _wishlistService = new WishlistService(
            _unitOfWorkMock.Object,
            _mapperMock.Object,
            _addValidatorMock.Object);
    }

    [Fact]
    public async Task GetWishlistByUserIdAsync_ShouldReturnMappedItems()
    {
        var items = new List<Wishlist> { new() { Id = TestGuid.FromInt(1), ProductId = TestGuid.FromInt(1), UserId = "user1" } };
        var itemDtos = new List<GetWishlistDTO> { new() { Id = TestGuid.FromInt(1), ProductId = TestGuid.FromInt(1), UserId = "user1" } };

        _unitOfWorkMock.Setup(u => u.GetRepository<Wishlist, Guid>().GetAllAsync(It.IsAny<WishlistsByUserSpecification>()))
            .ReturnsAsync(items);
        _mapperMock.Setup(m => m.Map<IEnumerable<GetWishlistDTO>>(items)).Returns(itemDtos);

        var result = await _wishlistService.GetWishlistByUserIdAsync("user1");

        result.Should().HaveCount(1);
    }

    [Fact]
    public async Task AddToWishlistAsync_WithValidData_ShouldAddItemOwnedByCaller()
    {
        var dto = new AddWishlistDTO { ProductId = TestGuid.FromInt(1) };
        var wishlist = new Wishlist { ProductId = TestGuid.FromInt(1) };

        _addValidatorMock.Setup(v => v.ValidateAsync(dto, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());
        _unitOfWorkMock.Setup(u => u.GetRepository<Wishlist, Guid>().ExistsAsync(
            It.IsAny<WishlistSpecification>()))
            .ReturnsAsync(false);
        _mapperMock.Setup(m => m.Map<Wishlist>(dto)).Returns(wishlist);
        _unitOfWorkMock.Setup(u => u.GetRepository<Wishlist, Guid>().AddAsync(It.IsAny<Wishlist>()))
            .Returns(Task.CompletedTask);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync()).ReturnsAsync(1);

        await _wishlistService.AddToWishlistAsync(dto, "user1");

        wishlist.UserId.Should().Be("user1");
        _unitOfWorkMock.Verify(u => u.GetRepository<Wishlist, Guid>().AddAsync(wishlist), Times.Once);
    }

    [Fact]
    public async Task AddToWishlistAsync_WhenAlreadyExists_ShouldThrowBusinessRuleException()
    {
        var dto = new AddWishlistDTO { ProductId = TestGuid.FromInt(1) };

        _addValidatorMock.Setup(v => v.ValidateAsync(dto, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());
        _unitOfWorkMock.Setup(u => u.GetRepository<Wishlist, Guid>().ExistsAsync(
            It.IsAny<WishlistSpecification>()))
            .ReturnsAsync(true);

        var act = () => _wishlistService.AddToWishlistAsync(dto, "user1");

        await act.Should().ThrowAsync<ECommerce.Domain.Exceptions.BusinessRuleException>();
    }

    [Fact]
    public async Task AddToWishlistAsync_WithInvalidData_ShouldThrowValidationException()
    {
        var dto = new AddWishlistDTO { ProductId = Guid.Empty };
        var failures = new List<ValidationFailure> { new("ProductId", "ProductId required") };

        _addValidatorMock.Setup(v => v.ValidateAsync(dto, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult(failures));

        var act = () => _wishlistService.AddToWishlistAsync(dto, "user1");

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task RemoveFromWishlistAsync_WhenExistsAndOwnedByCaller_ShouldRemoveItem()
    {
        var item = new Wishlist { Id = TestGuid.FromInt(1), UserId = "user1" };
        _unitOfWorkMock.Setup(u => u.GetRepository<Wishlist, Guid>().GetFirstOrDefaultAsync(It.IsAny<WishlistSpecification>()))
            .ReturnsAsync(item);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync()).ReturnsAsync(1);

        await _wishlistService.RemoveFromWishlistAsync(TestGuid.FromInt(1), "user1");

        _unitOfWorkMock.Verify(u => u.GetRepository<Wishlist, Guid>().Delete(item), Times.Once);
    }

    [Fact]
    public async Task RemoveFromWishlistAsync_WhenOwnedByAnotherUser_ShouldThrowKeyNotFoundAndNotDelete()
    {
        var item = new Wishlist { Id = TestGuid.FromInt(1), UserId = "victim" };
        _unitOfWorkMock.Setup(u => u.GetRepository<Wishlist, Guid>().GetFirstOrDefaultAsync(It.IsAny<WishlistSpecification>()))
            .ReturnsAsync(item);

        var act = () => _wishlistService.RemoveFromWishlistAsync(TestGuid.FromInt(1), "attacker");

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _unitOfWorkMock.Verify(u => u.GetRepository<Wishlist, Guid>().Delete(It.IsAny<Wishlist>()), Times.Never);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task RemoveFromWishlistAsync_WhenNotFound_ShouldThrowKeyNotFoundException()
    {
        _unitOfWorkMock.Setup(u => u.GetRepository<Wishlist, Guid>().GetFirstOrDefaultAsync(It.IsAny<WishlistSpecification>()))
            .ReturnsAsync((Wishlist?)null);

        var act = () => _wishlistService.RemoveFromWishlistAsync(TestGuid.FromInt(999), "user1");

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
}
