using Market.Application.Common.Exceptions;
using Market.Infrastructure.Common;
using Market.Shared.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// What we send to Stripe and how we read its answers. The HTTP calls are caught by <see cref="FakeStripe"/>.
/// </summary>
public class StripePaymentGatewayUnitTests
{
    private const string WebhookSecret = "whsec_unit_tests";

    private readonly FakeStripe _stripe = new();

    private StripePaymentGateway CreateGateway(string secretKey = "sk_test_unit", string webhookSecret = WebhookSecret)
    {
        return new StripePaymentGateway(
            new HttpClient(_stripe),
            Options.Create(new StripeOptions { SecretKey = secretKey, WebhookSecret = webhookSecret }),
            Options.Create(new FrontendOptions { BaseUrl = "http://localhost:4200/" }),
            NullLogger<StripePaymentGateway>.Instance);
    }

    private static string Session(string status, string paymentStatus)
    {
        return $$"""{"id":"cs_test_1","object":"checkout.session","status":"{{status}}","payment_status":"{{paymentStatus}}","url":"https://checkout.stripe.com/1","amount_total":15288,"currency":"eur","payment_intent":"pi_1"}""";
    }

    private static string Event(string type, string paymentStatus)
    {
        return "{\"id\":\"evt_1\",\"object\":\"event\",\"api_version\":\"2020-08-27\",\"type\":\"" + type
            + "\",\"data\":{\"object\":" + Session("complete", paymentStatus) + "}}";
    }

    /// <summary>The same calculation as at Stripe: HMAC-SHA256 of "time.body".</summary>
    private static string Sign(string payload, string secret, DateTimeOffset? at = null)
    {
        var time = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{time}.{payload}"));

        return $"t={time},v1={Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    [Fact]
    public async Task CreatePage_SendsTheAmountInCents_AndReturnsTheAddress()
    {
        // Arrange
        _stripe.Answers.Enqueue((HttpStatusCode.OK, Session("open", "unpaid")));

        // Act
        var page = await CreateGateway().CreatePageAsync(7, "ORD-1", 152.88m, "EUR");

        // Assert
        Assert.Equal("cs_test_1", page.SessionId);
        Assert.Equal("https://checkout.stripe.com/1", page.Url);
        Assert.False(page.IsPaid);

        var (url, body) = Assert.Single(_stripe.Requests);
        Assert.Equal("POST https://api.stripe.com/v1/checkout/sessions", url);
        Assert.Contains("line_items[0][price_data][unit_amount]=15288", body);
        Assert.Contains("line_items[0][price_data][currency]=eur", body);
        Assert.Contains("allowed_payment_method_types[0]=card", body);
        Assert.Contains("adaptive_pricing[enabled]=False", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("client_reference_id=ORD-1", body);
        Assert.Contains("success_url=http://localhost:4200/client/orders/7?payment=success", body);
    }

    [Theory]
    [InlineData("open", "unpaid", true, 2)]    // closed with a second request
    [InlineData("expired", "unpaid", true, 1)] // nothing to close
    [InlineData("complete", "paid", false, 1)] // too late
    public async Task ClosePage_ClosesOnlyAnOpenPage(string status, string paymentStatus, bool expected, int requests)
    {
        // Arrange
        _stripe.Answers.Enqueue((HttpStatusCode.OK, Session(status, paymentStatus)));
        _stripe.Answers.Enqueue((HttpStatusCode.OK, Session("expired", "unpaid")));

        // Act
        var closed = await CreateGateway().ClosePageAsync("cs_test_1");

        // Assert
        Assert.Equal(expected, closed);
        Assert.Equal(requests, _stripe.Requests.Count);
        if (requests == 2)
            Assert.Equal("POST https://api.stripe.com/v1/checkout/sessions/cs_test_1/expire", _stripe.Requests[1].Url);
    }

    [Fact]
    public async Task StripeRefuses_OrNoKey_ThrowsBusinessRule()
    {
        // Arrange
        _stripe.Answers.Enqueue((HttpStatusCode.BadRequest, """{"error":{"type":"invalid_request_error","message":"details for the log"}}"""));

        // Act
        var refused = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CreateGateway().GetPageAsync("cs_test_1"));
        var noKey = await Assert.ThrowsAsync<MarketBusinessRuleException>(() => CreateGateway(secretKey: "").GetPageAsync("cs_test_1"));
        var noSecret = Assert.Throws<MarketBusinessRuleException>(() => CreateGateway(webhookSecret: "").ReadWebhook("{}", "x"));

        // Assert: the message from Stripe does not go to the customer
        Assert.Equal("payment.gateway.unavailable", refused.Code);
        Assert.DoesNotContain("details", refused.Message);
        Assert.Equal("payment.gateway.notConfigured", noKey.Code);
        Assert.Equal("payment.gateway.notConfigured", noSecret.Code);
    }

    [Fact]
    public async Task Refund_SendsTheAmountWithAKeyPerPayment()
    {
        // Arrange
        _stripe.Answers.Enqueue((HttpStatusCode.OK, """{"id":"re_1","object":"refund","status":"succeeded","amount":15288,"currency":"eur"}"""));

        // Act
        var refundId = await CreateGateway().RefundAsync("pi_1", 152.88m);

        // Assert
        Assert.Equal("re_1", refundId);
        var (url, body) = Assert.Single(_stripe.Requests);
        Assert.Equal("POST https://api.stripe.com/v1/refunds", url);
        Assert.Contains("payment_intent=pi_1", body);
        Assert.Contains("amount=15288", body);
        Assert.Equal("refund-pi_1", Assert.Single(_stripe.IdempotencyKeys));
    }

    [Theory]
    [InlineData("pending", true)]
    [InlineData("failed", false)]
    [InlineData("requires_action", false)]
    public async Task Refund_OnlySucceededOrPending_IsAccepted(string status, bool accepted)
    {
        // Arrange
        _stripe.Answers.Enqueue((HttpStatusCode.OK, $$"""{"id":"re_1","object":"refund","status":"{{status}}"}"""));

        // Act
        var call = () => CreateGateway().RefundAsync("pi_1", 1m);

        // Assert
        if (accepted)
            Assert.Equal("re_1", await call());
        else
            Assert.Equal("payment.refund.failed", (await Assert.ThrowsAsync<MarketBusinessRuleException>(call)).Code);
    }

    [Fact]
    public void ReadWebhook_ValidSignature_ReturnsThePayment()
    {
        // Arrange
        var payload = Event("checkout.session.completed", "paid");

        // Act
        var payment = CreateGateway().ReadWebhook(payload, Sign(payload, WebhookSecret));

        // Assert
        Assert.Equal("cs_test_1", payment!.SessionId);
        Assert.Equal("pi_1", payment.PaymentIntentId);
        Assert.Equal(152.88m, payment.Amount);
        Assert.Equal("EUR", payment.CurrencyCode);
    }

    [Theory]
    [InlineData("checkout.session.expired", "unpaid")]
    [InlineData("checkout.session.completed", "unpaid")]
    public void ReadWebhook_NotAFinishedPayment_ReturnsNull(string type, string paymentStatus)
    {
        // Arrange
        var payload = Event(type, paymentStatus);

        // Act & Assert
        Assert.Null(CreateGateway().ReadWebhook(payload, Sign(payload, WebhookSecret)));
    }

    [Fact]
    public void ReadWebhook_WrongSecret_ChangedBody_OrOldMessage_IsRejected()
    {
        // Arrange
        var payload = Event("checkout.session.completed", "paid");
        var signature = Sign(payload, WebhookSecret);

        // Act & Assert
        Assert.Throws<MarketUnauthorizedException>(() => CreateGateway().ReadWebhook(payload, "abc"));
        Assert.Throws<MarketUnauthorizedException>(() => CreateGateway().ReadWebhook(payload, Sign(payload, "whsec_other")));
        Assert.Throws<MarketUnauthorizedException>(() => CreateGateway().ReadWebhook(payload.Replace("15288", "1"), signature));
        Assert.Throws<MarketUnauthorizedException>(
            () => CreateGateway().ReadWebhook(payload, Sign(payload, WebhookSecret, DateTimeOffset.UtcNow.AddMinutes(-10))));
    }

    [Theory]
    [InlineData("", true)] // cards are turned off
    [InlineData("sk_test_abc", true)]
    [InlineData("rkcs_test_abc", true)]
    [InlineData("sk_live_abc", false)]
    [InlineData("rk_live_abc", false)]
    public void Options_LiveKeyIsNotAllowed(string key, bool expected)
    {
        // Act
        var options = new StripeOptions { SecretKey = key };
        var isValid = Validator.TryValidateObject(options, new ValidationContext(options), null, validateAllProperties: true);

        // Assert
        Assert.Equal(expected, isValid);
    }

    /// <summary>Returns prepared answers and remembers the requests.</summary>
    private sealed class FakeStripe : HttpMessageHandler
    {
        public Queue<(HttpStatusCode Status, string Json)> Answers { get; } = new();
        public List<(string Url, string Body)> Requests { get; } = [];
        public List<string> IdempotencyKeys { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : WebUtility.UrlDecode(await request.Content.ReadAsStringAsync(cancellationToken));
            Requests.Add(($"{request.Method} {request.RequestUri}", body));
            if (request.Headers.TryGetValues("Idempotency-Key", out var keys))
                IdempotencyKeys.AddRange(keys);
            var (status, json) = Answers.Dequeue();

            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
