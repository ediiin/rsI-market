namespace Market.Application.Abstractions;

/// <summary>
/// Card payments on a page of an external service (Stripe). The customer types the card number there,
/// so it never reaches this application.
/// <para>
/// Implemented by StripePaymentGateway in Market.Infrastructure. Tests use a fake one, so they never call Stripe.
/// When the service refuses a request or is not available, the methods throw a business rule exception (409).
/// </para>
/// </summary>
public interface IPaymentGateway
{
    /// <summary>
    /// Creates a new payment page for exactly this amount.
    /// </summary>
    Task<PaymentPage> CreatePageAsync(int orderId, string referenceNumber, decimal amount, string currencyCode, CancellationToken ct = default);

    /// <summary>
    /// Current state of a page created earlier.
    /// </summary>
    Task<PaymentPage> GetPageAsync(string sessionId, CancellationToken ct = default);

    /// <summary>
    /// Closes the page, so nobody can pay on it any more. Returns false when the customer has already paid.
    /// </summary>
    Task<bool> ClosePageAsync(string sessionId, CancellationToken ct = default);

    /// <summary>
    /// Checks the signature of a webhook message and reads the payment from it.
    /// Returns null for messages that are not about a finished payment.
    /// </summary>
    CompletedPayment? ReadWebhook(string payload, string signature);

    /// <summary>
    /// Sends the amount back to the card and returns the id of the refund.
    /// A repeated call for the same payment returns the same refund, so the money never goes back twice.
    /// </summary>
    Task<string> RefundAsync(string paymentIntentId, decimal amount, CancellationToken ct = default);
}

/// <param name="SessionId">Id of the page at the payment service.</param>
/// <param name="Url">Address the customer opens; null when the page is paid or has expired.</param>
/// <param name="IsPaid">True when the customer has paid on this page.</param>
public sealed record PaymentPage(string SessionId, string? Url, bool IsPaid);

/// <param name="SessionId">Id of the page on which the customer paid.</param>
/// <param name="PaymentIntentId">Id of the payment itself; a refund needs it.</param>
/// <param name="Amount">Paid amount in the given currency.</param>
/// <param name="CurrencyCode">Currency in upper case, e.g. "EUR".</param>
public sealed record CompletedPayment(string SessionId, string PaymentIntentId, decimal Amount, string CurrencyCode);
