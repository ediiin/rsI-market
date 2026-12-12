namespace Market.Application.Modules.Catalog.Tags.Commands.Update;

public sealed class UpdateTagCommand: IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }
    public required string Name { get; set; }
}
