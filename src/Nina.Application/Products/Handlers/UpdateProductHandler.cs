using Nina.Application.Products.Commands;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Application.Common.Validation;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Handlers;

/// <summary>Edición de producto. Exige rol <c>Admin</c> (§12.2 de FASE 1).</summary>
public sealed class UpdateProductHandler(
    IProductRepository products,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateProductCommand, ProductDto>
{
    public async ValueTask<ProductDto> Handle(UpdateProductCommand command, CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();
        command.EnsureValid();

        var product = await products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException("product.not_found", $"No existe el producto {command.ProductId}.");

        product.Update(command.Name, command.UnitPrice, command.Description);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDto.From(product);
    }
}
