using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Queries.GetById;

public sealed class GetOrderByIdQueryDto
{
    public required int Id { get; init; }
    public required string ReferenceNumber { get; init; }
    public required GetByIdOrderQueryDtoUser User { get; init; }
    public required DateTime OrderedAtUtc { get; set; }
    public required DateTime? PaidAtUtc { get; set; }
    public required OrderStatusType Status { get; set; }
    public required decimal TotalAmount { get; set; }
    public required string? Note { get; set; }

    /// <summary>1 = courier, 2 = store pickup, null = an old order without a delivery.</summary>
    public required DeliveryMethodType? DeliveryMethod { get; set; }

    /// <summary>Already included in <see cref="TotalAmount"/>.</summary>
    public required decimal DeliveryPrice { get; set; }

    /// <summary>Address at the time of order, or null when the order is not delivered by a courier.</summary>
    public required GetByIdOrderQueryDtoAddress? DeliveryAddress { get; set; }

    /// <summary>B2B quote the order was made from, or null for a normal order.</summary>
    public required int? B2BQuoteId { get; set; }

    /// <summary>Null only for orders from the time before payments.</summary>
    public required GetByIdOrderQueryDtoPayment? Payment { get; set; }

    public required List<GetByIdOrderQueryDtoItem> Items { get; set; }

    /// <summary>All statuses of the order, oldest first.</summary>
    public required List<GetByIdOrderQueryDtoStatus> StatusHistory { get; set; }

}
public sealed class GetByIdOrderQueryDtoUser
{
    public required string UserFirstname { get; set; }
    public required string UserLastname { get; set; }
    public required string? UserAddress { get; set; }
    public required string? UserCity { get; set; }
}

public sealed class GetByIdOrderQueryDtoAddress
{
    public required string RecipientName { get; set; }
    public required string? Phone { get; set; }
    public required string Street { get; set; }
    public required string City { get; set; }
    public required string PostalCode { get; set; }
    public required string Country { get; set; }
}

public sealed class GetByIdOrderQueryDtoPayment
{
    public required PaymentMethodType Method { get; set; }
    public required PaymentStatusType Status { get; set; }
    public required string CurrencyCode { get; set; }

    /// <summary>Amount in <see cref="CurrencyCode"/>.</summary>
    public required decimal Amount { get; set; }

    /// <summary>How many KM one unit of the currency is worth; 1 for KM.</summary>
    public required decimal ExchangeRate { get; set; }

    /// <summary>When the money went back to the card; null when there was no refund.</summary>
    public required DateTime? RefundedAtUtc { get; set; }
}

public sealed class GetByIdOrderQueryDtoStatus
{
    public required OrderStatusType Status { get; set; }
    public required DateTime ChangedAtUtc { get; set; }
    public required string? Note { get; set; }

    /// <summary>"Firstname Lastname". Only for the staff (admin or employee), always null for the customer.</summary>
    public required string? ChangedByName { get; set; }
}

public class GetByIdOrderQueryDtoItem
{
    public required int Id { get; set; }
    public required GetByIdOrderQueryDtoItemProduct Product { get; set; }

    /// <summary>Chosen option of the product, or null for a product without options.</summary>
    public required int? VariantId { get; set; }
    public required string? VariantName { get; set; }

    public required decimal Quantity { get; set; }
    public required decimal UnitPrice { get; set; }
    public required decimal Subtotal { get; set; }
    public required decimal? DiscountAmount { get; set; }
    public required decimal? DiscountPercent { get; set; }
    public required decimal Total { get; set; }

}

public class GetByIdOrderQueryDtoItemProduct
{
    public required int ProductId { get; set; }
    public required string ProductName { get; set; }
    public required string ProductCategoryName { get; set; }

}