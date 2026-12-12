namespace Market.Application.Modules.Catalog.Tags.Commands.Create;

/// <summary>
/// Creates a tag. Returns the id of the new tag.
/// </summary>
public sealed class CreateTagCommand: IRequest<int>
{
    public required string Name { get; set; }
}

