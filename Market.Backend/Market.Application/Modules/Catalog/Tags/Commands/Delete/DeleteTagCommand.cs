namespace Market.Application.Modules.Catalog.Tags.Commands.Delete;

/// <summary>
/// Deletes a tag and removes it from all products (soft delete).
/// </summary>
public sealed class DeleteTagCommand : IRequest<Unit>
{
    public required int Id { get; set; }
}
