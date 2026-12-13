using Nina.Application.Products.Commands;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Handlers;

/// <summary>Baja de producto. Exige rol <c>Admin</c> (§12.2 de FASE 1).</summary>
public sealed class DeactivateProductHandler(
    IProductRepository products,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<DeactivateProductCommand, ProductDto>
{
    public async ValueTask<ProductDto> Handle(DeactivateProductCommand command, CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        command.EnsureValid();

        var product = await products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException("product.not_found", $"No existe el producto {command.ProductId}.");

        product.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDto.From(product);
    }
}
