namespace Market.Application.Modules.Identity.UserAddresses.Commands.Delete;

public sealed class DeleteUserAddressCommand : IRequest<Unit>
{
    public required int Id { get; set; }
}
