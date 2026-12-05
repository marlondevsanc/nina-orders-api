using Nina.Domain.Products;

namespace Nina.Domain.Orders;

/// <summary>Datos de entrada de una línea al crear un pedido: producto vigente + cantidad.</summary>
public sealed record OrderLineInput(Product Product, int Quantity);
