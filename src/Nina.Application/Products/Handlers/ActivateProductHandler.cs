using Nina.Application.Products.Commands;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Handlers;

/// <summary>
/// Reactivación de producto. Exige rol <c>Admin</c>: FASE 1 §11.1 limita a Operator la
/// <i>consulta</i> de productos y §12.2 da a Admin todas las mutaciones de producto;
/// reactivar es la operación inversa de <c>DeactivateProduct</c> (también Admin).
/// </summary>
public sealed class ActivateProductHandler(
    IProductRepository products,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ActivateProductCommand, ProductDto>
{
    public async ValueTask<ProductDto> Handle(ActivateProductCommand command, CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        command.EnsureValid();

        var product = await products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException("product.not_found", $"No existe el producto {command.ProductId}.");

        product.Activate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDto.From(product);
    }
}
