namespace Market.Application.Modules.Catalog.ProductCategories.Commands.Update;

public sealed class UpdateProductCategoryCommand : IRequest<Unit>
{
    [JsonIgnore]
    public int Id { get; set; }
    public required string Name { get; set; }
    public required bool IsEnabled { get; set; }

    /// <summary>
    /// Parent (main) category; null = this is a main category. (optional)
    /// </summary>
    public int? ParentCategoryId { get; set; }
}
