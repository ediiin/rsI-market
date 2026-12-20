using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using Market.Shared.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace Market.Infrastructure.Common;

/// <summary>
/// <see cref="IPaymentGateway"/> that uses Stripe Checkout. A payment page is a "Checkout Session" at Stripe;
/// it expires by itself after 24 hours.
/// </summary>
public sealed class StripePaymentGateway(
    HttpClient httpClient,
    IOptions<StripeOptions> stripeOptions,
    IOptions<FrontendOptions> frontendOptions,
    ILogger<StripePaymentGateway> logger) : IPaymentGateway
{
    /// <summary>
    /// Stripe works with whole cents: 152.88 EUR is 15288. Both our currencies (BAM and EUR) have two decimals.
    /// </summary>
    private const int CentsInUnit = 100;

    public async Task<PaymentPage> CreatePageAsync(int orderId, string referenceNumber, decimal amount, string currencyCode, CancellationToken ct = default)
    {
        // The customer comes back to the order page. This is not a proof of payment, only the webhook is.
        var orderUrl = $"{frontendOptions.Value.BaseUrl.TrimEnd('/')}/client/orders/{orderId}";

        var options = new SessionCreateOptions
        {
            Mode = "payment",
            ClientReferenceId = referenceNumber,
            SuccessUrl = $"{orderUrl}?payment=success",
            CancelUrl = $"{orderUrl}?payment=cancelled",
            AllowedPaymentMethodTypes = ["card"],
            // Stripe must not offer another currency, because the amount and the rate are already saved in our payment.
            AdaptivePricing = new SessionAdaptivePricingOptions { Enabled = false },
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = currencyCode.ToLowerInvariant(),
                        UnitAmount = (long)(amount * CentsInUnit),
                        ProductData = new SessionLineItemPriceDataProductDataOptions { Name = $"Narudžba {referenceNumber}" }
                    }
                }
            ]
        };

        var session = await CallStripeAsync(service => service.CreateAsync(options, cancellationToken: ct), ct);

        return new PaymentPage(session.Id, session.Url, IsPaid: false);
    }

    public async Task<PaymentPage> GetPageAsync(string sessionId, CancellationToken ct = default)
    {
        var session = await CallStripeAsync(service => service.GetAsync(sessionId, cancellationToken: ct), ct);

        return new PaymentPage(session.Id, session.Status == "open" ? session.Url : null, session.PaymentStatus == "paid");
    }

    public async Task<bool> ClosePageAsync(string sessionId, CancellationToken ct = default)
    {
        var session = await CallStripeAsync(service => service.GetAsync(sessionId, cancellationToken: ct), ct);

        if (session.PaymentStatus == "paid")
            return false;

        // If the customer pays between these two calls, Stripe refuses to close the page and this throws (409).
        if (session.Status == "open")
            await CallStripeAsync(service => service.ExpireAsync(sessionId, cancellationToken: ct), ct);

        return true;
    }

    public CompletedPayment? ReadWebhook(string payload, string signature)
    {
        if (string.IsNullOrWhiteSpace(stripeOptions.Value.WebhookSecret))
            throw NotConfigured();

        Event stripeEvent;
        try
        {
            // The version of the message depends on the Stripe account; the fields used below are the same in all of them.
            stripeEvent = EventUtility.ConstructEvent(payload, signature, stripeOptions.Value.WebhookSecret, throwOnApiVersionMismatch: false);
        }
        catch (StripeException ex)
        {
            logger.LogWarning("Stripe webhook was rejected: {Reason}", ex.Message);
            throw new MarketUnauthorizedException("Potpis poruke nije ispravan.");
        }

        if (stripeEvent.Type != EventTypes.CheckoutSessionCompleted
            || stripeEvent.Data.Object is not Session session
            || session.PaymentStatus != "paid")
        {
            return null;
        }

        return new CompletedPayment(
            session.Id,
            session.PaymentIntentId,
            (session.AmountTotal ?? 0) / (decimal)CentsInUnit,
            session.Currency.ToUpperInvariant());
    }

    /// <summary>
    /// One place for the key and for errors. Details from Stripe go to the log, the customer gets a general message.
    /// </summary>
    private async Task<Session> CallStripeAsync(Func<SessionService, Task<Session>> call, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(stripeOptions.Value.SecretKey))
            throw NotConfigured();

        var client = new StripeClient(stripeOptions.Value.SecretKey, httpClient: new SystemNetHttpClient(httpClient));

        try
        {
            return await call(new SessionService(client));
        }
        catch (Exception ex) when (ex is StripeException or HttpRequestException
                                   || (ex is TaskCanceledException && !ct.IsCancellationRequested)) // timeout
        {
            logger.LogWarning(ex, "Stripe request failed.");
            throw new MarketBusinessRuleException("payment.gateway.unavailable",
                "Plaćanje karticom trenutno nije moguće. Pokušajte ponovo malo kasnije.");
        }
    }

    private static MarketBusinessRuleException NotConfigured()
    {
        return new MarketBusinessRuleException("payment.gateway.notConfigured", "Plaćanje karticom nije podešeno.");
    }
}
