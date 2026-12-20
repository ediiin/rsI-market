using System.ComponentModel.DataAnnotations;

namespace Market.Shared.Options;

/// <summary>
/// "Stripe" section: card payments in the Stripe test mode.
/// Both values are secrets: never in appsettings.json; use user secrets or environment variables.
/// Empty (default): the application starts, but a card cannot be paid (409).
/// </summary>
public sealed class StripeOptions
{
    public const string SectionName = "Stripe";

    /// <summary>
    /// Secret key of the test environment. A live key stops the application on startup,
    /// so real money can never be charged by mistake.
    /// </summary>
    [RegularExpression("^(?!(sk|rk)_live_).*$", ErrorMessage = "Stripe:SecretKey mora biti testni ključ, a ne pravi (live).")]
    public string SecretKey { get; init; } = string.Empty;

    /// <summary>
    /// Secret for checking that a webhook message really comes from Stripe ("whsec_...").
    /// </summary>
    public string WebhookSecret { get; init; } = string.Empty;
}
