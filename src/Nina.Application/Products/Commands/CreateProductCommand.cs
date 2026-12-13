using Mediator;
using Nina.Application.Products.Dtos;

namespace Nina.Application.Products.Commands;

/// <summary>Alta de producto (§10.1). Precio y nombre los valida el agregado Product.</summary>
public sealed record CreateProductCommand(
    string Name,
    decimal UnitPrice,
    string? Description) : ICommand<ProductDto>;
