using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Globalization;
#if ANDROID
using Android.Media;
#endif

namespace SwimCoach;

public partial class MainPage : ContentPage
{
    private readonly Stopwatch _stopwatch = new();
    private IDispatcherTimer? _clockTimer;
    private string _lastRenderedTimeText = string.Empty;
    private readonly List<Athlete> _athletes = new();
    private readonly List<TrainingSession> _sessions = new();
    private string? _lastSelectedAthleteId;
    private readonly List<TimeSpan> _laps = new();
    private TimeSpan? _streamlineTime;

    private readonly string _dataFile = Path.Combine(FileSystem.AppDataDirectory, "swim-training-data.json");

    // Replace these with your personal profile URLs before publishing.
    private const string FacebookProfileUrl = "https://www.facebook.com/SwimKruBig";
    private const string TikTokProfileUrl = "https://www.tiktok.com/@atkck";

    private Picker _athletePicker = null!;
    private Entry _athleteEntry = null!;
    private DatePicker _athleteBirthDatePicker = null!;
    private Picker _distancePicker = null!;
    private Entry _customDistanceEntry = null!;
    private Picker _strokePicker = null!;
    private VerticalStackLayout _athleteManagementBody = null!;
    private Label _athleteSummaryLabel = null!;
    private Button _athleteCollapseButton = null!;
    private VerticalStackLayout _swimSetupBody = null!;
    private Label _swimSetupSummaryLabel = null!;
    private Button _swimSetupCollapseButton = null!;
    private Label _timeLabel = null!;
    private Label _stopwatchResultLabel = null!;
    private Picker _stopwatchAthletePicker = null!;
    private Label _stopwatchEventLabel = null!;
    private Label _personalBestAthleteLabel = null!;
    private Label _performanceAthleteLabel = null!;
    private Label _statusLabel = null!;
    private Label _streamlineLabel = null!;
    private VerticalStackLayout _lapList = null!;
    private Picker _historyLimitPicker = null!;
    private Label _historyTitleLabel = null!;
    private Button _historyAllAthletesButton = null!;
    private bool _showAllHistory;
    private bool _isHistoryEditMode;
    private Button _historyEditButton = null!;
    private Button _historyClearSelectedButton = null!;
    private Button _historyClearAllButton = null!;
    private VerticalStackLayout _historyList = null!;
    private VerticalStackLayout _personalBestList = null!;
    private Button _personalBestCollapseButton = null!;
    private bool _isPersonalBestCollapsed;
    private bool _hasInitializedPersonalBestCollapse;
    private Button _performanceCollapseButton = null!;
    private VerticalStackLayout _performanceChartBody = null!;
    private bool _isPerformanceChartCollapsed = true;
    private Picker _performanceEventPicker = null!;
    private Picker _performancePeriodPicker = null!;
    private GraphicsView _performanceChartView = null!;
    private Label _performanceChartInfo = null!;
    private bool _isRefreshingPerformanceChart;
    private readonly HashSet<string> _selectedHistoryIds = new();
    private Border _startSoundButton = null!;
    private Border _startImmediateButton = null!;
    private Label _startSoundLabel = null!;
    private Label _startImmediateLabel = null!;
    private Button _pauseButton = null!;
    private Button _resumeButton = null!;
    private Button _streamlineButton = null!;
    private Button _lapButton = null!;
    private Button _saveButton = null!;

    private bool _isStartingSequence;
    private bool _startAudioReady;
#if ANDROID
    private MediaPlayer? _takeYourMarksPlayer;
    private MediaPlayer? _buzzerPlayer;
#endif

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AppUpdateService.CheckOnLaunchAsync(this);
    }

    public MainPage()
    {
        InitializeComponent();
        Title = $"SwimCoach by KruBig v{AppInfo.Current.VersionString}";
        Application.Current!.UserAppTheme = AppTheme.Dark;
        BuildInterface();
        UpdateStopwatchEventLabel();
        LoadData();
        RefreshAthletes();
        // Collapse Athlete Management on startup whenever at least one athlete is saved on this device.
        SetAthleteManagementCollapsed(_athletes.Count > 0);
        RefreshHistory();
        RefreshPersonalBests();
        RefreshPerformanceChart();
        UpdateTimerDisplay();
        UpdateTimerButtons();
#if ANDROID
        // Load and prepare both real sound files before the user presses START.
        _ = InitializeStartAudioAsync();
#else
        _startAudioReady = true;
        UpdateTimerButtons();
#endif
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (_startSoundButton is null || _startImmediateButton is null || width <= 0) return;

        // Custom Border + Label controls support true multi-line text on Android.
        bool narrowScreen = width < 600;
        _startSoundLabel.Text = narrowScreen ? "START\nWITH SOUND" : "START WITH SOUND";
        _startImmediateLabel.Text = narrowScreen ? "START\nNOW" : "START NOW";
        _startSoundLabel.FontSize = narrowScreen ? 16 : 17;
        _startImmediateLabel.FontSize = narrowScreen ? 16 : 17;
        _startSoundButton.HeightRequest = narrowScreen ? 92 : 76;
        _startImmediateButton.HeightRequest = narrowScreen ? 92 : 76;
    }

    private void BuildInterface()
    {
        var page = new VerticalStackLayout { Padding = new Thickness(18, 18), Spacing = 14 };

        var athleteCard = MakeCard();
        var athleteHeader = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            VerticalOptions = LayoutOptions.Center
        };
        athleteHeader.Add(SectionTitleWithIcon("Athlete Management", "👥", "#38BDF8"), 0, 0);
        _athleteCollapseButton = new Button { Text = "−", WidthRequest = 38, HeightRequest = 36, Padding = 0, FontSize = 20, BackgroundColor = Color.FromArgb("#374151"), TextColor = Colors.White };
        _athleteSummaryLabel = new Label { Text = "Selected: None", FontSize = 13, TextColor = Color.FromArgb("#B8C4D0"), IsVisible = false };
        _athleteCollapseButton.Clicked += (_, _) =>
        {
            bool collapsed = _athleteManagementBody.IsVisible;
            SetAthleteManagementCollapsed(collapsed);
        };
        _athleteCollapseButton.HorizontalOptions = LayoutOptions.End;
        athleteHeader.Add(_athleteCollapseButton, 1, 0);
        athleteCard.Add(athleteHeader);
        athleteCard.Add(_athleteSummaryLabel);
        _athleteManagementBody = new VerticalStackLayout { Spacing = 10 };
        _athletePicker = new Picker { Title = "Select Athlete", TextColor = Color.FromArgb("#E5E7EB"), BackgroundColor = Color.FromArgb("#303030") };
        _athletePicker.SelectedIndexChanged += (_, _) =>
        {
            if (_athletePicker.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count)
            {
                var selectedAthlete = _athletes[_athletePicker.SelectedIndex];
                _athleteEntry.Text = selectedAthlete.Name;
                _athleteBirthDatePicker.Date = selectedAthlete.BirthDate ?? DateTime.Today;
                _lastSelectedAthleteId = selectedAthlete.Id;
            }
            UpdateAthleteSummary();
            UpdateStopwatchAthleteLabel();
            RefreshHistory();
            RefreshPersonalBests();
            RefreshPerformanceChart();
            SaveData();
        };
        _athleteManagementBody.Add(_athletePicker);

        var athleteNameRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 10,
            VerticalOptions = LayoutOptions.Center
        };
        athleteNameRow.Add(new Label { Text = "Name:", TextColor = Color.FromArgb("#E5E7EB"), VerticalOptions = LayoutOptions.Center, FontSize = 14 }, 0, 0);
        _athleteEntry = new Entry { Placeholder = "Enter athlete name", BackgroundColor = Color.FromArgb("#303030"), TextColor = Color.FromArgb("#E5E7EB") };
        athleteNameRow.Add(_athleteEntry, 1, 0);
        _athleteManagementBody.Add(athleteNameRow);

        var athleteBirthDateRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 10,
            VerticalOptions = LayoutOptions.Center
        };
        athleteBirthDateRow.Add(new Label { Text = "Date of Birth:", TextColor = Color.FromArgb("#E5E7EB"), VerticalOptions = LayoutOptions.Center, FontSize = 14 }, 0, 0);
        _athleteBirthDatePicker = new DatePicker
        {
            Date = DateTime.Today,
            MaximumDate = DateTime.Today,
            Format = "dd/MM/yyyy",
            TextColor = Color.FromArgb("#E5E7EB"),
            BackgroundColor = Color.FromArgb("#303030")
        };
        athleteBirthDateRow.Add(_athleteBirthDatePicker, 1, 0);
        _athleteManagementBody.Add(athleteBirthDateRow);

        var athleteActions = new HorizontalStackLayout { Spacing = 8 };
        athleteActions.Add(ActionButton("Add Athlete", "#147D64", AddAthlete));
        athleteActions.Add(ActionButton("Update", "#2864A5", UpdateAthlete));
        athleteActions.Add(ActionButton("Delete", "#B84040", DeleteAthlete));
        _athleteManagementBody.Add(athleteActions);
        athleteCard.Add(_athleteManagementBody);
        page.Add(athleteCard);

        var setupCard = MakeCard();
        var setupHeader = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            VerticalOptions = LayoutOptions.Center
        };
        setupHeader.Add(SectionTitleWithIcon("Swim Setup", "🌊", "#22D3EE"), 0, 0);
        _swimSetupCollapseButton = new Button { Text = "+", WidthRequest = 38, HeightRequest = 36, Padding = 0, FontSize = 20, BackgroundColor = Color.FromArgb("#374151"), TextColor = Colors.White };
        _swimSetupSummaryLabel = new Label { Text = "Freestyle · 25 m", FontSize = 13, TextColor = Color.FromArgb("#B8C4D0"), IsVisible = true };
        _swimSetupCollapseButton.Clicked += (_, _) =>
        {
            bool collapsed = _swimSetupBody.IsVisible;
            _swimSetupBody.IsVisible = !collapsed;
            _swimSetupSummaryLabel.IsVisible = collapsed;
            _swimSetupCollapseButton.Text = collapsed ? "+" : "−";
            UpdateSwimSetupSummary();
        };
        _swimSetupCollapseButton.HorizontalOptions = LayoutOptions.End;
        setupHeader.Add(_swimSetupCollapseButton, 1, 0);
        setupCard.Add(setupHeader);
        setupCard.Add(_swimSetupSummaryLabel);
        _swimSetupBody = new VerticalStackLayout { Spacing = 10, IsVisible = false };
        _swimSetupBody.Add(new Label { Text = "Select Distance", FontSize = 13, TextColor = Color.FromArgb("#B8C4D0") });
        _distancePicker = new Picker { Title = "Select Distance", TextColor = Color.FromArgb("#E5E7EB"), BackgroundColor = Color.FromArgb("#303030") };
        _distancePicker.ItemsSource = new List<string> { "25 m", "50 m", "100 m", "200 m", "400 m", "800 m", "1500 m", "Other" };
        _distancePicker.SelectedIndex = 0;
        _customDistanceEntry = new Entry
        {
            Placeholder = "Enter distance in meters",
            Keyboard = Keyboard.Numeric,
            TextColor = Color.FromArgb("#E5E7EB"),
            PlaceholderColor = Color.FromArgb("#9CA3AF"),
            BackgroundColor = Color.FromArgb("#303030"),
            IsVisible = false
        };
        _distancePicker.SelectedIndexChanged += (_, _) =>
        {
            _customDistanceEntry.IsVisible = _distancePicker.SelectedItem?.ToString() == "Other";
            UpdateSwimSetupSummary();
        };
        _customDistanceEntry.TextChanged += (_, _) => UpdateSwimSetupSummary();
        _swimSetupBody.Add(_distancePicker);
        _swimSetupBody.Add(_customDistanceEntry);

        _swimSetupBody.Add(new Label { Text = "Select Stroke", FontSize = 13, TextColor = Color.FromArgb("#B8C4D0") });
        _strokePicker = new Picker { Title = "Select Stroke", TextColor = Color.FromArgb("#E5E7EB"), BackgroundColor = Color.FromArgb("#303030") };
        _strokePicker.ItemsSource = new List<string> { "Freestyle", "Butterfly", "Breaststroke", "Backstroke", "IM", "Other" };
        _strokePicker.SelectedIndex = 0;
        _strokePicker.SelectedIndexChanged += (_, _) => UpdateSwimSetupSummary();
        _swimSetupBody.Add(_strokePicker);
        setupCard.Add(_swimSetupBody);
        page.Add(setupCard);

        var timerCard = MakeCard();
        var stopwatchHeader = new VerticalStackLayout { Spacing = 4 };

        var stopwatchTitleRow = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 6,
            VerticalOptions = LayoutOptions.Center
        };
        var stopwatchTitle = SectionTitleWithIcon("Stopwatch", "⏱", "#38BDF8");
        stopwatchTitle.VerticalOptions = LayoutOptions.Center;
        stopwatchTitleRow.Add(stopwatchTitle, 0, 0);
        _stopwatchEventLabel = new Label
        {
            Text = "Freestyle · 25 m",
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#7DD3FC"),
            VerticalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation
        };
        stopwatchTitleRow.Add(_stopwatchEventLabel, 1, 0);

        var stopwatchHelpButton = new Button
        {
            Text = "?",
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            Padding = new Thickness(0),
            WidthRequest = 26,
            HeightRequest = 26,
            MinimumWidthRequest = 26,
            MinimumHeightRequest = 26,
            CornerRadius = 13,
            BackgroundColor = Color.FromArgb("#365B91"),
            TextColor = Colors.White,
            VerticalOptions = LayoutOptions.Center
        };
        stopwatchHelpButton.Clicked += async (_, _) =>
            await DisplayAlertAsync(
                "START WITH SOUND",
                "START WITH SOUND will randomly delay 0.8 - 2.3 seconds before the buzzer sounds.",
                "OK");
        stopwatchTitleRow.Add(stopwatchHelpButton, 2, 0);
        stopwatchHeader.Add(stopwatchTitleRow);

        _stopwatchAthletePicker = new Picker
        {
            Title = "Select Athlete for Stopwatch",
            FontSize = 14,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#7DD3FC"),
            BackgroundColor = Color.FromArgb("#303030"),
            HorizontalOptions = LayoutOptions.Fill
        };
        _stopwatchAthletePicker.SelectedIndexChanged += (_, _) =>
        {
            int index = _stopwatchAthletePicker.SelectedIndex;
            if (index >= 0 && index < _athletes.Count && _athletePicker.SelectedIndex != index)
                _athletePicker.SelectedIndex = index;
        };
        stopwatchHeader.Add(_stopwatchAthletePicker);
        timerCard.Add(stopwatchHeader);

        _timeLabel = new Label
        {
            Text = "00:00.00",
            FontSize = 60,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = Color.FromArgb("#F1F5F9")
        };
        timerCard.Add(_timeLabel);

        _stopwatchResultLabel = new Label
        {
            Text = "",
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = Color.FromArgb("#AAB6C3"),
            IsVisible = false
        };
        timerCard.Add(_stopwatchResultLabel);

        _statusLabel = new Label
        {
            Text = "Ready",
            FontSize = 13,
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = Color.FromArgb("#AAB6C3")
        };
        timerCard.Add(_statusLabel);

        _streamlineLabel = new Label
        {
            Text = "Streamline: --:--.--",
            FontSize = 15,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = Color.FromArgb("#67D3E6")
        };
        timerCard.Add(_streamlineLabel);

        var startChoices = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 12
        };
        _startSoundButton = StartModeButton("START WITH SOUND", "#3B82F6", StartTimerWithSound, out _startSoundLabel);
        _startImmediateButton = StartModeButton("START NOW", "#2864A5", StartTimerImmediately, out _startImmediateLabel);
        _pauseButton = LargeControlButton("PAUSE / STOP", "#DC2626", PauseTimer);
        _resumeButton = ActionButton("RESUME", "#2864A5", ResumeTimer);
        _streamlineButton = LargeControlButton("STREAMLINE", "#0E7490", RecordStreamline);
        _lapButton = LargeControlButton("LAP", "#164E63", RecordLap);
        startChoices.Add(_startSoundButton, 0, 0);
        startChoices.Add(_startImmediateButton, 1, 0);
        timerCard.Add(startChoices);

        // LAP and STREAMLINE share the row directly above PAUSE / STOP.
        // LAP stays on the left; STREAMLINE is on the right.
        var splitActions = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 12
        };
        splitActions.Add(_lapButton, 0, 0);
        splitActions.Add(_streamlineButton, 1, 0);
        timerCard.Add(splitActions);

        // Add a deliberately large safety gap so PAUSE / STOP is not accidentally
        // tapped while recording LAP or STREAMLINE during an athlete's swim.
        _pauseButton.Margin = new Thickness(0, 34, 0, 0);
        timerCard.Add(_pauseButton);

        // Keep RESUME and RESET at their original compact ActionButton size.
        var secondaryActions = new HorizontalStackLayout { Spacing = 8 };
        secondaryActions.Add(_resumeButton);
        secondaryActions.Add(ActionButton("RESET", "#68798B", ResetTimer));
        timerCard.Add(secondaryActions);

        _saveButton = ActionButton("SAVE", "#147D64", SaveSession);
        _saveButton.FontSize = 17;
        _saveButton.FontAttributes = FontAttributes.Bold;
        timerCard.Add(_saveButton);

        timerCard.Add(new Label
        {
            Text = "Please save before proceeding to the next session.",
            FontSize = 12,
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = Color.FromArgb("#FBBF24")
        });

        page.Add(timerCard);

        var lapCard = MakeCard();
        lapCard.Add(SectionTitleWithIcon("Laps", "⏱¹", "#22D3EE"));
        _lapList = new VerticalStackLayout { Spacing = 5 };
        lapCard.Add(_lapList);
        page.Add(lapCard);

        var personalBestCard = MakeCard();
        var personalBestHeader = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8,
            VerticalOptions = LayoutOptions.Center
        };
        var personalBestTitle = SectionTitleWithIcon("Personal Best (PB)", "🏆", "#FBBF24");
        personalBestTitle.VerticalOptions = LayoutOptions.Center;
        _personalBestAthleteLabel = new Label
        {
            Text = "",
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#FDE68A"),
            VerticalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation
        };
        var personalBestTitleColumn = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        personalBestTitleColumn.Add(personalBestTitle);
        _personalBestAthleteLabel.Margin = new Thickness(43, -2, 0, 0);
        personalBestTitleColumn.Add(_personalBestAthleteLabel);
        personalBestHeader.Add(personalBestTitleColumn, 0, 0);
        _personalBestCollapseButton = new Button
        {
            Text = "−",
            FontSize = 12,
            Padding = new Thickness(12, 5),
            HeightRequest = 34,
            BackgroundColor = Color.FromArgb("#374151"),
            TextColor = Color.FromArgb("#E5E7EB"),
            CornerRadius = 8
        };
        _personalBestCollapseButton.Clicked += (_, _) =>
        {
            _isPersonalBestCollapsed = !_isPersonalBestCollapsed;
            _personalBestList.IsVisible = !_isPersonalBestCollapsed;
            _personalBestCollapseButton.Text = _isPersonalBestCollapsed ? "+" : "−";
        };
        personalBestHeader.Add(_personalBestCollapseButton, 1, 0);
        personalBestCard.Add(personalBestHeader);
        _personalBestList = new VerticalStackLayout { Spacing = 6 };
        personalBestCard.Add(_personalBestList);
        page.Add(personalBestCard);

        var performanceCard = MakeCard();
        var performanceHeader = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8,
            VerticalOptions = LayoutOptions.Center
        };
        var performanceTitle = SectionTitleWithIcon("Performance Chart", "📈", "#34D399");
        performanceTitle.VerticalOptions = LayoutOptions.Center;
        _performanceAthleteLabel = new Label
        {
            Text = "",
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#A7F3D0"),
            VerticalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation
        };
        var performanceTitleColumn = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        performanceTitleColumn.Add(performanceTitle);
        _performanceAthleteLabel.Margin = new Thickness(43, -2, 0, 0);
        performanceTitleColumn.Add(_performanceAthleteLabel);
        performanceHeader.Add(performanceTitleColumn, 0, 0);
        _performanceCollapseButton = new Button
        {
            Text = "+",
            FontSize = 12,
            Padding = new Thickness(12, 5),
            HeightRequest = 34,
            BackgroundColor = Color.FromArgb("#374151"),
            TextColor = Color.FromArgb("#E5E7EB"),
            CornerRadius = 8
        };
        _performanceCollapseButton.Clicked += (_, _) =>
        {
            _isPerformanceChartCollapsed = !_isPerformanceChartCollapsed;
            _performanceChartBody.IsVisible = !_isPerformanceChartCollapsed;
            _performanceCollapseButton.Text = _isPerformanceChartCollapsed ? "+" : "−";
        };
        performanceHeader.Add(_performanceCollapseButton, 1, 0);
        performanceCard.Add(performanceHeader);
        _performanceChartBody = new VerticalStackLayout { Spacing = 8, IsVisible = false };
        var performanceFilters = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 8
        };
        _performanceEventPicker = new Picker
        {
            Title = "Event", FontSize = 12, BackgroundColor = Color.FromArgb("#303030"),
            TextColor = Color.FromArgb("#E5E7EB"), HorizontalOptions = LayoutOptions.Fill
        };
        _performanceEventPicker.SelectedIndexChanged += (_, _) => RefreshPerformanceChart();
        _performancePeriodPicker = new Picker
        {
            Title = "Period", FontSize = 12, BackgroundColor = Color.FromArgb("#303030"),
            TextColor = Color.FromArgb("#E5E7EB"), HorizontalOptions = LayoutOptions.Fill,
            ItemsSource = new List<string> { "Daily", "Last 7 Days", "1 Month", "2 Months", "3 Months", "6 Months", "1 Year", "All Time" },
            SelectedIndex = 1
        };
        _performancePeriodPicker.SelectedIndexChanged += (_, _) => RefreshPerformanceChart();
        performanceFilters.Add(_performanceEventPicker, 0, 0);
        performanceFilters.Add(_performancePeriodPicker, 1, 0);
        _performanceChartBody.Add(performanceFilters);
        _performanceChartInfo = new Label
        {
            Text = "Select an athlete to view performance.", FontSize = 12,
            TextColor = Color.FromArgb("#B8C4D0")
        };
        _performanceChartBody.Add(_performanceChartInfo);
        _performanceChartView = new GraphicsView
        {
            HeightRequest = 220,
            Drawable = new PerformanceChartDrawable(),
            BackgroundColor = Color.FromArgb("#202020")
        };
        _performanceChartBody.Add(_performanceChartView);
        performanceCard.Add(_performanceChartBody);
        page.Add(performanceCard);

        var historyCard = MakeCard();
        var historyHeader = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 6,
            VerticalOptions = LayoutOptions.Center
        };
        var historyTitleColumn = new VerticalStackLayout
        {
            Spacing = 3,
            VerticalOptions = LayoutOptions.Center
        };
        var historyTitle = SectionTitleWithIcon("Swim History", "🕒", "#60A5FA");
        historyTitle.VerticalOptions = LayoutOptions.Center;
        historyTitleColumn.Add(historyTitle);

        var historyCountBadge = new Border
        {
            Padding = new Thickness(8, 2),
            Margin = new Thickness(58, 0, 0, 0),
            BackgroundColor = Color.FromArgb("#263449"),
            Stroke = Color.FromArgb("#3B5D82"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            HorizontalOptions = LayoutOptions.Start
        };
        _historyTitleLabel = new Label
        {
            Text = "0 RECORDS",
            FontSize = 10,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#93C5FD"),
            VerticalTextAlignment = TextAlignment.Center
        };
        historyCountBadge.Content = _historyTitleLabel;
        historyTitleColumn.Add(historyCountBadge);
        historyHeader.Add(historyTitleColumn, 0, 0);

        _historyLimitPicker = new Picker
        {
            Title = "Show",
            ItemsSource = new List<string> { "10", "20", "30", "50", "80", "100", "All" },
            SelectedIndex = 0,
            WidthRequest = 56,
            MinimumWidthRequest = 56,
            FontSize = 13,
            BackgroundColor = Color.FromArgb("#303030"),
            TextColor = Color.FromArgb("#E5E7EB"),
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center
        };
        _historyLimitPicker.SelectedIndexChanged += (_, _) => RefreshHistory();
        historyHeader.Add(_historyLimitPicker, 1, 0);

        _historyAllAthletesButton = new Button
        {
            Text = "All Ath.",
            FontSize = 10,
            Padding = new Thickness(4, 4),
            HeightRequest = 34,
            WidthRequest = 66,
            MinimumWidthRequest = 66,
            CornerRadius = 8,
            BackgroundColor = Color.FromArgb("#365B91"),
            TextColor = Colors.White,
            VerticalOptions = LayoutOptions.Center
        };
        _historyAllAthletesButton.Clicked += (_, _) =>
        {
            _showAllHistory = !_showAllHistory;
            UpdateHistoryModeButton();
            RefreshHistory();
        };
        historyHeader.Add(_historyAllAthletesButton, 2, 0);
        historyCard.Add(historyHeader);

        var historyActions = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 6
        };
        historyActions.Add(ActionButton("Export CSV", "#147D64", ExportHistoryCsv), 0, 0);
        historyActions.Add(ActionButton("Import CSV", "#2864A5", ImportHistoryCsv), 1, 0);
        _historyEditButton = ActionButton("Edit History", "#365B91", ToggleHistoryEditMode);
        historyActions.Add(_historyEditButton, 2, 0);
        historyCard.Add(historyActions);

        var historyEditActions = new HorizontalStackLayout { Spacing = 8 };
        _historyClearSelectedButton = ActionButton("Clear", "#B84040", ClearSelectedHistory);
        _historyClearAllButton = ActionButton("Clear All", "#8F2525", ClearHistory);
        _historyClearSelectedButton.IsVisible = false;
        _historyClearAllButton.IsVisible = false;
        historyEditActions.Add(_historyClearSelectedButton);
        historyEditActions.Add(_historyClearAllButton);
        historyCard.Add(historyEditActions);
        _historyList = new VerticalStackLayout { Spacing = 8 };
        historyCard.Add(_historyList);
        UpdateHistoryModeButton();
        page.Add(historyCard);

        // Support & Follow: optional developer support and social profile links.
        var supportCard = MakeCard();
        var supportHeader = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            VerticalOptions = LayoutOptions.Center
        };
        supportHeader.Add(SectionTitleWithIcon("Support & Follow", "♥", "#FB7185"), 0, 0);
        var supportCollapseButton = new Button
        {
            Text = "+", WidthRequest = 38, HeightRequest = 36, Padding = 0,
            FontSize = 20, BackgroundColor = Color.FromArgb("#374151"), TextColor = Colors.White,
            HorizontalOptions = LayoutOptions.End
        };
        var supportCollapsedSummary = new Label
        {
            Text = "Developed by KruBig KhonKaen.",
            FontSize = 13, TextColor = Color.FromArgb("#B8C4D0"), IsVisible = true
        };
        var supportBody = new VerticalStackLayout { Spacing = 10, IsVisible = false };
        supportCollapseButton.Clicked += (_, _) =>
        {
            bool collapsing = supportBody.IsVisible;
            supportBody.IsVisible = !collapsing;
            supportCollapsedSummary.IsVisible = collapsing;
            supportCollapseButton.Text = collapsing ? "+" : "−";
        };
        supportHeader.Add(supportCollapseButton, 1, 0);
        supportCard.Add(supportHeader);
        supportCard.Add(supportCollapsedSummary);
        supportBody.Add(new Label
        {
            Text = "Swim Coach is free to use. Follow the developer for swimming-related content, useful tips, and app updates.",
            FontSize = 13,
            TextColor = Color.FromArgb("#B8C4D0")
        });

        var supportButton = ActionButton("♥  Support (Coming Soon)", "#4B5563", () => { });
        supportButton.IsEnabled = false;
        supportButton.Opacity = 0.65;
        supportBody.Add(supportButton);

        // Facebook follow button: distinct navy background with a clearly recognizable Facebook-blue icon badge.
        var facebookButton = new Border
        {
            BackgroundColor = Color.FromArgb("#182B43"),
            Stroke = Color.FromArgb("#426DA6"),
            StrokeThickness = 1.5,
            HeightRequest = 58,
            Padding = new Thickness(12, 6),
            HorizontalOptions = LayoutOptions.Fill,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(14) }
        };
        var facebookLayout = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12,
            VerticalOptions = LayoutOptions.Center
        };
        var facebookLogoBadge = new Border
        {
            BackgroundColor = Color.FromArgb("#1877F2"),
            WidthRequest = 38, HeightRequest = 38,
            Stroke = Colors.Transparent,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(10) },
            Content = new Label { Text = "f", FontSize = 30, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, -2, 0, -5) }
        };
        facebookLayout.Add(facebookLogoBadge, 0, 0);
        facebookLayout.Add(new Label { Text = "Follow on Facebook", FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#EAF2FF"), VerticalTextAlignment = TextAlignment.Center }, 1, 0);
        facebookLayout.Add(new Label { Text = "↗", FontSize = 18, TextColor = Color.FromArgb("#9BBDE5"), VerticalTextAlignment = TextAlignment.Center }, 2, 0);
        facebookButton.Content = facebookLayout;
        facebookButton.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => await OpenSocialLinkAsync(FacebookProfileUrl)) });
        facebookButton.IsEnabled = !string.IsNullOrWhiteSpace(FacebookProfileUrl);
        supportBody.Add(facebookButton);

        // TikTok button: neutral charcoal card with a high-contrast, cyan/pink/white music-note mark.
        var tiktokButton = new Border
        {
            BackgroundColor = Color.FromArgb("#222329"),
            Stroke = Color.FromArgb("#777982"),
            StrokeThickness = 1.5,
            HeightRequest = 58,
            Padding = new Thickness(12, 6),
            HorizontalOptions = LayoutOptions.Fill,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(14) }
        };
        var tiktokLayout = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12,
            VerticalOptions = LayoutOptions.Center
        };
        var tiktokLogoBadge = new Border
        {
            BackgroundColor = Color.FromArgb("#080808"),
            WidthRequest = 38, HeightRequest = 38,
            Stroke = Color.FromArgb("#414148"),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(10) },
            Content = new Grid
            {
                Children =
                {
                    new Label { Text = "♪", FontSize = 27, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#25F4EE"), HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center, TranslationX = -1, TranslationY = -1 },
                    new Label { Text = "♪", FontSize = 27, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#FE2C55"), HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center, TranslationX = 1, TranslationY = 1 },
                    new Label { Text = "♪", FontSize = 27, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center }
                }
            }
        };
        tiktokLayout.Add(tiktokLogoBadge, 0, 0);
        tiktokLayout.Add(new Label { Text = "Follow on TikTok", FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#F5F5F7"), VerticalTextAlignment = TextAlignment.Center }, 1, 0);
        tiktokLayout.Add(new Label { Text = "↗", FontSize = 18, TextColor = Color.FromArgb("#B5B5BC"), VerticalTextAlignment = TextAlignment.Center }, 2, 0);
        tiktokButton.Content = tiktokLayout;
        tiktokButton.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => await OpenSocialLinkAsync(TikTokProfileUrl)) });
        tiktokButton.IsEnabled = !string.IsNullOrWhiteSpace(TikTokProfileUrl);
        supportBody.Add(tiktokButton);

        // App version label displayed directly below the TikTok button.
        var appVersionLabel = new Label
        {
            Text = $"Version {AppInfo.Current.VersionString}",
            FontSize = 11,
            TextColor = Color.FromArgb("#8B95A7"),
            HorizontalTextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        };
        supportBody.Add(appVersionLabel);

        supportCard.Add(supportBody);
        page.Add(supportCard);

        page.BackgroundColor = Colors.Black;
        var scroll = new ScrollView { BackgroundColor = Colors.Black, Content = page };
        Content = scroll;
    }

    private void SetAthleteManagementCollapsed(bool collapsed)
    {
        if (_athleteManagementBody is null || _athleteSummaryLabel is null || _athleteCollapseButton is null)
            return;

        _athleteManagementBody.IsVisible = !collapsed;
        _athleteSummaryLabel.IsVisible = collapsed;
        _athleteCollapseButton.Text = collapsed ? "+" : "−";
        UpdateAthleteSummary();
    }

    private async Task OpenSocialLinkAsync(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            await Launcher.Default.OpenAsync(new Uri(url));
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to Open Link", ex.Message, "OK");
        }
    }

    private void StartClockLoop()
    {
        StopClockLoop();

        _clockTimer = Dispatcher.CreateTimer();
        _clockTimer.Interval = TimeSpan.FromMilliseconds(50);
        _clockTimer.IsRepeating = true;
        _clockTimer.Tick += (_, _) =>
        {
            if (!_stopwatch.IsRunning)
            {
                StopClockLoop();
                return;
            }

            UpdateTimerDisplay();
        };

        _clockTimer.Start();
    }

    private void StopClockLoop()
    {
        if (_clockTimer is null)
            return;

        _clockTimer.Stop();
        _clockTimer = null;
    }

    private void UpdateAthleteSummary()
    {
        if (_athleteSummaryLabel is null || _athletePicker is null) return;
        var name = (_athletePicker.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count)
            ? _athletes[_athletePicker.SelectedIndex].Name : "None";
        _athleteSummaryLabel.Text = $"Selected: {name}";
    }

    private static int CalculateAge(DateTime birthDate, DateTime asOfDate)
    {
        birthDate = birthDate.Date;
        asOfDate = asOfDate.Date;
        int age = asOfDate.Year - birthDate.Year;
        if (birthDate > asOfDate.AddYears(-age)) age--;
        return age;
    }

    private void UpdateStopwatchAthleteLabel()
    {
        if (_stopwatchAthletePicker is null || _athletePicker is null) return;

        int selectedIndex = _athletePicker.SelectedIndex;
        _stopwatchAthletePicker.ItemsSource = _athletes.Select(a =>
        {
            if (!a.BirthDate.HasValue) return a.Name;
            int age = CalculateAge(a.BirthDate.Value, DateTime.Today);
            return $"{a.Name} - {age}Y";
        }).ToList();

        _stopwatchAthletePicker.SelectedIndex =
            selectedIndex >= 0 && selectedIndex < _athletes.Count ? selectedIndex : -1;
    }

    private void UpdateSwimSetupSummary()
    {
        if (_swimSetupSummaryLabel is null) return;
        var stroke = _strokePicker?.SelectedItem?.ToString() ?? "Unselected stroke";
        var distance = GetSelectedDistance();
        _swimSetupSummaryLabel.Text = $"{stroke} · {distance}";
        UpdateStopwatchEventLabel();
    }

    private string GetSelectedDistance()
    {
        var selected = _distancePicker?.SelectedItem?.ToString();
        if (selected != "Other") return selected ?? "Unselected distance";

        var customText = _customDistanceEntry?.Text?.Trim();
        return int.TryParse(customText, NumberStyles.None, CultureInfo.InvariantCulture, out int meters) && meters > 0
            ? $"{meters} m"
            : "Other";
    }

    private static int GetEventSortOrder(string? distance, string? stroke)
    {
        string normalizedStroke = (stroke ?? "").Trim();
        string normalizedDistance = (distance ?? "").Trim();
        if (normalizedStroke.Equals("Other", StringComparison.OrdinalIgnoreCase) ||
            normalizedDistance.Equals("Other", StringComparison.OrdinalIgnoreCase))
            return 10000;

        string numericDistance = normalizedDistance.Replace("m", "", StringComparison.OrdinalIgnoreCase).Trim();
        if (!int.TryParse(numericDistance, NumberStyles.None, CultureInfo.InvariantCulture, out int meters))
            return 9000;

        int strokeOrder = normalizedStroke.ToLowerInvariant() switch
        {
            "freestyle" => 0,
            "butterfly" => 1,
            "breaststroke" => 2,
            "backstroke" => 3,
            "im" when meters == 100 => 0,
            "im" when meters == 200 => 0,
            _ => 50
        };

        if (meters == 25 && strokeOrder <= 3) return strokeOrder;
        if (meters == 50 && strokeOrder <= 3) return 4 + strokeOrder;
        if (normalizedStroke.Equals("IM", StringComparison.OrdinalIgnoreCase) && meters == 100) return 8;
        if (normalizedStroke.Equals("IM", StringComparison.OrdinalIgnoreCase) && meters == 200) return 9;

        return 100 + meters;
    }

    private void UpdateStopwatchEventLabel()
    {
        if (_stopwatchEventLabel is null) return;
        var stroke = _strokePicker?.SelectedItem?.ToString() ?? "—";
        var distance = GetSelectedDistance();
        _stopwatchEventLabel.Text = $"{stroke} · {distance}";
    }

    private void UpdateAthleteHeaderLabels()
    {
        if (_athletePicker is null) return;

        var athlete = (_athletePicker.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count)
            ? _athletes[_athletePicker.SelectedIndex]
            : null;

        string display = athlete is null
            ? "Select athlete"
            : athlete.BirthDate.HasValue
                ? $"{athlete.Name} · {CalculateAge(athlete.BirthDate.Value, DateTime.Today)}Y"
                : $"{athlete.Name} · Age —";

        if (_personalBestAthleteLabel is not null)
            _personalBestAthleteLabel.Text = display;
        if (_performanceAthleteLabel is not null)
            _performanceAthleteLabel.Text = display;
    }

    private static VerticalStackLayout MakeCard() => new()
    {
        Padding = 14,
        Spacing = 10,
        BackgroundColor = Color.FromArgb("#202020")
    };

    private static HorizontalStackLayout SectionTitleWithIcon(string title, string icon, string accentColor)
    {
        var iconLabel = new Label
        {
            Text = icon,
            FontSize = icon == "♥" ? 20 : 18,
            TextColor = Color.FromArgb(accentColor),
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };
        var iconBadge = new Border
        {
            WidthRequest = 34,
            HeightRequest = 34,
            Padding = 0,
            BackgroundColor = Color.FromArgb(accentColor).MultiplyAlpha(0.13f),
            Stroke = Color.FromArgb(accentColor).MultiplyAlpha(0.38f),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(10) },
            Content = iconLabel,
            VerticalOptions = LayoutOptions.Center
        };
        return new HorizontalStackLayout
        {
            Spacing = 9,
            VerticalOptions = LayoutOptions.Center,
            Children = { iconBadge, SectionTitle(title) }
        };
    }

    private static Label SectionTitle(string text) => new()
    {
        Text = text,
        FontSize = 18,
        FontAttributes = FontAttributes.Bold,
        TextColor = Color.FromArgb("#F1F5F9")
    };

    private static Border StartModeButton(string text, string color, Action action, out Label label)
    {
        label = new Label
        {
            Text = text,
            FontSize = 17,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.White,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.WordWrap,
            Padding = new Thickness(6, 4)
        };
        var border = new Border
        {
            BackgroundColor = Color.FromArgb(color),
            Stroke = Colors.Transparent,
            StrokeThickness = 0,
            Padding = 8,
            HeightRequest = 76,
            MinimumHeightRequest = 76,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
            Content = label,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(14) }
        };
        border.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(action) });
        return border;
    }

    private static Button LargeControlButton(string text, string color, Action action)
    {
        var button = new Button
        {
            Text = text,
            BackgroundColor = Color.FromArgb(color),
            TextColor = Colors.White,
            CornerRadius = 14,
            FontSize = 17,
            FontAttributes = FontAttributes.Bold,
            Padding = new Thickness(14, 18),
            HeightRequest = 76,
            MinimumHeightRequest = 76,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };
        button.Clicked += (_, _) => action();
        return button;
    }

    private static Button ActionButton(string text, string color, Action action)
    {
        var button = new Button
        {
            Text = text,
            BackgroundColor = Color.FromArgb(color),
            TextColor = Colors.White,
            CornerRadius = 10,
            FontSize = 13,
            Padding = new Thickness(12, 10),
            HorizontalOptions = LayoutOptions.Fill
        };
        button.Clicked += (_, _) => action();
        return button;
    }

    private void StartTimerWithSound() => StartTimer(true);

    private void StartTimerImmediately() => StartTimer(false);

    private async void StartTimer(bool withSound)
    {
        if (_stopwatch.IsRunning || _isStartingSequence || (withSound && !_startAudioReady))
            return;

        if (_stopwatch.Elapsed == TimeSpan.Zero)
        {
            if (_stopwatchResultLabel is not null)
            {
                _stopwatchResultLabel.Text = "";
                _stopwatchResultLabel.IsVisible = false;
            }
            _laps.Clear();
            _streamlineTime = null;
            _streamlineLabel.Text = "Streamline: --:--.--";
            _lastRenderedTimeText = string.Empty;
            RefreshLapList();
        }

        _isStartingSequence = true;
        _statusLabel.Text = withSound ? "Take Your Marks..." : "Starting immediately...";
        UpdateTimerButtons();

        try
        {
            if (!withSound)
            {
                _stopwatch.Restart();
                StartClockLoop();
                _statusLabel.Text = "Running";
                return;
            }
#if ANDROID
            await PlayAndWaitForCompletionAsync(_takeYourMarksPlayer!);

            int delayMs = Random.Shared.Next(800, 2300);
            _statusLabel.Text = "Get set...";
            await Task.Delay(delayMs);

            _buzzerPlayer!.SeekTo(0);
            _buzzerPlayer.Start();

            await Task.Delay(TimeSpan.FromMilliseconds(250));
            _stopwatch.Restart();
#else
            int delayMs = Random.Shared.Next(800, 2300);
            await Task.Delay(delayMs);
            _stopwatch.Restart();
#endif
            StartClockLoop();
            _statusLabel.Text = "Running";
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Start sound error";
            await DisplayAlertAsync("Audio Error", ex.Message, "OK");
        }
        finally
        {
            _isStartingSequence = false;
            UpdateTimerButtons();
        }
    }

#if ANDROID
    private async Task InitializeStartAudioAsync()
    {
        try
        {
            string takeYourMarksPath = await CopyAudioAssetToCacheAsync("take_your_mark_strong_final.wav");
            string buzzerPath = await CopyAudioAssetToCacheAsync("swim_start_buzzer_v4_08sec.wav");

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                var context = Android.App.Application.Context;
                _takeYourMarksPlayer = MediaPlayer.Create(
                    context,
                    Android.Net.Uri.FromFile(new Java.IO.File(takeYourMarksPath)));
                _buzzerPlayer = MediaPlayer.Create(
                    context,
                    Android.Net.Uri.FromFile(new Java.IO.File(buzzerPath)));

                if (_takeYourMarksPlayer is null || _buzzerPlayer is null)
                    throw new InvalidOperationException("Android could not prepare one of the start audio files.");

                _takeYourMarksPlayer.SetVolume(1.0f, 1.0f);
                _buzzerPlayer.SetVolume(1.0f, 1.0f);
                _startAudioReady = true;
                _statusLabel.Text = "Ready";
                UpdateTimerButtons();
            });
        }
        catch (Exception ex)
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                _startAudioReady = false;
                _statusLabel.Text = "Start audio unavailable";
                UpdateTimerButtons();
                await DisplayAlertAsync("Audio Load Error", ex.Message, "OK");
            });
        }
    }

    private static async Task<string> CopyAudioAssetToCacheAsync(string assetName)
    {
        string destination = Path.Combine(FileSystem.CacheDirectory, assetName);
        await using System.IO.Stream source = await FileSystem.OpenAppPackageFileAsync(assetName);
        await using var target = File.Create(destination);
        await source.CopyToAsync(target);
        return destination;
    }

    private static Task PlayAndWaitForCompletionAsync(MediaPlayer player)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler? handler = null;
        handler = (_, _) =>
        {
            player.Completion -= handler;
            completion.TrySetResult();
        };

        player.Completion += handler;
        player.SeekTo(0);
        player.Start();
        return completion.Task;
    }
#endif

    private void PauseTimer()
    {
        if (!_stopwatch.IsRunning) return;
        _stopwatch.Stop();
        StopClockLoop();
        _statusLabel.Text = "Paused / Stopped";
        UpdateTimerDisplay();
        UpdateStopwatchResult();
        UpdateTimerButtons();
    }

    private void UpdateStopwatchResult()
    {
        if (_stopwatchResultLabel is null) return;

        // The Stopwatch picker displays "Athlete Name - 6Y" when BirthDate exists.
        // Compare using the actual athlete name from the athlete collection, not the display text.
        int athleteIndex = _stopwatchAthletePicker?.SelectedIndex ?? -1;
        string athleteName = athleteIndex >= 0 && athleteIndex < _athletes.Count
            ? _athletes[athleteIndex].Name.Trim()
            : "";

        string distance = _distancePicker?.SelectedItem?.ToString() ?? "Unspecified";
        string stroke = _strokePicker?.SelectedItem?.ToString() ?? "Unspecified";

        if (string.IsNullOrWhiteSpace(athleteName))
        {
            _stopwatchResultLabel.Text = "Select an athlete to compare with PB";
            _stopwatchResultLabel.TextColor = Color.FromArgb("#9CA3AF");
            _stopwatchResultLabel.IsVisible = true;
            return;
        }

        long? previousBest = _sessions
            .Where(x => x.AthleteName.Equals(athleteName, StringComparison.OrdinalIgnoreCase)
                && x.Distance.Equals(distance, StringComparison.OrdinalIgnoreCase)
                && x.Stroke.Equals(stroke, StringComparison.OrdinalIgnoreCase))
            .Select(x => (long?)x.TotalMilliseconds)
            .Min();

        long currentTime = _stopwatch.ElapsedMilliseconds;

        if (!previousBest.HasValue)
        {
            _stopwatchResultLabel.Text = "First recorded time";
            _stopwatchResultLabel.TextColor = Color.FromArgb("#48ff00");
        }
        else if (currentTime < previousBest.Value)
        {
            long improvement = previousBest.Value - currentTime;
            string improvementSeconds = (improvement / 1000.0).ToString("0.00", CultureInfo.InvariantCulture);
            _stopwatchResultLabel.Text = $"NEW PB!!! -{improvementSeconds} Seconds.";
            _stopwatchResultLabel.TextColor = Color.FromArgb("#D4AF37");
        }
        else if (currentTime > previousBest.Value)
        {
            long slower = currentTime - previousBest.Value;
            _stopwatchResultLabel.Text = $"+{FormatMilliseconds(slower)} Seconds.";
            _stopwatchResultLabel.TextColor = Color.FromArgb("#EF4444");
        }
        else
        {
            _stopwatchResultLabel.Text = "EQUAL PB · Same as Personal Best";
            _stopwatchResultLabel.TextColor = Color.FromArgb("#9CA3AF");
        }

        _stopwatchResultLabel.IsVisible = true;
    }

    private void ResumeTimer()
    {
        if (_stopwatch.Elapsed == TimeSpan.Zero || _stopwatch.IsRunning) return;
        _stopwatch.Start();
        StartClockLoop();
        _statusLabel.Text = "Running";
        UpdateTimerButtons();
    }

    private void ResetTimer()
    {
        _stopwatch.Reset();
        StopClockLoop();
        _laps.Clear();
        _streamlineTime = null;
        _streamlineLabel.Text = "Streamline: --:--.--";
        if (_stopwatchResultLabel is not null)
        {
            _stopwatchResultLabel.Text = "";
            _stopwatchResultLabel.IsVisible = false;
        }
        _lastRenderedTimeText = string.Empty;
        _statusLabel.Text = "Reset";
        RefreshLapList();
        UpdateTimerDisplay();
        UpdateTimerButtons();
    }

    private async void RecordStreamline()
    {
        if (_stopwatch.Elapsed == TimeSpan.Zero)
        {
            await DisplayAlertAsync("Not Started", "Please tap START before recording streamline.", "OK");
            return;
        }
        if (_streamlineTime.HasValue) return;

        _streamlineTime = _stopwatch.Elapsed;
        _streamlineLabel.Text = $"Streamline: {FormatTime(_streamlineTime.Value)}";
        RefreshLapList();
        UpdateTimerButtons();
    }

    private async void RecordLap()
    {
        if (_stopwatch.Elapsed == TimeSpan.Zero)
        {
            await DisplayAlertAsync("Not Started", "Please tap START before recording a lap.", "OK");
            return;
        }

        _laps.Add(_stopwatch.Elapsed);
        RefreshLapList();
    }

    private void UpdateTimerDisplay()
    {
        if (_timeLabel is null) return;
        var formatted = FormatTime(_stopwatch.Elapsed);
        _lastRenderedTimeText = formatted;
        if (_timeLabel.Text != formatted)
            _timeLabel.Text = formatted;
    }

    private void UpdateTimerButtons()
    {
        if (_startSoundButton is null) return;
        bool canStart = !_isStartingSequence && !_stopwatch.IsRunning && _stopwatch.Elapsed == TimeSpan.Zero;
        _startSoundButton.IsEnabled = _startAudioReady && canStart;
        _startImmediateButton.IsEnabled = canStart;
        _pauseButton.IsEnabled = _stopwatch.IsRunning;
        _resumeButton.IsEnabled = !_isStartingSequence && !_stopwatch.IsRunning && _stopwatch.Elapsed > TimeSpan.Zero;
        _streamlineButton.IsEnabled = _stopwatch.Elapsed > TimeSpan.Zero && !_streamlineTime.HasValue;
        _lapButton.IsEnabled = _stopwatch.Elapsed > TimeSpan.Zero;
        _saveButton.IsEnabled = !_isStartingSequence && !_stopwatch.IsRunning && _stopwatch.Elapsed > TimeSpan.Zero;
    }

    private void RefreshLapList()
    {
        _lapList.Children.Clear();
        if (!_streamlineTime.HasValue && _laps.Count == 0)
        {
            _lapList.Add(InfoLabel("No laps recorded yet."));
            return;
        }

        if (_streamlineTime.HasValue)
        {
            _lapList.Add(new Label
            {
                Text = $"Streamline (Breakout): {FormatTime(_streamlineTime.Value)}",
                FontSize = 14,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb("#67D3E6")
            });
        }

        TimeSpan previous = TimeSpan.Zero;
        for (int i = 0; i < _laps.Count; i++)
        {
            var split = _laps[i] - previous;
            previous = _laps[i];
            _lapList.Add(new Label
            {
                Text = $"Lap {i + 1}: {FormatTime(split)}   (Total {FormatTime(_laps[i])})",
                FontSize = 14,
                TextColor = Color.FromArgb("#D1D5DB")
            });
        }
    }

    private async void AddAthlete()
    {
        var name = _athleteEntry.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            await DisplayAlertAsync("Missing Info", "Please enter an athlete name.", "OK");
            return;
        }
        if (_athletes.Any(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            await DisplayAlertAsync("Duplicate", "This athlete already exists.", "OK");
            return;
        }
        _athletes.Add(new Athlete { Id = Guid.NewGuid().ToString(), Name = name, BirthDate = _athleteBirthDatePicker.Date });
        SaveData();
        RefreshAthletes();
        _athletePicker.SelectedIndex = _athletes.Count - 1;
        _statusLabel.Text = $"Added {name}";
    }

    private async void UpdateAthlete()
    {
        var index = _athletePicker.SelectedIndex;
        var name = _athleteEntry.Text?.Trim();
        if (index < 0 || index >= _athletes.Count || string.IsNullOrWhiteSpace(name))
        {
            await DisplayAlertAsync("Cannot Update", "Please select an athlete and enter a new name.", "OK");
            return;
        }
        // Names must be unique, ignoring leading/trailing spaces and letter case.
        // Exclude the currently selected athlete so keeping the same name is allowed.
        bool duplicateName = _athletes.Where((athlete, athleteIndex) => athleteIndex != index)
            .Any(athlete => athlete.Name.Trim().Equals(name, StringComparison.OrdinalIgnoreCase));
        if (duplicateName)
        {
            await DisplayAlertAsync("Duplicate", "This athlete name already exists. Please enter a different name.", "OK");
            return;
        }

        string oldName = _athletes[index].Name;
        // Keep saved history linked to the athlete when their name changes.
        foreach (var session in _sessions.Where(s =>
            s.AthleteName.Equals(oldName, StringComparison.OrdinalIgnoreCase)))
        {
            session.AthleteName = name;
        }

        _athletes[index].Name = name;
        _athletes[index].BirthDate = _athleteBirthDatePicker.Date;
        SaveData();
        RefreshAthletes();
        RefreshHistory();
        _athletePicker.SelectedIndex = index;
        _statusLabel.Text = "Updated athlete";
    }

    private async void DeleteAthlete()
    {
        var index = _athletePicker.SelectedIndex;
        if (index < 0 || index >= _athletes.Count)
        {
            await DisplayAlertAsync("No Selection", "Please select an athlete to delete.", "OK");
            return;
        }
        var athlete = _athletes[index];
        bool confirm = await DisplayAlertAsync("Confirm Delete", $"Delete {athlete.Name}?", "Delete", "Cancel");
        if (!confirm) return;
        _athletes.RemoveAt(index);
        if (_lastSelectedAthleteId == athlete.Id) _lastSelectedAthleteId = null;
        SaveData();
        RefreshAthletes();
        RefreshHistory();
        RefreshPersonalBests();
        _athleteEntry.Text = "";
        _statusLabel.Text = "Deleted athlete";
    }

    private void RefreshAthletes()
    {
        if (_athletePicker is null) return;
        var previousId = _lastSelectedAthleteId;
        if (_athletePicker.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count)
            previousId = _athletes[_athletePicker.SelectedIndex].Id;

        _athletePicker.ItemsSource = _athletes.Select(a => a.Name).ToList();
        var restoreIndex = previousId is null ? -1 : _athletes.FindIndex(a => a.Id == previousId);
        if (restoreIndex >= 0)
            _athletePicker.SelectedIndex = restoreIndex;
        else
            _athletePicker.SelectedIndex = -1;

        if (_athletePicker.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count)
            _lastSelectedAthleteId = _athletes[_athletePicker.SelectedIndex].Id;
        UpdateAthleteSummary();
        UpdateStopwatchAthleteLabel();
        UpdateAthleteHeaderLabels();
    }

    private IEnumerable<TrainingSession> GetFilteredSessions()
    {
        IEnumerable<TrainingSession> sessions = _sessions;
        if (!_showAllHistory)
        {
            var selectedAthlete = (_athletePicker?.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count)
                ? _athletes[_athletePicker.SelectedIndex].Name
                : null;
            if (string.IsNullOrWhiteSpace(selectedAthlete))
                return Enumerable.Empty<TrainingSession>();
            sessions = sessions.Where(s => s.AthleteName.Equals(selectedAthlete, StringComparison.OrdinalIgnoreCase));
        }
        return sessions.OrderByDescending(s => s.RecordedAt);
    }

    private void UpdateHistoryModeButton()
    {
        if (_historyAllAthletesButton is null) return;
        _historyAllAthletesButton.Text = _showAllHistory ? "Selected" : "All Ath.";
        _historyAllAthletesButton.BackgroundColor = Color.FromArgb(_showAllHistory ? "#147D64" : "#365B91");
    }

    private async void SaveSession()
    {
        if (_stopwatch.IsRunning)
        {
            await DisplayAlertAsync("Timer Running", "Please pause or stop the timer before saving.", "OK");
            return;
        }
        if (_stopwatch.Elapsed == TimeSpan.Zero)
        {
            await DisplayAlertAsync("No Time", "Please record a time before saving.", "OK");
            return;
        }

        var athleteName = _athletePicker.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count
            ? _athletes[_athletePicker.SelectedIndex].Name
            : (_athleteEntry.Text?.Trim() ?? "");

        if (string.IsNullOrWhiteSpace(athleteName))
        {
            await DisplayAlertAsync("No Athlete", "Please select or add an athlete before saving.", "OK");
            return;
        }

        string selectedDistance = GetSelectedDistance();
        if (_distancePicker.SelectedItem?.ToString() == "Other")
        {
            if (!int.TryParse(_customDistanceEntry.Text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int customMeters) ||
                customMeters <= 0)
            {
                await DisplayAlertAsync("Invalid Distance", "Please enter a positive whole number of meters.", "OK");
                return;
            }
        }

        var session = new TrainingSession
        {
            Id = Guid.NewGuid().ToString(),
            AthleteName = athleteName,
            Distance = selectedDistance,
            Stroke = _strokePicker.SelectedItem?.ToString() ?? "Unspecified",
            TotalMilliseconds = _stopwatch.ElapsedMilliseconds,
            StreamlineMilliseconds = _streamlineTime.HasValue ? (long)_streamlineTime.Value.TotalMilliseconds : null,
            LapMilliseconds = _laps.Select(x => (long)x.TotalMilliseconds).ToList(),
            RecordedAt = DateTime.Now
        };
        _sessions.Insert(0, session);
        SaveData();
        RefreshHistory();
        RefreshPersonalBests();
        RefreshPerformanceChart();
        var isNewPb = !_sessions.Any(x => x.Id != session.Id &&
            x.AthleteName.Equals(session.AthleteName, StringComparison.OrdinalIgnoreCase) &&
            x.Distance.Equals(session.Distance, StringComparison.OrdinalIgnoreCase) &&
            x.Stroke.Equals(session.Stroke, StringComparison.OrdinalIgnoreCase) &&
            x.TotalMilliseconds <= session.TotalMilliseconds);
        await DisplayAlertAsync(isNewPb ? "New Personal Best!" : "Saved",
            isNewPb ? $"New PB for {athleteName}: {FormatMilliseconds(session.TotalMilliseconds)}" : $"Saved session for {athleteName}.", "OK");
        ResetTimer();
    }

    private void RefreshPersonalBests()
    {
        if (_personalBestList is null) return;
        UpdateAthleteHeaderLabels();
        _personalBestList.Children.Clear();

        var selectedAthlete = (_athletePicker?.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count)
            ? _athletes[_athletePicker.SelectedIndex].Name
            : null;

        if (string.IsNullOrWhiteSpace(selectedAthlete))
        {
            if (!_hasInitializedPersonalBestCollapse)
            {
                _isPersonalBestCollapsed = false;
                _hasInitializedPersonalBestCollapse = true;
            }
            _personalBestList.IsVisible = !_isPersonalBestCollapsed;
            _personalBestCollapseButton.Text = _isPersonalBestCollapsed ? "+" : "−";
            _personalBestList.Add(InfoLabel("Select an athlete to view their Personal Best records."));
            return;
        }

        var bests = _sessions
            .Where(x => x.AthleteName.Equals(selectedAthlete, StringComparison.OrdinalIgnoreCase))
            .GroupBy(x => new { x.Distance, x.Stroke })
            .Select(group => group.OrderBy(x => x.TotalMilliseconds).ThenBy(x => x.RecordedAt).First())
            .OrderBy(x => GetEventSortOrder(x.Distance, x.Stroke))
            .ThenBy(x => int.TryParse(x.Distance.Replace("m", "", StringComparison.OrdinalIgnoreCase).Trim(), out int meters) ? meters : int.MaxValue)
            .ToList();

        if (!_hasInitializedPersonalBestCollapse)
        {
            _isPersonalBestCollapsed = bests.Count >= 5;
            _hasInitializedPersonalBestCollapse = true;
        }
        _personalBestList.IsVisible = !_isPersonalBestCollapsed;
        _personalBestCollapseButton.Text = _isPersonalBestCollapsed ? "+" : "−";

        if (bests.Count == 0)
        {
            _personalBestList.Add(InfoLabel("No PB records yet. Save a swim session to start tracking."));
            return;
        }

        foreach (var best in bests)
        {
            var row = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                },
                ColumnSpacing = 10,
                Padding = new Thickness(10, 7),
                BackgroundColor = Color.FromArgb("#252525")
            };
            row.Add(new Label
            {
                Text = $"{best.Distance} · {best.Stroke}",
                FontSize = 13,
                TextColor = Color.FromArgb("#E5E7EB"),
                VerticalOptions = LayoutOptions.Center
            }, 0, 0);
            row.Add(new Label
            {
                Text = FormatMilliseconds(best.TotalMilliseconds),
                FontSize = 14,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb("#FBBF24"),
                VerticalOptions = LayoutOptions.Center
            }, 1, 0);
            _personalBestList.Add(row);
        }
    }

    private void RefreshPerformanceChart()
    {
        if (_isRefreshingPerformanceChart || _performanceChartView is null || _performanceEventPicker is null || _performancePeriodPicker is null) return;
        UpdateAthleteHeaderLabels();
        _isRefreshingPerformanceChart = true;
        try
        {

        string? athlete = (_athletePicker?.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count)
            ? _athletes[_athletePicker.SelectedIndex].Name : null;
        if (string.IsNullOrWhiteSpace(athlete))
        {
            _performanceChartInfo.Text = "Select an athlete to view performance.";
            ((PerformanceChartDrawable)_performanceChartView.Drawable).SetData(new List<(DateTime Date, double Seconds)>());
            _performanceChartView.Invalidate();
            return;
        }

        var athleteSessions = _sessions.Where(x => x.AthleteName.Equals(athlete, StringComparison.OrdinalIgnoreCase)).ToList();
        var events = athleteSessions.Select(x => $"{x.Distance} · {x.Stroke}").Distinct()
            .OrderBy(x =>
            {
                var parts = x.Split(" · ");
                return parts.Length == 2 ? GetEventSortOrder(parts[0], parts[1]) : 10001;
            })
            .ThenBy(x => x)
            .ToList();
        var selectedEvent = _performanceEventPicker.SelectedItem?.ToString();
        _performanceEventPicker.ItemsSource = events;
        if (events.Count == 0)
        {
            _performanceChartInfo.Text = "No saved swim sessions yet.";
            ((PerformanceChartDrawable)_performanceChartView.Drawable).SetData(new List<(DateTime Date, double Seconds)>());
            _performanceChartView.Invalidate();
            return;
        }
        int eventIndex = selectedEvent is not null ? events.IndexOf(selectedEvent) : -1;
        _performanceEventPicker.SelectedIndex = eventIndex >= 0 ? eventIndex : 0;
        selectedEvent = _performanceEventPicker.SelectedItem?.ToString();

        DateTime today = DateTime.Today;
        DateTime? from = (_performancePeriodPicker.SelectedItem?.ToString() ?? "Last 7 Days") switch
        {
            "Daily" => today,
            "Last 7 Days" => today.AddDays(-6),
            "1 Month" => today.AddMonths(-1),
            "2 Months" => today.AddMonths(-2),
            "3 Months" => today.AddMonths(-3),
            "6 Months" => today.AddMonths(-6),
            "1 Year" => today.AddYears(-1),
            _ => null
        };

        // Keep every saved swim session as an individual chart point.
        // Use the full timestamp so multiple records on the same day remain distinct.
        var points = athleteSessions
            .Where(x => $"{x.Distance} · {x.Stroke}" == selectedEvent && (!from.HasValue || x.RecordedAt.Date >= from.Value))
            .OrderBy(x => x.RecordedAt)
            .Select(x => (Date: x.RecordedAt, Seconds: x.TotalMilliseconds / 1000.0))
            .ToList();

        _performanceChartInfo.Text = points.Count == 0
            ? "No records in this period."
            : $"{athlete} · {selectedEvent} · {points.Count} record(s) · Lower time is better";
        ((PerformanceChartDrawable)_performanceChartView.Drawable).SetData(points);
        _performanceChartView.Invalidate();
        }
        finally
        {
            _isRefreshingPerformanceChart = false;
        }
    }

    private sealed class PerformanceChartDrawable : IDrawable
    {
        private List<(DateTime Date, double Seconds)> _points = new();
        public void SetData(List<(DateTime Date, double Seconds)> points) => _points = points;

        // Match the Personal Best display: truncate to hundredths instead of rounding.
        // This changes presentation only; the stored TotalMilliseconds values remain untouched.
        private static string FormatChartSeconds(double seconds)
        {
            long totalMilliseconds = (long)Math.Round(seconds * 1000d, MidpointRounding.AwayFromZero);
            long wholeSeconds = totalMilliseconds / 1000;
            long hundredths = (totalMilliseconds % 1000) / 10;
            return $"{wholeSeconds}.{hundredths:00}s";
        }

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            canvas.FillColor = Color.FromArgb("#202020");
            canvas.FillRectangle(dirtyRect);
            float left = 58, right = dirtyRect.Width - 12, top = 20, bottom = dirtyRect.Height - 36;

            if (_points.Count == 0)
            {
                canvas.FontColor = Color.FromArgb("#9CA3AF");
                canvas.FontSize = 12;
                canvas.DrawString("No performance data", left, top, right - left, bottom - top,
                    HorizontalAlignment.Center, VerticalAlignment.Center);
                return;
            }

            // Keep the chart bounds tied to the athlete's actual best and slowest times.
            // The top grid line is the maximum time; the bottom grid line is the minimum time.
            double min = _points.Min(p => p.Seconds);
            double max = _points.Max(p => p.Seconds);
            double chartMin = min;
            double chartMax = max;
            if (Math.Abs(chartMax - chartMin) < 0.0001)
            {
                // Avoid a zero-height scale when all recorded times are identical.
                chartMin = Math.Max(0, min - 0.05);
                chartMax = max + 0.05;
            }
            double chartRange = chartMax - chartMin;

            canvas.FontColor = Color.FromArgb("#D1D5DB");
            canvas.FontSize = 10;
            canvas.StrokeColor = Color.FromArgb("#596579");
            canvas.StrokeSize = 1;

            // Label every horizontal grid line (Y-axis), not only the first and last.
            for (int i = 0; i < 4; i++)
            {
                float fraction = i / 3f;
                float y = top + (bottom - top) * fraction;
                double tickValue = chartMax - chartRange * fraction;
                canvas.DrawLine(left, y, right, y);
                canvas.DrawString($"{tickValue:0.00}s", 2, y - 8, left - 8, 16,
                    HorizontalAlignment.Right, VerticalAlignment.Center);
            }

            PointF Map(int i)
            {
                float x = _points.Count == 1 ? (left + right) / 2
                    : left + (right - left) * i / (_points.Count - 1f);
                float y = bottom - (float)((_points[i].Seconds - chartMin) / chartRange) * (bottom - top);
                return new PointF(x, y);
            }

            canvas.StrokeColor = Color.FromArgb("#34D399");
            canvas.StrokeSize = 3;
            for (int i = 1; i < _points.Count; i++)
                canvas.DrawLine(Map(i - 1), Map(i));

            canvas.FillColor = Color.FromArgb("#34D399");
            for (int i = 0; i < _points.Count; i++)
            {
                var pt = Map(i);
                canvas.FillCircle(pt, 4);
            }

            // Show labels only for the slowest (maximum) and fastest (minimum) records.
            // All other points remain visible without cluttering the chart.
            canvas.FontColor = Color.FromArgb("#F3F4F6");
            canvas.FontSize = 10;
            int slowestIndex = _points.FindIndex(p => Math.Abs(p.Seconds - max) < 0.000001);
            int fastestIndex = _points.FindIndex(p => Math.Abs(p.Seconds - min) < 0.000001);

            void DrawExtremeLabel(int index, bool isMaximum)
            {
                var pt = Map(index);
                const float labelWidth = 62;
                const float labelHeight = 20;
                const float labelGap = 8;
                float labelX = Math.Clamp(pt.X - labelWidth / 2, left, right - labelWidth);
                // Put the slowest label below its point and the fastest label above its point.
                // An opaque background keeps chart lines/grid lines from visually crossing the text.
                float labelY = isMaximum ? pt.Y + labelGap : pt.Y - labelHeight - labelGap;
                labelY = Math.Clamp(labelY, top, bottom - labelHeight);

                canvas.FillColor = Color.FromArgb("#202020");
                canvas.FillRectangle(labelX, labelY, labelWidth, labelHeight);
                canvas.StrokeColor = Color.FromArgb("#34D399");
                canvas.StrokeSize = 1;
                canvas.DrawRectangle(labelX, labelY, labelWidth, labelHeight);

                canvas.FontColor = Color.FromArgb("#F3F4F6");
                canvas.FontSize = 10;
                canvas.DrawString(FormatChartSeconds(_points[index].Seconds),
                    labelX + 2, labelY + 1, labelWidth - 4, labelHeight - 2,
                    HorizontalAlignment.Center, VerticalAlignment.Center);
            }

            DrawExtremeLabel(slowestIndex, true);
            if (fastestIndex != slowestIndex)
                DrawExtremeLabel(fastestIndex, false);

            canvas.FontColor = Color.FromArgb("#D1D5DB");
            canvas.FontSize = 10;
            canvas.DrawString(_points[0].Date.ToString("dd/MM HH:mm"), left - 8, bottom + 7, 86, 20,
                HorizontalAlignment.Left, VerticalAlignment.Center);
            canvas.DrawString(_points[^1].Date.ToString("dd/MM HH:mm"), right - 78, bottom + 7, 86, 20,
                HorizontalAlignment.Right, VerticalAlignment.Center);
        }
    }

    private void RefreshHistory()
    {
        if (_historyList is null) return;
        _historyList.Children.Clear();

        var selectedAthlete = (_athletePicker?.SelectedIndex >= 0 && _athletePicker.SelectedIndex < _athletes.Count)
            ? _athletes[_athletePicker.SelectedIndex].Name
            : null;
        if (!_showAllHistory && string.IsNullOrWhiteSpace(selectedAthlete))
        {
            UpdateHistoryCount(0);
            _historyList.Add(InfoLabel("Select an athlete or tap All Athletes to view training history."));
            return;
        }

        var filteredSessions = GetFilteredSessions().ToList();
        if (filteredSessions.Count == 0)
        {
            UpdateHistoryCount(0);
            _historyList.Add(InfoLabel(_showAllHistory ? "No training history yet." : $"No training history for {selectedAthlete}."));
            return;
        }

        var limitText = _historyLimitPicker?.SelectedItem?.ToString() ?? "10";
        if (limitText != "All" && int.TryParse(limitText, out int limit))
            filteredSessions = filteredSessions.Take(limit).ToList();
        UpdateHistoryCount(filteredSessions.Count);

        for (int index = 0; index < filteredSessions.Count; index++)
        {
            var session = filteredSessions[index];
            var rowBackground = index % 2 == 0 ? "#252525" : "#353535";
            var panel = new VerticalStackLayout { Spacing = 3, Padding = 10, BackgroundColor = Color.FromArgb(rowBackground) };
            panel.Add(new Label
            {
                Text = $"{index + 1}. {session.AthleteName}",
                FontAttributes = FontAttributes.Bold,
                FontSize = 15,
                TextColor = Color.FromArgb("#F3F4F6")
            });
            panel.Add(new Label
            {
                Text = $"{session.Distance} · {session.Stroke} · {FormatMilliseconds(session.TotalMilliseconds)}",
                FontSize = 13,
                TextColor = Color.FromArgb("#D1D5DB")
            });

            bool isPersonalBest = !_sessions.Any(other =>
                other.Id != session.Id &&
                other.AthleteName.Equals(session.AthleteName, StringComparison.OrdinalIgnoreCase) &&
                other.Distance.Equals(session.Distance, StringComparison.OrdinalIgnoreCase) &&
                other.Stroke.Equals(session.Stroke, StringComparison.OrdinalIgnoreCase) &&
                other.TotalMilliseconds < session.TotalMilliseconds);
            if (isPersonalBest)
            {
                panel.Add(new Label
                {
                    Text = "🏆 PERSONAL BEST",
                    FontSize = 11,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = Color.FromArgb("#FBBF24")
                });
            }
            if (session.StreamlineMilliseconds.HasValue)
            {
                panel.Add(new Label
                {
                    Text = $"Streamline: {FormatMilliseconds(session.StreamlineMilliseconds.Value)}",
                    FontSize = 12,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = Color.FromArgb("#67D3E6")
                });
            }
            panel.Add(new Label
            {
                Text = session.RecordedAt.ToString("dd/MM/yyyy HH:mm"),
                FontSize = 12,
                TextColor = Color.FromArgb("#9CA3AF")
            });
            if (session.LapMilliseconds.Count > 0)
            {
                var lapsStack = new VerticalStackLayout { Spacing = 2, Margin = new Thickness(0, 2, 0, 0) };
                long previousMs = 0;
                for (int i = 0; i < session.LapMilliseconds.Count; i++)
                {
                    long totalMs = session.LapMilliseconds[i];
                    long splitMs = totalMs - previousMs;
                    previousMs = totalMs;

                    lapsStack.Add(new Label
                    {
                        Text = $"Lap {i + 1}: {FormatMilliseconds(splitMs)} (Total {FormatMilliseconds(totalMs)})",
                        FontSize = 12,
                        TextColor = Color.FromArgb("#B8C4D0")
                    });
                }
                panel.Add(lapsStack);
            }
            panel.HorizontalOptions = LayoutOptions.Fill;
            if (_isHistoryEditMode)
            {
                // Use a two-column Grid so the history card keeps the same full width
                // in Edit mode as it has in normal display mode.
                var row = new Grid
                {
                    ColumnDefinitions =
                    {
                        new ColumnDefinition(GridLength.Auto),
                        new ColumnDefinition(GridLength.Star)
                    },
                    ColumnSpacing = 8,
                    HorizontalOptions = LayoutOptions.Fill,
                    VerticalOptions = LayoutOptions.Center
                };
                var selectCheck = new CheckBox
                {
                    Color = Color.FromArgb("#4D91D9"),
                    VerticalOptions = LayoutOptions.Center,
                    IsChecked = _selectedHistoryIds.Contains(session.Id)
                };
                selectCheck.CheckedChanged += (_, e) =>
                {
                    if (e.Value) _selectedHistoryIds.Add(session.Id);
                    else _selectedHistoryIds.Remove(session.Id);
                };
                row.Add(selectCheck, 0, 0);
                row.Add(panel, 1, 0);
                _historyList.Add(row);
            }
            else
            {
                _historyList.Add(panel);
            }
        }
    }

    private void UpdateHistoryCount(int count)
    {
        if (_historyTitleLabel is not null)
        var historyTitleColumn = new VerticalStackLayout
        {
            Spacing = 3,
            VerticalOptions = LayoutOptions.Center
        };
        var historyTitle = SectionTitleWithIcon("Swim History", "🕒", "#60A5FA");
        historyTitle.VerticalOptions = LayoutOptions.Center;
        historyTitleColumn.Add(historyTitle);

        var historyCountBadge = new Border
        {
            Padding = new Thickness(8, 2),
            Margin = new Thickness(58, 0, 0, 0),
            BackgroundColor = Color.FromArgb("#263449"),
            Stroke = Color.FromArgb("#3B5D82"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            HorizontalOptions = LayoutOptions.Start
        };
        _historyTitleLabel = new Label
        {
            Text = "0 RECORDS",
            FontSize = 10,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#93C5FD"),
            VerticalTextAlignment = TextAlignment.Center
        };
        historyCountBadge.Content = _historyTitleLabel;
        historyTitleColumn.Add(historyCountBadge);
        historyHeader.Add(historyTitleColumn, 0, 0);
    }

    private void ToggleHistoryEditMode()
    {
        _isHistoryEditMode = !_isHistoryEditMode;
        if (!_isHistoryEditMode)
            _selectedHistoryIds.Clear();

        _historyEditButton.Text = _isHistoryEditMode ? "Done" : "Edit History";
        _historyClearSelectedButton.IsVisible = _isHistoryEditMode;
        _historyClearAllButton.IsVisible = _isHistoryEditMode;
        RefreshHistory();
    }

    private async void ExportHistoryCsv()
    {
        if (_athletes.Count == 0 && _sessions.Count == 0)
        {
            await DisplayAlertAsync("No Data", "There is no athlete or training data to export.", "OK");
            return;
        }

        try
        {
            var selectedAthleteIds = await SelectAthletesForExportAsync();
            if (selectedAthleteIds is null || selectedAthleteIds.Count == 0)
                return;

            var selectedAthletes = _athletes
                .Where(a => selectedAthleteIds.Contains(a.Id))
                .ToList();
            var selectedAthleteNames = selectedAthletes
                .Select(a => a.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // TrainingSession currently stores AthleteName rather than AthleteId.
            var selectedSessions = _sessions
                .Where(s => selectedAthleteNames.Contains(s.AthleteName))
                .OrderBy(s => s.RecordedAt)
                .ToList();

            var sb = new StringBuilder();
            sb.AppendLine("RecordType,Id,AthleteName,BirthDate,Distance,Stroke,TotalMilliseconds,StreamlineMilliseconds,LapMilliseconds,RecordedAt");

            foreach (var athlete in selectedAthletes)
            {
                sb.AppendLine(string.Join(",",
                    "Athlete", EscapeCsv(athlete.Id), EscapeCsv(athlete.Name),
                    EscapeCsv(athlete.BirthDate?.ToString("yyyy-MM-dd") ?? ""),
                    "", "", "", "", "", ""));
            }

            foreach (var session in selectedSessions)
            {
                sb.AppendLine(string.Join(",",
                    "Session", EscapeCsv(session.Id), EscapeCsv(session.AthleteName), "",
                    EscapeCsv(session.Distance), EscapeCsv(session.Stroke),
                    session.TotalMilliseconds,
                    session.StreamlineMilliseconds?.ToString(CultureInfo.InvariantCulture) ?? "",
                    EscapeCsv(string.Join("|", session.LapMilliseconds)),
                    EscapeCsv(session.RecordedAt.ToString("O", CultureInfo.InvariantCulture))));
            }

            var fileName = $"swimcoach-export-{DateTime.Now:yyyyMMdd-HHmmss}.csv";
            var exportPath = Path.Combine(FileSystem.CacheDirectory, fileName);
            await File.WriteAllTextAsync(exportPath, sb.ToString(), new UTF8Encoding(true));
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = $"Export SwimCoach CSV ({selectedAthletes.Count} athlete(s))",
                File = new ShareFile(exportPath)
            });

            await DisplayAlertAsync("Export Complete",
                $"Athletes exported: {selectedAthletes.Count}\nSessions exported: {selectedSessions.Count}", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Export Error", ex.Message, "OK");
        }
    }

    private async Task<List<string>?> SelectAthletesForExportAsync()
    {
        if (_athletes.Count == 0)
        {
            await DisplayAlertAsync("No Athletes", "There are no athletes to select for export.", "OK");
            return null;
        }

        var orderedAthletes = _athletes.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var selectedIds = orderedAthletes.Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
        var rowChecks = new Dictionary<string, CheckBox>(StringComparer.Ordinal);
        bool updatingChecks = false;

        var page = new ContentPage
        {
            Title = "Select Athletes",
            BackgroundColor = Color.FromArgb("#1F1F1F")
        };
        var heading = new Label
        {
            Text = "Select athletes to export",
            FontSize = 21,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.White
        };
        var subheading = new Label
        {
            Text = "Choose one, several, or all athletes. Only their records will be included.",
            FontSize = 13,
            TextColor = Color.FromArgb("#B8C1CC")
        };
        var countLabel = new Label
        {
            Text = $"Selected: {selectedIds.Count} / {orderedAthletes.Count}",
            FontSize = 13,
            TextColor = Color.FromArgb("#34D399")
        };

        var selectAllCheck = new CheckBox
        {
            IsChecked = true,
            Color = Color.FromArgb("#34D399"),
            VerticalOptions = LayoutOptions.Center
        };
        var selectAllLabel = new Label
        {
            Text = "Select All",
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.White,
            VerticalOptions = LayoutOptions.Center
        };
        var selectAllRow = new HorizontalStackLayout
        {
            Spacing = 8,
            Padding = new Thickness(4, 8),
            Children = { selectAllCheck, selectAllLabel }
        };

        var athleteList = new VerticalStackLayout { Spacing = 2 };
        foreach (var athlete in orderedAthletes)
        {
            var check = new CheckBox
            {
                IsChecked = true,
                Color = Color.FromArgb("#34D399"),
                VerticalOptions = LayoutOptions.Center
            };
            rowChecks[athlete.Id] = check;
            string athleteText = athlete.BirthDate.HasValue
                ? $"{athlete.Name}  ·  {athlete.BirthDate.Value:dd/MM/yyyy}"
                : athlete.Name;
            var nameLabel = new Label
            {
                Text = athleteText,
                FontSize = 15,
                TextColor = Colors.White,
                VerticalOptions = LayoutOptions.Center
            };
            athleteList.Add(new HorizontalStackLayout
            {
                Spacing = 8,
                Padding = new Thickness(4, 5),
                Children = { check, nameLabel }
            });

            check.CheckedChanged += (_, e) =>
            {
                if (updatingChecks) return;
                if (e.Value) selectedIds.Add(athlete.Id);
                else selectedIds.Remove(athlete.Id);
                updatingChecks = true;
                selectAllCheck.IsChecked = selectedIds.Count == orderedAthletes.Count;
                updatingChecks = false;
                countLabel.Text = $"Selected: {selectedIds.Count} / {orderedAthletes.Count}";
            };
        }

        selectAllCheck.CheckedChanged += (_, e) =>
        {
            if (updatingChecks) return;
            updatingChecks = true;
            selectedIds.Clear();
            foreach (var athlete in orderedAthletes)
            {
                rowChecks[athlete.Id].IsChecked = e.Value;
                if (e.Value) selectedIds.Add(athlete.Id);
            }
            countLabel.Text = $"Selected: {selectedIds.Count} / {orderedAthletes.Count}";
            updatingChecks = false;
        };

        var cancelButton = new Button
        {
            Text = "Cancel",
            BackgroundColor = Color.FromArgb("#4B5563"),
            TextColor = Colors.White,
            CornerRadius = 10
        };
        var exportButton = new Button
        {
            Text = "Export Selected",
            BackgroundColor = Color.FromArgb("#147D64"),
            TextColor = Colors.White,
            CornerRadius = 10
        };
        var buttons = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 10
        };
        buttons.Add(cancelButton, 0, 0);
        buttons.Add(exportButton, 1, 0);

        var resultSource = new TaskCompletionSource<List<string>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        cancelButton.Clicked += async (_, _) =>
        {
            await Navigation.PopModalAsync();
            resultSource.TrySetResult(null);
        };
        exportButton.Clicked += async (_, _) =>
        {
            if (selectedIds.Count == 0)
            {
                await DisplayAlertAsync("Select Athletes", "Please select at least one athlete, or tap Select All.", "OK");
                return;
            }
            await Navigation.PopModalAsync();
            resultSource.TrySetResult(selectedIds.ToList());
        };

        page.Content = new VerticalStackLayout
        {
            Padding = new Thickness(18, 20),
            Spacing = 12,
            Children =
            {
                heading,
                subheading,
                countLabel,
                new BoxView { HeightRequest = 1, Color = Color.FromArgb("#444444") },
                selectAllRow,
                new BoxView { HeightRequest = 1, Color = Color.FromArgb("#444444") },
                new ScrollView { Content = athleteList, VerticalOptions = LayoutOptions.FillAndExpand },
                buttons
            }
        };

        await Navigation.PushModalAsync(page);
        return await resultSource.Task;
    }

    private async void ImportHistoryCsv()
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select SwimCoach CSV backup",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    [DevicePlatform.Android] = new[] { "text/csv", "text/comma-separated-values", "application/vnd.ms-excel" },
                    [DevicePlatform.WinUI] = new[] { ".csv" },
                    [DevicePlatform.iOS] = new[] { "public.comma-separated-values-text" },
                    [DevicePlatform.MacCatalyst] = new[] { "public.comma-separated-values-text" }
                })
            });
            if (file is null) return;

            using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream, System.Text.Encoding.UTF8, true);
            string csv = await reader.ReadToEndAsync();
            var rows = ParseCsvRows(csv);
            if (rows.Count < 2)
            {
                await DisplayAlertAsync("Import CSV", "The selected CSV file contains no data rows.", "OK");
                return;
            }

            var headers = rows[0].Select(x => x.Trim().TrimStart('\uFEFF')).ToList();
            int Col(string name) => headers.FindIndex(x => x.Equals(name, StringComparison.OrdinalIgnoreCase));
            string Get(List<string> row, string name)
            {
                int index = Col(name);
                return index >= 0 && index < row.Count ? row[index].Trim() : "";
            }

            bool backupFormat = Col("RecordType") >= 0;
            var stagedAthletes = new List<Athlete>();
            var stagedSessions = new List<TrainingSession>();
            // Restore only missing DOB values. Existing non-empty values are never overwritten.
            var stagedBirthDateUpdates = new Dictionary<Athlete, DateTime>();
            var conflictingAthleteNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int matchedAthletes = 0, duplicateSessions = 0, conflicts = 0, invalidRows = 0;

            // Merge-only: never modify or delete an athlete already stored on this device.
            // Process athlete rows first so session rows can resolve against the complete roster.
            if (backupFormat)
            {
                foreach (var row in rows.Skip(1))
                {
                    if (row.All(string.IsNullOrWhiteSpace) ||
                        !Get(row, "RecordType").Equals("Athlete", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string name = Get(row, "AthleteName");
                    if (string.IsNullOrWhiteSpace(name)) { invalidRows++; continue; }
                    string id = Get(row, "Id");
                    DateTime? birthDate = DateTime.TryParse(Get(row, "BirthDate"), CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var bd) ? bd.Date : null;

                    var allAthletes = _athletes.Concat(stagedAthletes).ToList();
                    var byId = string.IsNullOrWhiteSpace(id)
                        ? null
                        : allAthletes.FirstOrDefault(a => a.Id.Equals(id, StringComparison.Ordinal));
                    if (byId is not null)
                    {
                        if (!byId.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                        {
                            conflicts++;
                            conflictingAthleteNames.Add(name);
                        }
                        else if (byId.BirthDate.HasValue && birthDate.HasValue && byId.BirthDate.Value.Date != birthDate.Value.Date)
                        {
                            conflicts++;
                            conflictingAthleteNames.Add(name);
                        }
                        else
                        {
                            matchedAthletes++;
                            if (!byId.BirthDate.HasValue && birthDate.HasValue)
                            {
                                if (stagedBirthDateUpdates.TryGetValue(byId, out var pendingDate) && pendingDate.Date != birthDate.Value.Date)
                                {
                                    conflicts++;
                                    conflictingAthleteNames.Add(name);
                                    stagedBirthDateUpdates.Remove(byId);
                                }
                                else if (!conflictingAthleteNames.Contains(name))
                                {
                                    stagedBirthDateUpdates[byId] = birthDate.Value.Date;
                                }
                            }
                        }
                        continue;
                    }

                    var byName = allAthletes.FirstOrDefault(a => a.Name.Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (byName is not null)
                    {
                        // Same name with two known, different birth dates is ambiguous. Do not merge or overwrite.
                        if (byName.BirthDate.HasValue && birthDate.HasValue && byName.BirthDate.Value.Date != birthDate.Value.Date)
                        {
                            conflicts++;
                            conflictingAthleteNames.Add(name);
                        }
                        else
                        {
                            matchedAthletes++;
                            if (!byName.BirthDate.HasValue && birthDate.HasValue)
                            {
                                if (stagedBirthDateUpdates.TryGetValue(byName, out var pendingDate) && pendingDate.Date != birthDate.Value.Date)
                                {
                                    conflicts++;
                                    conflictingAthleteNames.Add(name);
                                    stagedBirthDateUpdates.Remove(byName);
                                }
                                else if (!conflictingAthleteNames.Contains(name))
                                {
                                    stagedBirthDateUpdates[byName] = birthDate.Value.Date;
                                }
                            }
                        }
                        continue;
                    }

                    // An incoming ID already used by a different athlete is a conflict; generate no replacement silently.
                    stagedAthletes.Add(new Athlete
                    {
                        Id = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString() : id,
                        Name = name,
                        BirthDate = birthDate
                    });
                }
            }

            // Then stage session rows. Existing sessions and earlier rows in this CSV are both checked.
            foreach (var row in rows.Skip(1))
            {
                if (row.All(string.IsNullOrWhiteSpace)) continue;
                if (backupFormat && !Get(row, "RecordType").Equals("Session", StringComparison.OrdinalIgnoreCase))
                {
                    if (!Get(row, "RecordType").Equals("Athlete", StringComparison.OrdinalIgnoreCase)) invalidRows++;
                    continue;
                }

                bool isSession = backupFormat || (Col("AthleteName") >= 0 && Col("TotalMilliseconds") >= 0);
                if (!isSession) { invalidRows++; continue; }

                string athleteName = Get(row, "AthleteName");
                if (string.IsNullOrWhiteSpace(athleteName)) { invalidRows++; continue; }

                // A conflicting same-name athlete must not have sessions silently attached to the local athlete.
                if (backupFormat && conflictingAthleteNames.Contains(athleteName))
                {
                    conflicts++;
                    continue;
                }

                if (!long.TryParse(Get(row, "TotalMilliseconds"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long totalMs) || totalMs < 0)
                {
                    // Support older exports where TotalMilliseconds may be absent but TotalTime exists.
                    if (!TryParseSwimTime(Get(row, "TotalTime"), out totalMs)) { invalidRows++; continue; }
                }

                DateTime recordedAt = DateTime.TryParse(Get(row, "RecordedAt"), CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out var dt) ? dt : DateTime.MinValue;
                string sessionId = Get(row, "Id");
                long? streamline = long.TryParse(Get(row, "StreamlineMilliseconds"), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out long streamMs) ? streamMs : null;
                var laps = Get(row, "LapMilliseconds").Split('|', StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => long.TryParse(x.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms) ? ms : -1)
                    .Where(x => x >= 0).ToList();
                // Older app exports stored lap values as "Lap 1: mm:ss.cc" text.
                if (laps.Count == 0 && !string.IsNullOrWhiteSpace(Get(row, "Laps")))
                {
                    foreach (var lapText in Get(row, "Laps").Split('|', StringSplitOptions.RemoveEmptyEntries))
                    {
                        int separator = lapText.IndexOf(':');
                        if (separator >= 0 && TryParseSwimTime(lapText[(separator + 1)..].Trim(), out long lapMs))
                            laps.Add(lapMs);
                    }
                }

                var allSessions = _sessions.Concat(stagedSessions);
                bool duplicate = allSessions.Any(x =>
                    (!string.IsNullOrWhiteSpace(sessionId) && x.Id.Equals(sessionId, StringComparison.Ordinal)) ||
                    (x.AthleteName.Equals(athleteName, StringComparison.OrdinalIgnoreCase) &&
                     x.Distance.Equals(Get(row, "Distance"), StringComparison.OrdinalIgnoreCase) &&
                     x.Stroke.Equals(Get(row, "Stroke"), StringComparison.OrdinalIgnoreCase) &&
                     x.TotalMilliseconds == totalMs &&
                     (recordedAt == DateTime.MinValue || x.RecordedAt == recordedAt) &&
                     x.StreamlineMilliseconds == streamline &&
                     x.LapMilliseconds.SequenceEqual(laps)));
                if (duplicate) { duplicateSessions++; continue; }

                // Older CSVs may not contain a separate Athlete row. Add the missing athlete only if absent.
                bool athleteExists = _athletes.Concat(stagedAthletes)
                    .Any(a => a.Name.Equals(athleteName, StringComparison.OrdinalIgnoreCase));
                if (!athleteExists)
                    stagedAthletes.Add(new Athlete { Id = Guid.NewGuid().ToString(), Name = athleteName });

                stagedSessions.Add(new TrainingSession
                {
                    Id = string.IsNullOrWhiteSpace(sessionId) ? Guid.NewGuid().ToString() : sessionId,
                    AthleteName = athleteName,
                    Distance = Get(row, "Distance"),
                    Stroke = Get(row, "Stroke"),
                    TotalMilliseconds = totalMs,
                    StreamlineMilliseconds = streamline,
                    LapMilliseconds = laps,
                    RecordedAt = recordedAt == DateTime.MinValue ? DateTime.Now : recordedAt
                });
            }

            int newAthletes = stagedAthletes.Count;
            int newSessions = stagedSessions.Count;
            if (newAthletes == 0 && newSessions == 0 && stagedBirthDateUpdates.Count == 0)
            {
                await DisplayAlertAsync("Import Complete",
                    $"No new data to add.\nExisting athletes matched: {matchedAthletes}\nBirth dates restored: 0\nDuplicate sessions skipped: {duplicateSessions}\nConflicts: {conflicts}\nInvalid rows skipped: {invalidRows}", "OK");
                return;
            }

            bool confirm = await DisplayAlertAsync("Review CSV Import",
                $"New athletes: {newAthletes}\nExisting athletes matched: {matchedAthletes}\nMissing birth dates to restore: {stagedBirthDateUpdates.Count}\nNew sessions: {newSessions}\nDuplicate sessions skipped: {duplicateSessions}\nConflicts skipped: {conflicts}\nInvalid rows skipped: {invalidRows}\n\nMerge only: existing data will not be deleted. Existing birth dates will not be overwritten. Continue?",
                "Import", "Cancel");
            if (!confirm) return;

            // Commit only after confirmation. The only permitted change to an existing athlete
            // is restoring a missing BirthDate from the backup; a known DOB is never overwritten.
            foreach (var update in stagedBirthDateUpdates)
                if (!update.Key.BirthDate.HasValue)
                    update.Key.BirthDate = update.Value;
            _athletes.AddRange(stagedAthletes);
            _sessions.AddRange(stagedSessions);
            SaveData();
            RefreshAthletes();
            RefreshHistory();
            RefreshPersonalBests();
            RefreshPerformanceChart();

            await DisplayAlertAsync("Import Complete",
                $"Athletes added: {newAthletes}\nBirth dates restored: {stagedBirthDateUpdates.Count}\nSessions added: {newSessions}\nExisting athletes matched: {matchedAthletes}\nDuplicate sessions skipped: {duplicateSessions}\nConflicts skipped: {conflicts}\nInvalid rows skipped: {invalidRows}",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Import Error", ex.Message, "OK");
        }
    }

    private static bool TryParseSwimTime(string value, out long milliseconds)
    {
        milliseconds = 0;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var parts = value.Split(':');
        if (parts.Length != 2) return false;
        var secondsParts = parts[1].Split('.');
        if (secondsParts.Length != 2 ||
            !int.TryParse(parts[0], out int minutes) ||
            !int.TryParse(secondsParts[0], out int seconds) ||
            !int.TryParse(secondsParts[1].PadRight(3, '0').Substring(0, 3), out int millis))
            return false;
        milliseconds = (minutes * 60L + seconds) * 1000L + millis;
        return true;
    }

    // CSV parser supports quoted commas, escaped quotes, and line breaks inside quoted fields.
    private static List<List<string>> ParseCsvRows(string csv)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < csv.Length; i++)
        {
            char c = csv[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < csv.Length && csv[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else inQuotes = !inQuotes;
            }
            else if (c == ',' && !inQuotes)
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if ((c == '\r' || c == '\n') && !inQuotes)
            {
                if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n') i++;
                row.Add(field.ToString());
                field.Clear();
                if (row.Any(x => x.Length > 0)) rows.Add(row);
                row = new List<string>();
            }
            else field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }
        return rows;
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "\"\"";
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    private async void ClearSelectedHistory()
    {
        if (_selectedHistoryIds.Count == 0)
        {
            await DisplayAlertAsync("Select History", "Please check the history entries you want to delete first.", "OK");
            return;
        }
        bool confirm = await DisplayAlertAsync("Confirm Delete", $"Delete {_selectedHistoryIds.Count} selected history item(s)?", "Delete", "Cancel");
        if (!confirm) return;
        _sessions.RemoveAll(session => _selectedHistoryIds.Contains(session.Id));
        _selectedHistoryIds.Clear();
        SaveData();
        RefreshHistory();
        RefreshPersonalBests();
        RefreshPerformanceChart();
    }

    private async void ClearHistory()
    {
        if (_sessions.Count == 0) return;
        int x = Random.Shared.Next(2, 10);
        int y = Random.Shared.Next(2, 10);
        string? answer = await DisplayPromptAsync("Security Check", $"To clear ALL history, solve: {x} + {y} = ?", "Verify", "Cancel", keyboard: Keyboard.Numeric);
        if (answer is null || !int.TryParse(answer.Trim(), out int result) || result != x + y)
        {
            await DisplayAlertAsync("Incorrect Answer", "The answer is incorrect. No history was deleted.", "OK");
            return;
        }
        bool confirm = await DisplayAlertAsync("Confirm Clear All", "Are you sure you want to permanently clear ALL training history?", "Clear All", "Cancel");
        if (!confirm) return;
        _sessions.Clear();
        _selectedHistoryIds.Clear();
        SaveData();
        RefreshHistory();
        RefreshPersonalBests();
    }

    private void LoadData()
    {
        try
        {
            if (!File.Exists(_dataFile)) return;
            var json = File.ReadAllText(_dataFile);
            var data = JsonSerializer.Deserialize<AppData>(json);
            if (data is null) return;
            _athletes.Clear();
            _athletes.AddRange(data.Athletes ?? new List<Athlete>());
            _sessions.Clear();
            _sessions.AddRange(data.Sessions ?? new List<TrainingSession>());
            _lastSelectedAthleteId = data.LastSelectedAthleteId;
        }
        catch (Exception ex)
        {
            MainThread.BeginInvokeOnMainThread(async () =>
                await DisplayAlertAsync("Load Error", ex.Message, "OK"));
        }
    }

    private void SaveData()
    {
        try
        {
            var data = new AppData { Athletes = _athletes, Sessions = _sessions, LastSelectedAthleteId = _lastSelectedAthleteId };
            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_dataFile, json);
        }
        catch (Exception ex)
        {
            MainThread.BeginInvokeOnMainThread(async () =>
                await DisplayAlertAsync("Save Error", ex.Message, "OK"));
        }
    }

    private static Label InfoLabel(string text) => new()
    {
        Text = text,
        FontSize = 13,
        TextColor = Color.FromArgb("#9CA3AF")
    };

    private static string FormatTime(TimeSpan time)
    {
        var minutes = (int)time.TotalMinutes;
        return $"{minutes:00}:{time.Seconds:00}.{time.Milliseconds / 10:00}";
    }

    private static string FormatMilliseconds(long milliseconds) => FormatTime(TimeSpan.FromMilliseconds(milliseconds));

    private sealed class AppData
    {
        public List<Athlete>? Athletes { get; set; } = new();
        public List<TrainingSession>? Sessions { get; set; } = new();
        public string? LastSelectedAthleteId { get; set; }
    }

    private sealed class Athlete
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public DateTime? BirthDate { get; set; }
    }

    private sealed class TrainingSession
    {
        public string Id { get; set; } = "";
        public string AthleteName { get; set; } = "";
        public string Distance { get; set; } = "";
        public string Stroke { get; set; } = "";
        public long TotalMilliseconds { get; set; }
        public long? StreamlineMilliseconds { get; set; }
        public List<long> LapMilliseconds { get; set; } = new();
        public DateTime RecordedAt { get; set; }
    }
}

/*
Command in Terminal

===== 1. Clean Build =====
dotnet clean .\SwimCoach.csproj -c Release -f net10.0-android -p:TargetFrameworks=net10.0-android -p:RuntimeIdentifier=android-arm64 -p:_AndroidTargetingPackId=36 -p:_AndroidManagedRuntimePackId=36

===== 2. Publish ใหม่แบบบังคับ =====
dotnet publish .\SwimCoach.csproj -f net10.0-android -c Release -r android-arm64 -p:TargetFrameworks=net10.0-android -p:RuntimeIdentifier=android-arm64 -p:AndroidPackageFormats=apk -p:_AndroidTargetingPackId=36 -p:_AndroidManagedRuntimePackId=36

===== 3. ตรวจสอบ APK ใหม่ =====
Get-Item ".\bin\Release\net10.0-android\android-arm64\publish\com.companyname.swimcoach-Signed.apk" |
Select-Object Name, Length, LastWriteTime
*/