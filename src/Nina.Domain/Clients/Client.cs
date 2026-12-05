using Nina.Domain.Common;

namespace Nina.Domain.Clients;

/// <summary>
/// Cliente: nombre, teléfono, dirección por defecto y observaciones (§6.1).
/// Sin borrado físico: se desactiva con <see cref="Deactivate"/> (§7.2).
/// Un cliente inactivo no puede usarse en pedidos nuevos (§5.2).
/// </summary>
public class Client
{
    private Client()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string? Address { get; private set; }

    public string? Notes { get; private set; }

    public bool IsActive { get; private set; }

    public static Client Create(string name, string phone, string? address = null, string? notes = null)
    {
        return new Client
        {
            Id = Guid.NewGuid(),
            Name = Guard.RequiredText(name, "client.name_required", "name"),
            Phone = Guard.RequiredText(phone, "client.phone_required", "phone"),
            Address = Normalize(address),
            Notes = Normalize(notes),
            IsActive = true,
        };
    }

    public void Update(string name, string phone, string? address = null, string? notes = null)
    {
        Name = Guard.RequiredText(name, "client.name_required", "name");
        Phone = Guard.RequiredText(phone, "client.phone_required", "phone");
        Address = Normalize(address);
        Notes = Normalize(notes);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Regla §5.2: un cliente inactivo no puede participar en pedidos nuevos.</summary>
    public void EnsureUsableForNewOrder()
    {
        if (!IsActive)
        {
            throw new OrderRuleException(
                "client.inactive",
                $"El cliente '{Name}' está inactivo y no puede usarse en pedidos nuevos.");
        }
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
