using Nina.Application.Common.Validation;
using Mediator;
using Nina.Application.Auth.Queries;
using Nina.Application.Abstractions;
using Nina.Application.Auth.Dtos;
using Nina.Application.Common.Exceptions;

namespace Nina.Application.Auth.Handlers;

public sealed class GetUserByIdHandler(IUserRepository users)
    : IQueryHandler<GetUserByIdQuery, UserDto>
{
    public async ValueTask<UserDto> Handle(GetUserByIdQuery query, CancellationToken cancellationToken)
    {
        query.EnsureValid();

        var user = await users.GetByIdAsync(query.UserId, cancellationToken)
            ?? throw new NotFoundException("user.not_found", $"No existe el usuario {query.UserId}.");

        return UserDto.From(user);
    }
}
