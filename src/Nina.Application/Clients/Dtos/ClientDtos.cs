using Nina.Domain.Clients;

namespace Nina.Application.Clients.Dtos;

/// <summary>DTO de cliente: nunca se expone el agregado como contrato de respuesta.</summary>
public sealed record ClientDto(
    Guid ClientId,
    string Name,
    string Phone,
    string? Address,
    string? Notes,
    bool IsActive)
{
    public static ClientDto From(Client client) =>
        new(client.Id, client.Name, client.Phone, client.Address, client.Notes, client.IsActive);
}
