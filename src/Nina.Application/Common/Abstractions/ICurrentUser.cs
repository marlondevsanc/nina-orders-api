using Nina.Domain.Users;

namespace Nina.Application.Common.Abstractions;

/// <summary>
/// Usuario de la solicitud (FASE 1 §8.2). Aporta la identidad de auditoría
/// (created_by, changed_by, voided_by) y la información de autorización (D-17).
/// Se implementa en Infrastructure/FASE 6 a partir del token de autenticación;
/// en Application solo se consume el contrato.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Identidad que queda registrada en las columnas de auditoría.</summary>
    Guid UserId { get; }

    /// <summary>False cuando la solicitud no presenta token o la sesión no es válida.</summary>
    bool IsAuthenticated { get; }

    /// <summary>Rol de la sesión; <c>null</c> cuando no hay sesión (D-17, §11.1).</summary>
    UserRole? Role { get; }
}
