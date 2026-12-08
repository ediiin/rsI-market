using Market.Domain.Common;

namespace Market.Domain.Entities.Identity;

/// <summary>
/// Delivery address of a user. A user can have several addresses, at most one of them is the default.
/// </summary>
public class UserAddressEntity : BaseEntity
{
    public int MarketUserId { get; set; }
    public MarketUserEntity MarketUser { get; set; } = null!;

    /// <summary>
    /// Short name of the address, e.g. "Home", "Work".
    /// </summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Full name of the person who receives the delivery.
    /// </summary>
    public string RecipientName { get; set; } = string.Empty;

    /// <summary>
    /// Contact phone for the courier. (optional)
    /// </summary>
    public string? Phone { get; set; }

    public string Street { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;

    /// <summary>
    /// Marks the default address of the user (preselected at checkout).
    /// </summary>
    public bool IsDefault { get; set; }

    /// <summary>
    /// Single source of truth for technical/business constraints.
    /// Used in validators and EF configuration.
    /// </summary>
    public static class Constraints
    {
        public const int LabelMaxLength = 50;
        public const int RecipientNameMaxLength = 100;
        public const int PhoneMaxLength = 30;
        public const int StreetMaxLength = 200;
        public const int CityMaxLength = 100;
        public const int PostalCodeMaxLength = 20;
        public const int CountryMaxLength = 100;

        /// <summary>
        /// Maximum number of (non-deleted) addresses per user.
        /// </summary>
        public const int MaxAddressesPerUser = 10;
    }
}
