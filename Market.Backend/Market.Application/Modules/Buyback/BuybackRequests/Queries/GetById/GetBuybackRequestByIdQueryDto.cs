using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.BuybackRequests.Queries.GetById;

public sealed class GetBuybackRequestByIdQueryDto
{
    public required int Id { get; init; }
    public required string ReferenceNumber { get; init; }

    /// <summary>"Firstname Lastname" of the customer.</summary>
    public required string CustomerName { get; init; }
    public required int ProductCategoryId { get; init; }
    public required string ProductCategoryName { get; init; }
    public required string DeviceName { get; init; }
    public required string? Brand { get; init; }
    public required string Description { get; init; }
    public required int CustomerConditionGrade { get; init; }
    public required decimal? ExpectedPrice { get; init; }

    /// <summary>Approximate price from the employee, or null before the review.</summary>
    public required decimal? EstimatedPrice { get; init; }
    public required BuybackStatus Status { get; init; }
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>Relative URLs, e.g. <c>/uploads/buyback/{guid}.webp</c>.</summary>
    public required List<string> PhotoUrls { get; init; }

    /// <summary>Null until the customer schedules it.</summary>
    public required GetBuybackRequestByIdQueryDtoAppointment? Appointment { get; init; }

    /// <summary>Null until the request is completed in the store.</summary>
    public required GetBuybackRequestByIdQueryDtoAppraisal? Appraisal { get; init; }

    /// <summary>Product in the catalog, or null until the item is listed.</summary>
    public required int? ProductId { get; init; }

    /// <summary>All statuses of the request, oldest first.</summary>
    public required List<GetBuybackRequestByIdQueryDtoStatus> StatusHistory { get; init; }
}

public sealed class GetBuybackRequestByIdQueryDtoAppointment
{
    public required DateTime StartsAtUtc { get; init; }
    public required AppointmentStatus Status { get; init; }
}

public sealed class GetBuybackRequestByIdQueryDtoAppraisal
{
    public required int ConditionGrade { get; init; }
    public required decimal FinalPrice { get; init; }
    public required PayoutMethod PayoutMethod { get; init; }
    public required string? Note { get; init; }
}

public sealed class GetBuybackRequestByIdQueryDtoStatus
{
    public required BuybackStatus Status { get; init; }
    public required DateTime ChangedAtUtc { get; init; }
    public required string? Note { get; init; }

    /// <summary>"Firstname Lastname". Only for the staff (admin or employee), always null for the customer.</summary>
    public required string? ChangedByName { get; init; }
}
