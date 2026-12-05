namespace Nina.Domain.Users;

/// <summary>
/// Roles mínimos viables (§11.1): Admin y Operator. Sin Viewer hasta necesidad real.
/// </summary>
public enum UserRole
{
    Admin = 0,
    Operator = 1,
}
