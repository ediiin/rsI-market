using Market.Application.Abstractions;
using Market.Application.Common.Exceptions;
using System.Collections.Concurrent;

namespace Market.Tests;

/// <summary>
/// <see cref="IPaymentGateway"/> for tests: payment pages are kept in memory and nothing is sent to Stripe.
/// A webhook message is simply the session id, and the only valid signature is <see cref="ValidSignature"/>.
/// </summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    public const string ValidSignature = "valid";

    private readonly ConcurrentDictionary<string, FakePage> _pages = new();
    private readonly ConcurrentDictionary<string, string> _refunds = new();

    public int PageCount => _pages.Count;

    /// <summary>How many payments were sent back; one payment is counted once, like at Stripe.</summary>
    public int RefundCount => _refunds.Count;

    public decimal? LastRefundAmount { get; private set; }

    /// <summary>When true, Stripe does not accept refunds.</summary>
    public bool RefuseRefunds { get; set; }

    public Task<PaymentPage> CreatePageAsync(int orderId, string referenceNumber, decimal amount, string currencyCode, CancellationToken ct = default)
    {
        var sessionId = $"cs_test_{Guid.NewGuid():N}";
        _pages[sessionId] = new FakePage { Amount = amount, CurrencyCode = currencyCode };

        return GetPageAsync(sessionId, ct);
    }

    public Task<PaymentPage> GetPageAsync(string sessionId, CancellationToken ct = default)
    {
        var page = _pages[sessionId];
        return Task.FromResult(new PaymentPage(sessionId, page.IsOpen ? UrlOf(sessionId) : null, page.IsPaid));
    }

    public Task<bool> ClosePageAsync(string sessionId, CancellationToken ct = default)
    {
        var page = _pages[sessionId];
        page.IsOpen = false;

        return Task.FromResult(!page.IsPaid);
    }

    public CompletedPayment? ReadWebhook(string payload, string signature)
    {
        if (signature != ValidSignature)
            throw new MarketUnauthorizedException("Potpis poruke nije ispravan.");

        if (!payload.StartsWith("cs_test_"))
            return null;

        return _pages.TryGetValue(payload, out var page)
            ? new CompletedPayment(payload, "pi_" + payload, page.Amount, page.CurrencyCode)
            : new CompletedPayment(payload, "pi_" + payload, 1m, "BAM");
    }

    public Task<string> RefundAsync(string paymentIntentId, decimal amount, CancellationToken ct = default)
    {
        if (RefuseRefunds)
            throw new MarketBusinessRuleException("payment.refund.failed", "Stripe nije prihvatio povrat novca.");

        LastRefundAmount = amount;

        // The same payment always gets the same refund, like the idempotency key at Stripe.
        return Task.FromResult(_refunds.GetOrAdd(paymentIntentId, _ => $"re_{Guid.NewGuid():N}"));
    }

    /// <summary>The customer pays on the page. The webhook is not sent yet.</summary>
    public void Pay(string sessionId)
    {
        _pages[sessionId].IsOpen = false;
        _pages[sessionId].IsPaid = true;
    }

    /// <summary>24 hours have passed.</summary>
    public void Expire(string sessionId) => _pages[sessionId].IsOpen = false;

    public void SetAmount(string sessionId, decimal amount) => _pages[sessionId].Amount = amount;

    public static string UrlOf(string sessionId) => $"https://pay.test/{sessionId}";

    private sealed class FakePage
    {
        public decimal Amount { get; set; }
        public required string CurrencyCode { get; init; }
        public bool IsOpen { get; set; } = true;
        public bool IsPaid { get; set; }
    }
}
