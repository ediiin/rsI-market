using Market.Domain.Entities.Buyback;

namespace Market.Application.Modules.Buyback.Appointments.Queries.List;

public sealed class ListAppointmentsQueryDto
{
    public required int Id { get; init; }
    public required DateTime StartsAtUtc { get; init; }
    public required AppointmentStatus Status { get; init; }
    public required int BuybackRequestId { get; init; }
    public required string ReferenceNumber { get; init; }

    /// <summary>"Firstname Lastname" of the customer.</summary>
    public required string CustomerName { get; init; }
    public required string DeviceName { get; init; }

    /// <summary>Approximate price from the review.</summary>
    public required decimal? EstimatedPrice { get; init; }
}
