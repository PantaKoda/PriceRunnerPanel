using CommunityToolkit.Mvvm.Input;
using PriceRunnerPanel.Models;
using PriceRunnerPanel.Services;

namespace PriceRunnerPanel.ViewModels;

/// <summary>One store in a product's store list: its price, what delivery costs and takes, and how it can reach you.</summary>
public sealed partial class StoreOfferViewModel(StoreOffer offer, Action<string> openUrl)
{
    public StoreOffer Offer { get; } = offer;

    public string Store => Offer.Store;

    public string PriceText => Format.Price(Offer.Price, Offer.Currency);

    /// <summary>E.g. "Free shipping · 1–3 days" or "Shipping 39 kr · back-order".</summary>
    public string DetailText
    {
        get
        {
            var parts = new List<string>();
            if (Offer.ShippingCost is { } shipping)
            {
                parts.Add(shipping == 0 ? "Free shipping" : $"Shipping {Format.Price(shipping, Offer.Currency)}");
            }

            if (Offer.MinDays is { } min && Offer.MaxDays is { } max)
            {
                parts.Add(max == 0 ? "today" : min == max ? $"{max} {(max == 1 ? "day" : "days")}" : $"{min}–{max} days");
            }

            if (Stock(Offer.StockStatus) is { } stock)
            {
                parts.Add(stock);
            }

            return string.Join("  ·  ", parts);
        }
    }

    public bool HasDetail => DetailText.Length > 0;

    public bool HasHome => Offer.Delivery.HasFlag(DeliveryOptions.Home);

    public bool HasServicePoint => Offer.Delivery.HasFlag(DeliveryOptions.ServicePoint);

    public bool HasParcelBox => Offer.Delivery.HasFlag(DeliveryOptions.ParcelBox);

    public bool HasStorePickup => Offer.Delivery.HasFlag(DeliveryOptions.StorePickup);

    public bool HasNoDeliveryInfo => Offer.Delivery == DeliveryOptions.None;

    private static string? Stock(string? status) => status switch
    {
        "BACKORDER" => "back-order",
        "PREORDER" => "pre-order",
        "SPECIAL_ORDER" => "special order",
        "COLLECT_IN_STORE" => "in store only",
        _ => null,
    };

    [RelayCommand]
    private void Open()
    {
        if (Offer.Url is { } url)
        {
            openUrl(url);
        }
    }
}
