using System.Collections.ObjectModel;
using System.Text.Json;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PriceRunnerPanel.Models;
using PriceRunnerPanel.Services;

namespace PriceRunnerPanel.ViewModels;

public sealed partial class SearchResultViewModel : ObservableObject
{
    private readonly MainViewModel _owner;

    public SearchResultViewModel(MainViewModel owner, SearchHit hit, bool isPinned)
    {
        _owner = owner;
        Hit = hit;
        IsPinned = isPinned;
    }

    public SearchHit Hit { get; }

    public string Name => Hit.Name;

    public string PriceText => Format.Price(Hit.LowestPrice, Hit.Currency);

    public string Detail
    {
        get
        {
            var parts = new List<string>();
            if (Hit.Category is { } category)
            {
                parts.Add(category);
            }

            if (Hit.StoreCount > 0)
            {
                parts.Add(Hit.StoreCount == 1 ? "1 store" : $"{Hit.StoreCount} stores");
            }

            if (Hit.Rating is { } rating && Hit.RatingCount > 0)
            {
                parts.Add($"★ {rating:0.0} ({Hit.RatingCount})");
            }

            if (Hit.OutOfStock)
            {
                parts.Add("out of stock");
            }

            return string.Join("  ·  ", parts);
        }
    }

    public string? Description => Hit.Description;

    public bool HasRecentDrop => Hit.RecentDropPercent is > 0.5m;

    public string RecentDropText => Hit.RecentDropPercent is { } percent ? $"▼ {Format.Percent(percent)}" : "";

    /// <summary>On a deal filtered by store: the picked store and its own price, e.g. "At CDON: 749 kr (lowest)".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDealStore))]
    public partial string? DealStoreText { get; set; }

    public bool HasDealStore => DealStoreText is not null;

    [ObservableProperty]
    public partial string DealStoreTip { get; set; } = "";

    /// <summary>Shows what the store filter found: its cheapest picked store, or that none of them offers it.</summary>
    public void ShowStorePrice(IReadOnlyList<DealFilterOptionViewModel> picked, IReadOnlyDictionary<int, decimal> prices)
    {
        var best = picked.Where(o => prices.ContainsKey(o.Id)).Select(o => (o.Name, Price: prices[o.Id])).OrderBy(s => s.Price).ToList();
        if (best.Count == 0)
        {
            DealStoreText = $"No new offer at {string.Join(", ", picked.Select(o => o.Name))}";
            DealStoreTip = "PriceRunner lists no new item from Swedish stores for what you picked right now";
            return;
        }

        var (name, price) = best[0];
        var isLowest = Hit.LowestPrice is not { } lowest || price <= lowest;
        DealStoreText = $"At {name}: {Format.Price(price, Hit.Currency)}{(isLowest ? " (lowest)" : "")}";
        DealStoreTip = isLowest
            ? "This store has the lowest price on PriceRunner"
            : $"This store's own price. The {PriceText} on the right is the lowest price at any store.";
    }

    private DealInsight _insight = DealInsight.None;

    public bool HasVerdict => _insight.HasVerdict;

    public string VerdictText => _insight.Label;

    public string VerdictTip => _insight.Explain(Hit.Currency);

    public bool IsGoodDeal => _insight.IsGoodDeal;

    public bool IsInflated => _insight.IsInflated;

    public bool IsOverpriced => _insight.IsOverpriced;

    public string InsightText => _insight.Summary(Hit.Currency);

    public bool HasInsight => InsightText.Length > 0;

    /// <summary>Judges this listing's price against the product's past year. Kept in memory only.</summary>
    public void ShowInsight(IReadOnlyList<MarketPoint> history)
    {
        _insight = DealAnalysis.Analyze(Hit.LowestPrice, history, DateOnly.FromDateTime(DateTime.Now));
        foreach (var name in new[] { nameof(HasVerdict), nameof(VerdictText), nameof(VerdictTip), nameof(IsGoodDeal), nameof(IsInflated), nameof(IsOverpriced), nameof(InsightText), nameof(HasInsight) })
        {
            OnPropertyChanged(name);
        }
    }

    public string? ConditionText => Format.Condition(Hit.Condition);

    public bool HasCondition => ConditionText is not null;

    public bool HasOldPrice => HasRecentDrop && Hit.OldPrice is not null;

    public string OldPriceText => Format.Price(Hit.OldPrice, Hit.Currency);

    [ObservableProperty]
    public partial Bitmap? Image { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PinLabel))]
    public partial bool IsPinned { get; set; }

    public string PinLabel => IsPinned ? "PINNED" : "PIN";

    [RelayCommand]
    private Task TogglePinAsync() => _owner.TogglePinAsync(this);

    [RelayCommand]
    private void Open() => _owner.OpenUrl(PriceRunnerClient.ProductPageUrl(Hit.Url));

    // The store list: fetched only when first opened, kept while this row lives.
    private List<StoreOfferViewModel>? _allStores;

    public ObservableCollection<StoreOfferViewModel> Stores { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StoresLabel))]
    public partial bool IsStoresOpen { get; set; }

    public string StoresLabel => IsStoresOpen ? "STORES ▴" : "STORES ▾";

    [ObservableProperty]
    public partial bool IsLoadingStores { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStoresStatus))]
    public partial string StoresStatus { get; set; } = "";

    public bool HasStoresStatus => StoresStatus.Length > 0;

    public bool HasStores => _allStores is { Count: > 0 };

    // Delivery filters: with any ticked, only stores offering at least one of them are listed.
    [ObservableProperty]
    public partial bool WantHome { get; set; }

    [ObservableProperty]
    public partial bool WantServicePoint { get; set; }

    [ObservableProperty]
    public partial bool WantParcelBox { get; set; }

    [ObservableProperty]
    public partial bool WantStorePickup { get; set; }

    partial void OnWantHomeChanged(bool value) => ShowStores();

    partial void OnWantServicePointChanged(bool value) => ShowStores();

    partial void OnWantParcelBoxChanged(bool value) => ShowStores();

    partial void OnWantStorePickupChanged(bool value) => ShowStores();

    public string HomeFilterText => $"Home {CountWith(DeliveryOptions.Home)}";

    public string ServicePointFilterText => $"Pickup point {CountWith(DeliveryOptions.ServicePoint)}";

    public string ParcelBoxFilterText => $"Parcel box {CountWith(DeliveryOptions.ParcelBox)}";

    public string StorePickupFilterText => $"In store {CountWith(DeliveryOptions.StorePickup)}";

    private int CountWith(DeliveryOptions option) => _allStores?.Count(s => s.Offer.Delivery.HasFlag(option)) ?? 0;

    [RelayCommand]
    private async Task ToggleStoresAsync()
    {
        IsStoresOpen = !IsStoresOpen;
        if (!IsStoresOpen || _allStores is not null || IsLoadingStores)
        {
            return;
        }

        IsLoadingStores = true;
        StoresStatus = "Loading stores…";
        try
        {
            var offers = await _owner.Client.GetStoreOffersAsync(Hit.Id, CancellationToken.None);
            _allStores = [.. offers.Select(o => new StoreOfferViewModel(o, _owner.OpenUrl))];
            foreach (var name in new[] { nameof(HasStores), nameof(HomeFilterText), nameof(ServicePointFilterText), nameof(ParcelBoxFilterText), nameof(StorePickupFilterText) })
            {
                OnPropertyChanged(name);
            }

            ShowStores();
        }
        catch (Exception ex) when (ex is PriceRunnerException or HttpRequestException or TaskCanceledException or JsonException)
        {
            StoresStatus = ex is TaskCanceledException ? "PriceRunner took too long. Close and open to try again." : $"{ex.Message}. Close and open to try again.";
        }
        finally
        {
            IsLoadingStores = false;
        }
    }

    private void ShowStores()
    {
        if (_allStores is null)
        {
            return;
        }

        var wanted = (WantHome ? DeliveryOptions.Home : 0) | (WantServicePoint ? DeliveryOptions.ServicePoint : 0)
            | (WantParcelBox ? DeliveryOptions.ParcelBox : 0) | (WantStorePickup ? DeliveryOptions.StorePickup : 0);
        Stores.Clear();
        foreach (var store in _allStores.Where(s => wanted == DeliveryOptions.None || (s.Offer.Delivery & wanted) != 0))
        {
            Stores.Add(store);
        }

        StoresStatus = _allStores.Count == 0 ? "No Swedish store lists it new right now"
            : Stores.Count == 0 ? "No store offers that delivery"
            : wanted == DeliveryOptions.None ? "" : $"{Stores.Count} of {_allStores.Count} stores";
    }
}
