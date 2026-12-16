using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Status
{
    /// <summary>
    /// Command to change order status
    /// </summary>
    public class ChangeOrderStatusCommand : IRequest
    {
        [JsonIgnore]
        public int Id { get; set; }
        public OrderStatusType NewStatus { get; set; }

        /// <summary>Reason or message for the customer, saved in the status history. (optional)</summary>
        public string? Note { get; set; }
    }
}
