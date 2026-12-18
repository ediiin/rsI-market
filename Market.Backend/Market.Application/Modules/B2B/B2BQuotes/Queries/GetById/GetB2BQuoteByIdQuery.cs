namespace Market.Application.Modules.B2B.B2BQuotes.Queries.GetById;

public sealed class GetB2BQuoteByIdQuery : IRequest<GetB2BQuoteByIdQueryDto>
{
    public int Id { get; set; }
}
