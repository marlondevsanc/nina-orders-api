using Nina.Application.Clients.Dtos;
using Mediator;

namespace Nina.Application.Clients.Commands;

/// <summary>
/// Alta de cliente (§10.1). Los campos obligatorios los valida el agregado Client:
/// Application no duplica esas reglas.
/// </summary>
public sealed record CreateClientCommand(
    string Name,
    string Phone,
    string? Address,
    string? Notes) : ICommand<ClientDto>;
