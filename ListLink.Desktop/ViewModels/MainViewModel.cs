using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ListLink.Desktop.Domain;
using ListLink.Desktop.Services;

namespace ListLink.Desktop.ViewModels;

public sealed record CreditCustomerRow(string CustomerId, string CustomerName, int OpenListings,
    decimal TotalOwed, bool CreditVerified, string Address);

public partial class MainViewModel : ViewModelBase
{
    private readonly ListingService _listingService;
    private readonly PaymentService _paymentService;
    private const string CashierId = "STAFF-C01";

    public MainViewModel(ListingService listingService, PaymentService paymentService)
    {
        _listingService = listingService;
        _paymentService = paymentService;
    }

    public ObservableCollection<ListingRow> Listings { get; } = [];
    public ObservableCollection<ListingRow> RecentListings { get; } = [];
    public ObservableCollection<ListingRow> AwaitingPaymentListings { get; } = [];
    public ObservableCollection<ListingRow> SalesEntryListings { get; } = [];
    public ObservableCollection<ListingItemRow> DetailItems { get; } = [];
    public ObservableCollection<PaymentRow> DetailPayments { get; } = [];
    public ObservableCollection<CreditCustomerRow> CreditCustomers { get; } = [];
    public ObservableCollection<ListingRow> CreditListings { get; } = [];
    public ObservableCollection<Customer> Customers { get; } = [];
    public ObservableCollection<string> FilterChoices { get; } = ["All", "Awaiting payment", "On credit", "Paid"];
    public ObservableCollection<string> RecentDateChoices { get; } = ["Today", "Last 7 days", "Last 30 days", "Specific date", "All dates"];
    public ObservableCollection<string> PaymentListingFilterChoices { get; } = ["All unpaid", "Awaiting payment", "On credit"];

    [ObservableProperty] private int selectedPage = 6;
    [ObservableProperty] private string pageTitle = "Sales Entry";
    [ObservableProperty] private string statusMessage = "Demo workspace is ready. Sample data is fictional.";
    [ObservableProperty] private string listingQuery = "";
    [ObservableProperty] private string listingFilterChoice = "All";
    [ObservableProperty] private ListingRow? selectedListing;
    [ObservableProperty] private ListingRow? selectedDashboardListing;
    [ObservableProperty] private ListingDetail? dashboardListingDetail;
    [ObservableProperty] private string recentDateChoice = "Today";
    [ObservableProperty] private DateTimeOffset? recentSpecificDate = DateTimeOffset.Now.Date;
    [ObservableProperty] private bool showRecentSpecificDate;
    [ObservableProperty] private ListingRow? selectedPaymentListing;
    [ObservableProperty] private string paymentListingQuery = "";
    [ObservableProperty] private string paymentListingFilterChoice = "All unpaid";
    [ObservableProperty] private string receiptSearch = "";
    [ObservableProperty] private string? paymentMessage;
    [ObservableProperty] private string cashReceivedText = "";
    [ObservableProperty] private ListingDetail? selectedDetail;
    [ObservableProperty] private ListingRow? selectedSalesEntryListing;
    [ObservableProperty] private string? salesEntryMessage;
    [ObservableProperty] private string salesEntryCashText = "";
    [ObservableProperty] private string customerCreditQuery = "";
    [ObservableProperty] private CreditCustomerRow? selectedCreditCustomer;
    [ObservableProperty] private string creditCashText = "";
    [ObservableProperty] private string? creditMessage;
    [ObservableProperty] private string customerQuery = "";
    [ObservableProperty] private Customer? selectedCustomer;
    [ObservableProperty] private string? paymentReceiptText;
    [ObservableProperty] private decimal grossSales;
    [ObservableProperty] private decimal paymentsRecorded;
    [ObservableProperty] private decimal outstandingCredit;
    [ObservableProperty] private int openListingsCount;
    [ObservableProperty] private int activeBuyersCount;
    [ObservableProperty] private string mobileApiLabel = "Mobile API: disabled";

    public bool IsDashboard => SelectedPage == 0;
    public bool IsListings => SelectedPage == 1;
    public bool IsReceivePayment => SelectedPage == 2;
    public bool IsCustomerCredit => SelectedPage == 3;
    public bool IsSalesSummary => SelectedPage == 4;
    public bool IsCustomers => SelectedPage == 5;
    public bool IsSalesEntry => SelectedPage == 6;
    public bool CanEditSelectedCustomer => SelectedCustomer is not null;
    public bool CanReceivePaymentFromSelection => (IsDashboard ? SelectedDashboardListing : SelectedListing)?.Balance > 0;
    private IReadOnlyList<ListingRow> _allListingRows = [];
    private IReadOnlyList<Customer> _allCustomers = [];
    private int _dashboardDetailLoadVersion;
    private int _paymentDetailLoadVersion;
    private Task _paymentDetailLoad = Task.CompletedTask;

    public decimal PaymentAppliedPreview => TryMoney(CashReceivedText, out var amount) && SelectedDetail is not null
        ? Math.Min(amount, SelectedDetail.Summary.Balance) : 0;
    public decimal PaymentChangePreview => TryMoney(CashReceivedText, out var amount) && SelectedDetail is not null
        ? Math.Max(0, amount - SelectedDetail.Summary.Balance) : 0;
    public decimal PaymentCreditPreview => SelectedDetail is null ? 0 : Math.Max(0, SelectedDetail.Summary.Balance - PaymentAppliedPreview);
    public decimal CreditChangePreview => TryMoney(CreditCashText, out var amount) && SelectedCreditCustomer is not null
        ? Math.Max(0, amount - SelectedCreditCustomer.TotalOwed) : 0;
    public decimal CreditAppliedPreview => TryMoney(CreditCashText, out var amount) && SelectedCreditCustomer is not null
        ? Math.Min(amount, SelectedCreditCustomer.TotalOwed) : 0;
    public string Currency(decimal value) => $"₱{value:N2}";

    public async Task InitializeAsync()
    {
        MobileApiLabel = App.MobileApiStatus;
        await RefreshAllAsync();
    }

    [RelayCommand]
    private async Task NavigateAsync(string? page)
    {
        if (!int.TryParse(page, out var index)) return;
        SelectedPage = Math.Clamp(index, 0, 6);
        PageTitle = SelectedPage switch
        {
            0 => "Overview", 1 => "Lister listings", 2 => "Receive payment", 3 => "Customer credit",
            4 => "Sales summary", 5 => "Customer records", _ => "Sales Entry"
        };
        await RefreshAllAsync();
    }

    partial void OnSelectedPageChanged(int value)
    {
        OnPropertyChanged(nameof(IsDashboard));
        OnPropertyChanged(nameof(IsListings));
        OnPropertyChanged(nameof(IsReceivePayment));
        OnPropertyChanged(nameof(IsCustomerCredit));
        OnPropertyChanged(nameof(IsSalesSummary));
        OnPropertyChanged(nameof(IsCustomers));
        OnPropertyChanged(nameof(IsSalesEntry));
        OnPropertyChanged(nameof(CanReceivePaymentFromSelection));
    }

    partial void OnSelectedListingChanged(ListingRow? value)
        => OnPropertyChanged(nameof(CanReceivePaymentFromSelection));

    partial void OnSelectedCustomerChanged(Customer? value)
        => OnPropertyChanged(nameof(CanEditSelectedCustomer));

    partial void OnSelectedDashboardListingChanged(ListingRow? value)
    {
        OnPropertyChanged(nameof(CanReceivePaymentFromSelection));
        _ = LoadDashboardListingDetailAsync(value);
    }

    partial void OnRecentDateChoiceChanged(string value)
    {
        ShowRecentSpecificDate = value == "Specific date";
        ApplyRecentListingFilter();
    }

    partial void OnRecentSpecificDateChanged(DateTimeOffset? value)
        => ApplyRecentListingFilter();

    partial void OnPaymentListingQueryChanged(string value)
        => ApplyAwaitingPaymentFilter();

    partial void OnPaymentListingFilterChoiceChanged(string value)
        => ApplyAwaitingPaymentFilter();

    partial void OnSelectedPaymentListingChanged(ListingRow? value)
    {
        if (value is not null)
        {
            _paymentDetailLoad = LoadPaymentListingDetailAsync(value);
            return;
        }
        _paymentDetailLoadVersion++;
        SelectedDetail = null;
        CashReceivedText = "";
    }

    partial void OnSelectedSalesEntryListingChanged(ListingRow? value)
    {
        SalesEntryMessage = null;
        SalesEntryCashText = "";
        _ = LoadSalesEntryDetailAsync(value);
    }

    partial void OnReceiptSearchChanged(string value)
    {
        SelectedDetail = null;
        PaymentReceiptText = null;
        PaymentMessage = null;
        CashReceivedText = "";
    }

    partial void OnCashReceivedTextChanged(string value)
    {
        OnPropertyChanged(nameof(PaymentAppliedPreview));
        OnPropertyChanged(nameof(PaymentChangePreview));
        OnPropertyChanged(nameof(PaymentCreditPreview));
    }

    partial void OnCreditCashTextChanged(string value)
    {
        OnPropertyChanged(nameof(CreditChangePreview));
        OnPropertyChanged(nameof(CreditAppliedPreview));
    }

    partial void OnSelectedDetailChanged(ListingDetail? value)
    {
        OnPropertyChanged(nameof(PaymentAppliedPreview));
        OnPropertyChanged(nameof(PaymentChangePreview));
        OnPropertyChanged(nameof(PaymentCreditPreview));
        DetailItems.Clear();
        DetailPayments.Clear();
        if (value is null) return;
        foreach (var item in value.Items) DetailItems.Add(item);
        foreach (var payment in value.Payments) DetailPayments.Add(payment);
    }

    partial void OnSelectedCreditCustomerChanged(CreditCustomerRow? oldValue, CreditCustomerRow? newValue)
    {
        if (oldValue?.CustomerId != newValue?.CustomerId) CreditCashText = "";
        OnPropertyChanged(nameof(CreditChangePreview));
        OnPropertyChanged(nameof(CreditAppliedPreview));
        ApplyCreditListings();
    }

    partial void OnListingQueryChanged(string value) => ApplyListingFilter();
    partial void OnListingFilterChoiceChanged(string value) => ApplyListingFilter();
    partial void OnCustomerCreditQueryChanged(string value) => ApplyCreditCustomerFilter();
    partial void OnCustomerQueryChanged(string value) => ApplyCustomerFilter();

    [RelayCommand]
    private void Search()
    {
        if (IsListings) ApplyListingFilter();
        else if (IsCustomers) ApplyCustomerFilter();
        else if (IsCustomerCredit) ApplyCreditCustomerFilter();
        else if (IsReceivePayment) ApplyAwaitingPaymentFilter();
    }

    private void ApplyListingFilter()
    {
        var filter = ListingFilterChoice switch
        {
            "Awaiting payment" => ListingFilter.Awaiting,
            "On credit" => ListingFilter.OnCredit,
            "Paid" => ListingFilter.Paid,
            _ => ListingFilter.All
        };
        var id = SelectedListing?.Id;
        var rows = IsListings ? ListingService.FilterListings(_allListingRows, ListingQuery, filter) : _allListingRows;
        Replace(Listings, rows);
        SelectedListing = Listings.FirstOrDefault(row => row.Id == id) ?? (Listings.Count == 1 ? Listings[0] : null);
    }

    [RelayCommand]
    private async Task RefreshAllAsync()
    {
        try
        {
            var all = await _listingService.GetListingsAsync();
            _allListingRows = all;
            var selectedIncoming = SelectedSalesEntryListing?.ReceiptNumber;
            Replace(SalesEntryListings, all.Where(x => x.CashierDecision == "Pending").OrderByDescending(x => x.TransactionDate));
            SelectedSalesEntryListing = SalesEntryListings.FirstOrDefault(x => x.ReceiptNumber == selectedIncoming)
                ?? SalesEntryListings.FirstOrDefault();
            ApplyListingFilter();
            ApplyRecentListingFilter();
            ApplyAwaitingPaymentFilter();
            GrossSales = all.Sum(x => x.Total);
            PaymentsRecorded = all.Sum(x => x.Paid);
            OutstandingCredit = all.Sum(x => x.Balance);
            OpenListingsCount = all.Count(x => x.Balance > 0);
            var buyers = await _listingService.GetCustomersAsync();
            ActiveBuyersCount = buyers.Count;
            _allCustomers = buyers;
            ApplyCustomerFilter();
            ApplyCreditCustomerFilter();
            ApplyCreditListings();
            StatusMessage = $"Refreshed {DateTime.Now:t}. {all.Count} demo listings loaded from the local database.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not load the local database: {ex.Message}";
        }
    }

    private async Task LoadSalesEntryDetailAsync(ListingRow? row)
    {
        if (row is null) { SelectedDetail = null; return; }
        try { SelectedDetail = await _listingService.FindByReceiptAsync(row.ReceiptNumber); }
        catch (Exception ex) { SalesEntryMessage = $"Could not read listing: {ex.Message}"; }
    }

    [RelayCommand]
    private async Task ApproveSalesEntryCashAsync()
    {
        var row = SelectedSalesEntryListing;
        if (row is null) { SalesEntryMessage = "Select an incoming listing first."; return; }
        if (!TryMoney(SalesEntryCashText, out var amount) || amount <= 0) { SalesEntryMessage = "Enter a positive cash amount."; return; }
        try
        {
            var result = await _paymentService.DecideMobileListingAsync(row.ReceiptNumber, "cash", amount, CashierId);
            SalesEntryMessage = $"Cash approved. Applied {Currency(result.AmountApplied)}; change {Currency(result.Change)}; remaining {Currency(result.RemainingBalance)}.";
            await RefreshAllAsync();
            PaymentReceiptText = $"CITY FISH LANDING TERMINAL{Environment.NewLine}LISTING PAYMENT{Environment.NewLine}Receipt: {result.ReceiptNumber}{Environment.NewLine}Customer: {result.BuyerName}{Environment.NewLine}Reference: {result.PaymentReference}{Environment.NewLine}Applied: ₱{result.AmountApplied:N2}{Environment.NewLine}Change: ₱{result.Change:N2}{Environment.NewLine}Remaining balance: ₱{result.RemainingBalance:N2}{Environment.NewLine}{Environment.NewLine}DEMO RECEIPT • NOT VALID FOR TERMINAL OPERATIONS";
        }
        catch (Exception ex) { SalesEntryMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task ApproveSalesEntryCreditAsync()
    {
        var row = SelectedSalesEntryListing;
        if (row is null) { SalesEntryMessage = "Select an incoming listing first."; return; }
        try
        {
            var result = await _paymentService.DecideMobileListingAsync(row.ReceiptNumber, "credit", 0, CashierId);
            SalesEntryMessage = $"Customer credit approved. Outstanding balance: {Currency(result.RemainingBalance)}.";
            await RefreshAllAsync();
        }
        catch (Exception ex) { SalesEntryMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task SearchReceiptAsync()
    {
        try
        {
            var query = ReceiptSearch;
            var detail = string.IsNullOrWhiteSpace(query) ? null : await _listingService.FindByReceiptAsync(query);
            if (query != ReceiptSearch) return;
            SelectedDetail = detail;
            PaymentMessage = SelectedDetail is null ? "No listing found. Check the receipt number or wait for a lister sync." : null;
            CashReceivedText = "";
        }
        catch (Exception ex) { PaymentMessage = $"Could not read the listing: {ex.Message}"; }
    }

    [RelayCommand]
    private async Task OpenSelectedForPaymentAsync()
    {
        var selected = IsDashboard ? SelectedDashboardListing : SelectedListing;
        if (selected is null || selected.Balance <= 0) return;
        SelectedPage = 2;
        PageTitle = "Receive payment";
        PaymentListingQuery = "";
        PaymentListingFilterChoice = "All unpaid";
        ApplyAwaitingPaymentFilter();
        SelectedPaymentListing = AwaitingPaymentListings.FirstOrDefault(x => x.ReceiptNumber == selected.ReceiptNumber);
        await _paymentDetailLoad;
    }

    [RelayCommand]
    private async Task SavePaymentAsync()
    {
        if (SelectedDetail is null) { PaymentMessage = "Select an unpaid listing before recording payment."; return; }
        if (!TryMoney(CashReceivedText, out var amount) || amount <= 0) { PaymentMessage = "Enter a positive amount such as 12.50 or 1,250.00."; return; }
        try
        {
            var outcome = await _paymentService.ReceivePaymentAsync(SelectedDetail.Summary.ReceiptNumber, amount, CashierId);
            await SearchReceiptAsync();
            await RefreshAllAsync();
            PaymentReceiptText = BuildReceipt(outcome, "LISTING PAYMENT");
            PaymentMessage = $"Saved {Currency(outcome.AmountApplied)} against {outcome.ReceiptNumber}.";
        }
        catch (Exception ex) { PaymentMessage = ex.Message; }
    }


    [RelayCommand]
    private async Task CollectCreditAsync()
    {
        if (SelectedCreditCustomer is null) { CreditMessage = "Select a customer with an outstanding balance."; return; }
        if (!TryMoney(CreditCashText, out var amount) || amount <= 0) { CreditMessage = "Enter a positive amount such as 12.50 or 1,250.00."; return; }
        var customerId = SelectedCreditCustomer.CustomerId;
        try
        {
            var outcome = await _paymentService.CollectCreditAsync(customerId, amount, CashierId);
            PaymentReceiptText = BuildReceipt(outcome, "CUSTOMER CREDIT COLLECTION");
            CreditMessage = $"Saved {Currency(outcome.AmountApplied)} across {outcome.Allocations.Count} listing(s). Ref {outcome.PaymentReference}.";
            CreditCashText = "";
            await RefreshAllAsync();
            SelectedCreditCustomer = CreditCustomers.FirstOrDefault(x => x.CustomerId == customerId);
            ApplyCreditListings();
        }
        catch (Exception ex) { CreditMessage = ex.Message; }
    }

    [RelayCommand]
    private async Task SearchCustomersAsync()
    {
        _allCustomers = await _listingService.GetCustomersAsync();
        ApplyCustomerFilter();
    }

    private void ApplyCustomerFilter()
    {
        var id = SelectedCustomer?.Id;
        var query = CustomerQuery.Trim();
        Replace(Customers, _allCustomers.Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || c.Id.Contains(query, StringComparison.OrdinalIgnoreCase)));
        SelectedCustomer = Customers.FirstOrDefault(x => x.Id == id) ?? Customers.FirstOrDefault();
    }

    private async Task LoadDashboardListingDetailAsync(ListingRow? row)
    {
        var version = ++_dashboardDetailLoadVersion;
        if (row is null) { DashboardListingDetail = null; return; }
        try
        {
            var detail = await _listingService.FindByReceiptAsync(row.ReceiptNumber);
            if (version == _dashboardDetailLoadVersion && SelectedDashboardListing?.ReceiptNumber == row.ReceiptNumber)
                DashboardListingDetail = detail;
        }
        catch (Exception ex)
        {
            if (version == _dashboardDetailLoadVersion) StatusMessage = $"Could not load listing details: {ex.Message}";
        }
    }

    private async Task LoadPaymentListingDetailAsync(ListingRow row)
    {
        var version = ++_paymentDetailLoadVersion;
        ReceiptSearch = row.ReceiptNumber;
        try
        {
            var detail = await _listingService.FindByReceiptAsync(row.ReceiptNumber);
            if (version == _paymentDetailLoadVersion && SelectedPaymentListing?.ReceiptNumber == row.ReceiptNumber)
            {
                SelectedDetail = detail;
                PaymentMessage = detail is null ? "This listing is no longer available." : null;
                CashReceivedText = "";
            }
        }
        catch (Exception ex)
        {
            if (version == _paymentDetailLoadVersion) PaymentMessage = $"Could not read the listing: {ex.Message}";
        }
    }

    private void ApplyRecentListingFilter()
    {
        var today = DateTime.Today;
        IEnumerable<ListingRow> rows = _allListingRows;
        rows = RecentDateChoice switch
        {
            "Today" => rows.Where(x => x.TransactionDate.Date == today),
            "Last 7 days" => rows.Where(x => x.TransactionDate.Date >= today.AddDays(-6) && x.TransactionDate.Date <= today),
            "Last 30 days" => rows.Where(x => x.TransactionDate.Date >= today.AddDays(-29) && x.TransactionDate.Date <= today),
            "Specific date" when RecentSpecificDate is DateTimeOffset selected => rows.Where(x => x.TransactionDate.Date == selected.Date),
            "Specific date" => [],
            _ => rows
        };
        var previousReceipt = SelectedDashboardListing?.ReceiptNumber;
        Replace(RecentListings, rows.Take(8));
        SelectedDashboardListing = RecentListings.FirstOrDefault(x => x.ReceiptNumber == previousReceipt)
            ?? RecentListings.FirstOrDefault();
    }

    private void ApplyAwaitingPaymentFilter()
    {
        var query = PaymentListingQuery.Trim();
        IEnumerable<ListingRow> rows = _allListingRows.Where(x => x.Balance > 0);
        rows = PaymentListingFilterChoice switch
        {
            "Awaiting payment" => rows.Where(x => x.Status == "Awaiting payment"),
            "On credit" => rows.Where(x => x.Status == "On credit"),
            _ => rows
        };
        if (query.Length > 0)
            rows = rows.Where(x => x.ReceiptNumber.Contains(query, StringComparison.OrdinalIgnoreCase)
                || x.BuyerName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || x.BuyerId.Contains(query, StringComparison.OrdinalIgnoreCase));
        var previousReceipt = SelectedPaymentListing?.ReceiptNumber;
        Replace(AwaitingPaymentListings, rows);
        SelectedPaymentListing = AwaitingPaymentListings.FirstOrDefault(x => x.ReceiptNumber == previousReceipt)
            ?? AwaitingPaymentListings.FirstOrDefault();
    }

    private void ApplyCreditCustomerFilter()
    {
        var query = CustomerCreditQuery.Trim();
        var rows = _allListingRows.Where(x => x.Balance > 0).GroupBy(x => x.BuyerId)
            .Select(group =>
            {
                var customer = _allCustomers.FirstOrDefault(c => c.Id == group.Key);
                return new CreditCustomerRow(group.Key, customer?.Name ?? group.First().BuyerName, group.Count(), group.Sum(x => x.Balance), customer?.CreditVerified ?? false, customer?.Address ?? "");
            }).Where(c => string.IsNullOrWhiteSpace(CustomerCreditQuery)
                || c.CustomerName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || c.CustomerId.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.TotalOwed).ToList();
        var oldSelection = SelectedCreditCustomer?.CustomerId;
        Replace(CreditCustomers, rows);
        SelectedCreditCustomer = rows.FirstOrDefault(x => x.CustomerId == oldSelection) ?? rows.FirstOrDefault();
    }

    private void ApplyCreditListings()
    {
        var buyer = SelectedCreditCustomer?.CustomerId;
        Replace(CreditListings, _allListingRows.Where(row => row.BuyerId == buyer && row.Balance > 0)
            .OrderBy(row => row.TransactionDate));
    }

    private static bool TryMoney(string input, out decimal value)
    {
        value = 0;
        var text = input.Trim();
        return System.Text.RegularExpressions.Regex.IsMatch(text, @"\A(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)(?:\.[0-9]{1,2})?\z")
            && decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value);
    }

    private static string BuildReceipt(PaymentOutcome outcome, string title)
    {
        var lines = string.Join(Environment.NewLine, outcome.Allocations.Select(x => $"{x.ReceiptNumber,-24} {x.AmountApplied,12:N2}  due {x.RemainingBalance:N2}"));
        return $"CITY FISH LANDING TERMINAL{Environment.NewLine}{title}{Environment.NewLine}Customer: {outcome.BuyerName}{Environment.NewLine}Reference: {outcome.PaymentReference}{Environment.NewLine}{Environment.NewLine}{lines}{Environment.NewLine}{Environment.NewLine}Cash received:  ₱{outcome.AmountReceived:N2}{Environment.NewLine}Applied:        ₱{outcome.AmountApplied:N2}{Environment.NewLine}Change:         ₱{outcome.Change:N2}{Environment.NewLine}Balance after:  ₱{outcome.RemainingBalance:N2}{Environment.NewLine}{Environment.NewLine}DEMO RECEIPT • NOT VALID FOR TERMINAL OPERATIONS";
    }

    private static void Replace<T>(ObservableCollection<T> destination, IEnumerable<T> items)
    {
        var rows = items as IReadOnlyList<T> ?? items.ToList();
        if (destination.SequenceEqual(rows)) return;
        destination.Clear();
        foreach (var item in rows) destination.Add(item);
    }
}
