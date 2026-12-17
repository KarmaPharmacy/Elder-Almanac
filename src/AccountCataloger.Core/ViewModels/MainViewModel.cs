using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;
using AccountCataloger.Core.Services;

namespace AccountCataloger.Core.ViewModels
{
    public sealed class ChartSlice
    {
        public string Label { get; set; } = string.Empty;
        public double Value { get; set; }
        public double Percent { get; set; }
        public string ColorHex { get; set; } = "#C89B3C";
        public string ValueDisplay { get; set; } = string.Empty;
        public string LegendStat => $"{ValueDisplay} ({Percent:0.0}%)";
    }

    public sealed class NavItemInfo : INotifyPropertyChanged
    {
        private int _badgeCount;
        private bool _isSelected;

        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Group { get; set; } = string.Empty;
        public bool IsFirstInGroup { get; set; }
        public string Glyph { get; set; } = "•";
        public string IconKey { get; set; } = "IconOverview";

        public int BadgeCount
        {
            get => _badgeCount;
            set { if (_badgeCount != value) { _badgeCount = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasBadge)); } }
        }

        public bool HasBadge => _badgeCount > 0;

        public bool IsSelected
        {
            get => _isSelected;
            set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }

    public sealed class PreviewCardState : INotifyPropertyChanged
    {
        private bool _isOpen;
        private string _title = string.Empty;
        private string _subtitle = string.Empty;
        private string _accentColor = "#C89B3C";
        private string _metaLine = string.Empty;
        private string _detailLine = string.Empty;
        private string _statsBadgesText = string.Empty;
        private string? _imagePath;
        private string? _highResImagePath;
        private int _currentIndex = -1;
        private int _totalCount;
        private object? _currentObject;
        private bool _canHideCurrent;
        private bool _isCurrentHidden;
        private IReadOnlyList<MotifChapterStatus> _chapterChecklist = Array.Empty<MotifChapterStatus>();
        private IReadOnlyList<SetBonusEntry> _setBonuses = Array.Empty<SetBonusEntry>();
        private bool _showMissingSetBonusesHint;
        private string _wikiUrl = string.Empty;

        public bool IsOpen { get => _isOpen; set { if (_isOpen != value) { _isOpen = value; OnPropertyChanged(); } } }
        public string Title { get => _title; set { if (_title != value) { _title = value; OnPropertyChanged(); } } }
        public string Subtitle { get => _subtitle; set { if (_subtitle != value) { _subtitle = value; OnPropertyChanged(); } } }
        public string AccentColor { get => _accentColor; set { if (_accentColor != value) { _accentColor = value; OnPropertyChanged(); } } }
        public string MetaLine { get => _metaLine; set { if (_metaLine != value) { _metaLine = value; OnPropertyChanged(); } } }
        public string DetailLine { get => _detailLine; set { if (_detailLine != value) { _detailLine = value; OnPropertyChanged(); } } }
        public string StatsBadgesText { get => _statsBadgesText; set { if (_statsBadgesText != value) { _statsBadgesText = value; OnPropertyChanged(); } } }

        public string? ImagePath
        {
            get => _imagePath;
            set { if (_imagePath != value) { _imagePath = value; OnPropertyChanged(); OnPropertyChanged(nameof(DisplayImagePath)); OnPropertyChanged(nameof(HasImage)); } }
        }

        public string? HighResImagePath
        {
            get => _highResImagePath;
            set { if (_highResImagePath != value) { _highResImagePath = value; OnPropertyChanged(); OnPropertyChanged(nameof(DisplayImagePath)); OnPropertyChanged(nameof(HasImage)); } }
        }

        public string? DisplayImagePath =>
            !string.IsNullOrEmpty(_highResImagePath) && File.Exists(_highResImagePath) ? _highResImagePath
            : (!string.IsNullOrEmpty(_imagePath) && File.Exists(_imagePath) ? _imagePath : null);

        public bool HasImage => !string.IsNullOrEmpty(DisplayImagePath);

        public int CurrentIndex
        {
            get => _currentIndex;
            set { if (_currentIndex != value) { _currentIndex = value; OnPropertyChanged(); OnPropertyChanged(nameof(PositionText)); } }
        }

        public int TotalCount
        {
            get => _totalCount;
            set { if (_totalCount != value) { _totalCount = value; OnPropertyChanged(); OnPropertyChanged(nameof(PositionText)); OnPropertyChanged(nameof(CanCycle)); } }
        }

        public string PositionText => _totalCount > 0 && _currentIndex >= 0 ? $"{_currentIndex + 1} / {_totalCount}" : string.Empty;
        public bool CanCycle => _totalCount > 1;

        public object? CurrentObject
        {
            get => _currentObject;
            set { if (!ReferenceEquals(_currentObject, value)) { _currentObject = value; OnPropertyChanged(); } }
        }

        public bool CanHideCurrent
        {
            get => _canHideCurrent;
            set { if (_canHideCurrent != value) { _canHideCurrent = value; OnPropertyChanged(); } }
        }

        public bool IsCurrentHidden
        {
            get => _isCurrentHidden;
            set { if (_isCurrentHidden != value) { _isCurrentHidden = value; OnPropertyChanged(); OnPropertyChanged(nameof(HideToggleButtonText)); } }
        }

        public string HideToggleButtonText => _isCurrentHidden ? "Restore Item" : "Hide Item";

        public IReadOnlyList<MotifChapterStatus> ChapterChecklist
        {
            get => _chapterChecklist;
            set
            {
                _chapterChecklist = value ?? Array.Empty<MotifChapterStatus>();
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasChapterChecklist));
            }
        }

        public bool HasChapterChecklist => _chapterChecklist.Count > 0;

        public IReadOnlyList<SetBonusEntry> SetBonuses
        {
            get => _setBonuses;
            set
            {
                _setBonuses = value ?? Array.Empty<SetBonusEntry>();
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasSetBonuses));
            }
        }
        public bool HasSetBonuses => _setBonuses.Count > 0;

        public bool ShowMissingSetBonusesHint
        {
            get => _showMissingSetBonusesHint;
            set { if (_showMissingSetBonusesHint != value) { _showMissingSetBonusesHint = value; OnPropertyChanged(); } }
        }

        public string WikiUrl
        {
            get => _wikiUrl;
            set
            {
                string next = value ?? string.Empty;
                if (_wikiUrl != next)
                {
                    _wikiUrl = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(HasWikiUrl));
                }
            }
        }

        public bool HasWikiUrl => !string.IsNullOrEmpty(_wikiUrl);

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }

    public sealed class GalleryCardItem : INotifyPropertyChanged
    {
        private string? _imagePath;

        public string UniqueId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string Badge { get; set; } = string.Empty;
        public string AccentColor { get; set; } = "#C89B3C";
        public string MetaLeft { get; set; } = string.Empty;
        public string MetaRight { get; set; } = string.Empty;
        public string Initials { get; set; } = "ESO";
        public object? SourceObject { get; set; }
        public ImageLookupKind LookupKind { get; set; } = ImageLookupKind.Default;
        public IReadOnlyList<MotifChapterStatus>? ChapterPips { get; set; }
        public bool HasChapterPips => ChapterPips != null && ChapterPips.Count > 0;

        public string? ImagePath
        {
            get => _imagePath;
            set
            {
                if (_imagePath != value)
                {
                    _imagePath = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(HasImage));
                }
            }
        }

        public bool HasImage => !string.IsNullOrEmpty(_imagePath) && File.Exists(_imagePath);

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }

    public sealed class HiddenVaultEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string AccentColor { get; set; } = "#C89B3C";
    }

    public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly string _globalPrefsPath;
        private readonly AccountSnapshotStore _snapshotStore;
        private readonly bool _autoStartWatcher;
        private readonly int _searchDebounceMs;
        private readonly UserPreferences _globalPrefs;
        private readonly HashSet<string> _hiddenIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Stack<string> _undoHideStack = new Stack<string>();
        private readonly SynchronizationContext? _uiSyncContext;
        private readonly Action<Action>? _uiDispatcher;
        private readonly SemaphoreSlim _loadGate = new SemaphoreSlim(1, 1);

        private UserPreferences _scopedPrefs;
        private EsoFileWatcherService? _watcher;
        private CancellationTokenSource? _loadCts;
        private CancellationTokenSource? _galleryHydrateCts;
        private CancellationTokenSource? _previewCts;
        private CancellationTokenSource? _searchCts;
        private AlmanacVault _vault = new AlmanacVault();
        private Dictionary<string, TtcPriceEngine> _ttcByServer = new Dictionary<string, TtcPriceEngine>(StringComparer.OrdinalIgnoreCase);
        private UespImageService _imageService = new UespImageService();

        private volatile bool _disposed;
        private string? _savedVarsPath;
        private string? _ttcDirPath;
        private bool _isBusy;
        private bool _hasData;
        private string _statusMessage = "Ready";
        private string _selectedNavKey = "Summary";
        private string _selectedScope = "All Accounts";
        private string _searchText = string.Empty;
        private string _qualityFilter = "All Qualities";
        private string _boundFilter = "All";
        private string _locationFilter = "All Locations";
        private string _activeQuickPill = "All";
        private string _antiquitiesSubMode = "Leads";
        private string _codexStatusFilter = "Discovered";
        private string _furnishingsSubMode = "Storage";
        private string _motifsSubMode = "Crafting";
        private string _motifStatusFilter = "All";
        private string _recipeTypeFilter = "All";
        private string _setCollectionStatusFilter = "All";
        private string _guildStoresSubMode = "Listings";
        private string _guildStoreGuildFilter = "All Guilds";
        private string _guildStoreStatusFilter = "All";
        private string _sellQueueFilter = "All";
        private string _collectibleTypeFilter = "All Types";
        private string _collectibleCategoryFilter = "All Categories";
        private string _collectibleSortOption = "Priority (Default)";
        private bool _collectibleFavoritesOnly;
        private string _seasonTomeFilter = "All Tomes";
        private string _seasonTomeTrackFilter = "All";
        private string _seasonTomeStatusFilter = "All";
        private string _achievementSubTab = "Completed";
        private string _selectedAchievementCategoryFilter = "All Categories";
        private string _activitiesSubMode = "Endeavors";
        private string _scribingSubMode = "Scribing";
        private string _scribingStatusFilter = "All";
        private string _zoneGuideSubMode = "ZoneGuide";
        private string _surveyTypeFilter = "All";
        private string _surveyZoneFilter = "All Zones";
        private int _galleryColumns = 4;
        private bool _includeGuildBanks;
        private bool _includeHidden;
        private bool _isGalleryMode = true;
        private bool _isHiddenDrawerOpen;
        private bool _isUndoToastVisible;
        private string _undoBannerText = string.Empty;
        private bool _isMergeProtectionBannerVisible;
        private string _protectedMergeBannerText = string.Empty;
        private CharacterProfile? _selectedCharacter;

        public MainViewModel(string? preferencesPath = null, bool autoStartWatcher = true, int searchDebounceMs = 150, Action<Action>? uiDispatcher = null)
        {
            _uiSyncContext = SynchronizationContext.Current;
            _uiDispatcher = uiDispatcher;
            _globalPrefsPath = string.IsNullOrWhiteSpace(preferencesPath)
                ? EsoPathDiscovery.PreferencesFilePath
                : preferencesPath!;
            string cacheRoot = Path.GetDirectoryName(_globalPrefsPath) ?? EsoPathDiscovery.AppDataRoot;
            _snapshotStore = new AccountSnapshotStore(Path.Combine(cacheRoot, "account_snapshots"));
            _autoStartWatcher = autoStartWatcher;
            _searchDebounceMs = Math.Max(0, searchDebounceMs);

            _globalPrefs = UserPreferencesStore.Load(_globalPrefsPath);
            _selectedScope = string.IsNullOrWhiteSpace(_globalPrefs.SelectedScope) ? "All Accounts" : _globalPrefs.SelectedScope;
            _selectedNavKey = string.IsNullOrWhiteSpace(_globalPrefs.SelectedNavKey) ? "Summary" : _globalPrefs.SelectedNavKey;

            _scopedPrefs = LoadScopePreferences(_selectedScope);
            ApplyScopedPreferencesState();

            NavItems = BuildNavItems();
            SyncNavSelection();

            SelectNavCommand = new RelayCommand(p =>
            {
                if (p is string key && !string.IsNullOrWhiteSpace(key))
                    SelectedNavKey = key;
            });

            HideItemCommand = new RelayCommand(p => HideObject(p));
            UnhideItemCommand = new RelayCommand(p =>
            {
                if (p is HiddenVaultEntry he) UnhideItem(he.UniqueId);
                else if (p is string id) UnhideItem(id);
            });

            UndoLastHideCommand = new RelayCommand(_ => UndoLastHide(), _ => _undoHideStack.Count > 0);
            DismissUndoToastCommand = new RelayCommand(_ => IsUndoToastVisible = false);
            UnhideAllCommand = new RelayCommand(_ => UnhideAll());
            OpenHiddenDrawerCommand = new RelayCommand(_ => IsHiddenDrawerOpen = true);
            CloseHiddenDrawerCommand = new RelayCommand(_ => IsHiddenDrawerOpen = false);
            ToggleViewModeCommand = new RelayCommand(p =>
            {
                if (p is string mode)
                    IsGalleryMode = string.Equals(mode, "Gallery", StringComparison.OrdinalIgnoreCase);
                else
                    IsGalleryMode = !IsGalleryMode;
            });

            ApplyQuickPillCommand = new RelayCommand(p =>
            {
                if (p is string pill)
                {
                    ActiveQuickPill = pill;
                    RebuildFilteredViews();
                }
            });

            SelectCharacterCommand = new RelayCommand(p =>
            {
                if (p is CharacterProfile ch)
                    SelectedCharacter = ch;
            });

            InspectCharacterBagsCommand = new RelayCommand(p =>
            {
                if (p is CharacterProfile ch)
                {
                    SearchText = ch.Name;
                    SelectedNavKey = "Inventory";
                }
            });

            OpenPreviewCommand = new RelayCommand(p =>
            {
                if (p is GalleryCardItem card)
                    OpenPreviewForObject(card.SourceObject);
                else
                    OpenPreviewForObject(p);
            });
            ClosePreviewCommand = new RelayCommand(_ => ClosePreview());
            NextPreviewCommand = new RelayCommand(_ => CyclePreview(1), _ => PreviewCard.CanCycle);
            PreviousPreviewCommand = new RelayCommand(_ => CyclePreview(-1), _ => PreviewCard.CanCycle);
            ToggleHideCurrentPreviewCommand = new RelayCommand(_ => ToggleHideCurrentPreview(), _ => PreviewCard.CanHideCurrent);
            SetAntiquitiesSubModeCommand = new RelayCommand(p =>
            {
                if (p is string m && (m == "Leads" || m == "Codex"))
                    AntiquitiesSubMode = m;
            });
            SetCodexStatusFilterCommand = new RelayCommand(p =>
            {
                if (p is string f && (f == "Discovered" || f == "Mastered" || f == "All"))
                    CodexStatusFilter = f;
            });
            SetFurnishingsSubModeCommand = new RelayCommand(p =>
            {
                if (p is string m && (m == "Storage" || m == "Placed" || m == "All"))
                    FurnishingsSubMode = m;
            });
            SetMotifsSubModeCommand = new RelayCommand(p =>
            {
                if (p is string m && (m == "Crafting" || m == "OutfitStyles"))
                    MotifsSubMode = m;
            });
            SetMotifStatusFilterCommand = new RelayCommand(p =>
            {
                if (p is string f && (f == "All" || f == "Complete" || f == "Partial"))
                    MotifStatusFilter = f;
            });
            SetRecipeTypeFilterCommand = new RelayCommand(p =>
            {
                if (p is string f && (f == "All" || f == "Furnishing" || f == "Provisioning"))
                    RecipeTypeFilter = f;
            });
            SetCollectionStatusFilterCommand = new RelayCommand(p =>
            {
                if (p is string f && (f == "All" || f == "Complete" || f == "InProgress"))
                    SetCollectionStatusFilter = f;
            });
            SetGuildStoresSubModeCommand = new RelayCommand(p =>
            {
                if (p is string m && (m == "Listings" || m == "SellQueue"))
                    GuildStoresSubMode = m;
            });
            SetGuildStoreGuildFilterCommand = new RelayCommand(p =>
            {
                string g = p as string ?? "All Guilds";
                GuildStoreGuildFilter = string.IsNullOrWhiteSpace(g) || string.Equals(g, _guildStoreGuildFilter, StringComparison.OrdinalIgnoreCase)
                    ? "All Guilds"
                    : g;
            });
            SetGuildStoreStatusFilterCommand = new RelayCommand(p =>
            {
                if (p is string f && (f == "All" || f == "Competitive" || f == "Underpriced" || f == "Overpriced" || f == "Expiring"))
                    GuildStoreStatusFilter = f;
            });
            SetSellQueueFilterCommand = new RelayCommand(p =>
            {
                if (p is string f && (f == "All" || f == "HighValue" || f == "Materials" || f == "MotifsPlans"))
                    SellQueueFilter = f;
            });
            ToggleCollectibleFavoritesOnlyCommand = new RelayCommand(_ => CollectibleFavoritesOnly = !CollectibleFavoritesOnly);
            SetSeasonTomeFilterCommand = new RelayCommand(p =>
            {
                string t = p as string ?? "All Tomes";
                SeasonTomeFilter = string.IsNullOrWhiteSpace(t) || string.Equals(t, _seasonTomeFilter, StringComparison.OrdinalIgnoreCase)
                    ? "All Tomes"
                    : t;
            });
            SetSeasonTomeTrackFilterCommand = new RelayCommand(p =>
            {
                if (p is string t && (t == "All" || t == "Primary" || t == "Secondary"))
                    SeasonTomeTrackFilter = t;
            });
            SetSeasonTomeStatusFilterCommand = new RelayCommand(p =>
            {
                if (p is string s && (s == "All" || s == "Base" || s == "Bonus" || s == "Featured" || s == "Claimed"))
                    SeasonTomeStatusFilter = s;
            });
            OpenUespPageCommand = new RelayCommand(_ => OpenPreviewWikiUrl(), _ => PreviewCard.HasWikiUrl);
            SetAchievementSubTabCommand = new RelayCommand(p =>
            {
                if (p is string t && (t == "Completed" || t == "InProgress" || t == "Titles"))
                    AchievementSubTab = t;
            });
            FilterAchievementsByCategoryCommand = new RelayCommand(p =>
            {
                string cat = p as string ?? string.Empty;
                SelectedAchievementCategoryFilter =
                    string.IsNullOrWhiteSpace(cat) || string.Equals(cat, _selectedAchievementCategoryFilter, StringComparison.OrdinalIgnoreCase)
                    ? "All Categories"
                    : cat;
            });
            SetActivitiesSubModeCommand = new RelayCommand(p =>
            {
                if (p is string m && (m == "Endeavors" || m == "GoldenPursuits" || m == "DailyLogin" || m == "InfiniteArchive" || m == "Mailbox"))
                    ActivitiesSubMode = m;
            });
            SetScribingSubModeCommand = new RelayCommand(p =>
            {
                if (p is string m && (m == "Scribing" || m == "SkillLines" || m == "Armory"))
                    ScribingSubMode = m;
            });
            SetScribingStatusFilterCommand = new RelayCommand(p =>
            {
                if (p is string s && (s == "All" || s == "Unlocked" || s == "Locked"))
                    ScribingStatusFilter = s;
            });
            SetZoneGuideSubModeCommand = new RelayCommand(p =>
            {
                if (p is string m && (m == "ZoneGuide" || m == "Cadwell"))
                    ZoneGuideSubMode = m;
            });
            SetSurveyTypeFilterCommand = new RelayCommand(p =>
            {
                if (p is string f && (f == "All" || f == "Survey" || f == "Treasure Map"))
                    SurveyTypeFilter = f;
            });
            SetSurveyZoneFilterCommand = new RelayCommand(p =>
            {
                string z = p as string ?? "All Zones";
                SurveyZoneFilter = string.IsNullOrWhiteSpace(z) || string.Equals(z, _surveyZoneFilter, StringComparison.OrdinalIgnoreCase)
                    ? "All Zones"
                    : z;
            });

            RescanCommand = new AsyncRelayCommand(_ => ReloadAsync());
            SyncTtcCommand = new AsyncRelayCommand(_ => SyncTtcPricesAsync());
            ExportAllCsvCommand = new RelayCommand(p => ExportAllCsvs(p as string));
            ExportCurrentTabCsvCommand = new RelayCommand(p => ExportCurrentTabCsv(p as string));
            ExportJsonCommand = new RelayCommand(p => ExportFullJson(p as string));
            DismissMergeBannerCommand = new RelayCommand(_ => IsMergeProtectionBannerVisible = false);
            ClearAccountCacheCommand = new AsyncRelayCommand(_ => ClearAccountSnapshotCacheAsync());
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public IReadOnlyList<NavItemInfo> NavItems { get; }
        public PreviewCardState PreviewCard { get; } = new PreviewCardState();

        public RelayCommand SelectNavCommand { get; }
        public RelayCommand HideItemCommand { get; }
        public RelayCommand UnhideItemCommand { get; }
        public RelayCommand UndoLastHideCommand { get; }
        public RelayCommand DismissUndoToastCommand { get; }
        public RelayCommand UnhideAllCommand { get; }
        public RelayCommand OpenHiddenDrawerCommand { get; }
        public RelayCommand CloseHiddenDrawerCommand { get; }
        public RelayCommand ToggleViewModeCommand { get; }
        public RelayCommand ApplyQuickPillCommand { get; }
        public RelayCommand SelectCharacterCommand { get; }
        public RelayCommand InspectCharacterBagsCommand { get; }
        public RelayCommand OpenPreviewCommand { get; }
        public RelayCommand ClosePreviewCommand { get; }
        public RelayCommand NextPreviewCommand { get; }
        public RelayCommand PreviousPreviewCommand { get; }
        public RelayCommand ToggleHideCurrentPreviewCommand { get; }
        public RelayCommand SetAntiquitiesSubModeCommand { get; }
        public RelayCommand SetCodexStatusFilterCommand { get; }
        public RelayCommand SetFurnishingsSubModeCommand { get; }
        public RelayCommand SetMotifsSubModeCommand { get; }
        public RelayCommand SetMotifStatusFilterCommand { get; }
        public RelayCommand SetRecipeTypeFilterCommand { get; }
        public RelayCommand SetCollectionStatusFilterCommand { get; }
        public RelayCommand SetGuildStoresSubModeCommand { get; }
        public RelayCommand SetGuildStoreGuildFilterCommand { get; }
        public RelayCommand SetGuildStoreStatusFilterCommand { get; }
        public RelayCommand SetSellQueueFilterCommand { get; }
        public RelayCommand ToggleCollectibleFavoritesOnlyCommand { get; }
        public RelayCommand SetSeasonTomeFilterCommand { get; }
        public RelayCommand SetSeasonTomeTrackFilterCommand { get; }
        public RelayCommand SetSeasonTomeStatusFilterCommand { get; }
        public RelayCommand OpenUespPageCommand { get; }
        public RelayCommand SetAchievementSubTabCommand { get; }
        public RelayCommand FilterAchievementsByCategoryCommand { get; }
        public RelayCommand SetActivitiesSubModeCommand { get; }
        public RelayCommand SetScribingSubModeCommand { get; }
        public RelayCommand SetScribingStatusFilterCommand { get; }
        public RelayCommand SetZoneGuideSubModeCommand { get; }
        public RelayCommand SetSurveyTypeFilterCommand { get; }
        public RelayCommand SetSurveyZoneFilterCommand { get; }
        public AsyncRelayCommand RescanCommand { get; }
        public AsyncRelayCommand SyncTtcCommand { get; }
        public RelayCommand ExportAllCsvCommand { get; }
        public RelayCommand ExportCurrentTabCsvCommand { get; }
        public RelayCommand ExportJsonCommand { get; }
        public RelayCommand DismissMergeBannerCommand { get; }
        public AsyncRelayCommand ClearAccountCacheCommand { get; }

        public bool IsBusy
        {
            get => _isBusy;
            private set { if (_isBusy != value) { _isBusy = value; OnPropertyChanged(); } }
        }

        public bool HasData
        {
            get => _hasData;
            private set { if (_hasData != value) { _hasData = value; OnPropertyChanged(); OnPropertyChanged(nameof(ShowEmptyState)); } }
        }

        public bool ShowEmptyState => !_hasData;

        public string StatusMessage
        {
            get => _statusMessage;
            private set { if (_statusMessage != value) { _statusMessage = value; OnPropertyChanged(); } }
        }

        public bool IsMergeProtectionBannerVisible
        {
            get => _isMergeProtectionBannerVisible;
            private set { if (_isMergeProtectionBannerVisible != value) { _isMergeProtectionBannerVisible = value; OnPropertyChanged(); } }
        }

        public string ProtectedMergeBannerText
        {
            get => _protectedMergeBannerText;
            private set { if (_protectedMergeBannerText != value) { _protectedMergeBannerText = value; OnPropertyChanged(); } }
        }

        public string MergeSafetyStatusText =>
            _vault.Accounts.Count > 0
                ? $"Merge Safety: {_vault.Accounts.Count} account(s) cached"
                : "Merge Safety: Active";

        public string? SavedVarsPath
        {
            get => _savedVarsPath;
            private set { if (_savedVarsPath != value) { _savedVarsPath = value; OnPropertyChanged(); OnPropertyChanged(nameof(SavedVarsDisplay)); } }
        }

        public string SavedVarsDisplay => string.IsNullOrEmpty(_savedVarsPath)
            ? "SavedVariables not located — click Load Lua..."
            : _savedVarsPath!;

        public string TtcStatusText
        {
            get
            {
                var loaded = _ttcByServer.Values.Where(v => v.IsLoaded).ToList();
                if (loaded.Count == 0)
                    return "TTC: Not loaded (click Sync TTC)";
                int totalItems = loaded.Max(v => v.IndexedItemCount);
                long maxTs = loaded.Max(v => v.TimeStamp);
                return $"TTC: {totalItems:N0} items ({CatalogClassifier.FormatTimestamp(maxTs)})";
            }
        }

        public string LastScanText => _vault.LatestScanTimestamp > 0
            ? $"Last scan: {CatalogClassifier.FormatTimestamp(_vault.LatestScanTimestamp)}"
            : "No scan loaded";

        public string ValuationCardHeader => _includeGuildBanks
            ? "VAULT TTC VALUATION (INCL. GUILD)"
            : "PERSONAL TTC VALUATION";

        public string SelectedNavKey
        {
            get => _selectedNavKey;
            set
            {
                if (_selectedNavKey != value && !string.IsNullOrWhiteSpace(value))
                {
                    _selectedNavKey = value;
                    if (_selectedNavKey == "Furnishings")
                    {
                        // Keep user's selected Gallery/Table mode for Furnishings
                    }
                    else if (SupportsGalleryToggle)
                        _isGalleryMode = true;

                    SyncNavSelection();
                    _globalPrefs.SelectedNavKey = value;
                    SaveGlobalPrefsBestEffort();
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(CurrentSectionTitle));
                    OnPropertyChanged(nameof(SupportsGalleryToggle));
                    OnPropertyChanged(nameof(SupportsItemFilters));
                    OnPropertyChanged(nameof(IsItemDataGridVisible));
                    OnPropertyChanged(nameof(ActiveItemList));
                    OnPropertyChanged(nameof(IsGalleryMode));
                    OnPropertyChanged(nameof(IsTableMode));
                    OnPropertyChanged(nameof(IsGalleryRenderVisible));
                    OnPropertyChanged(nameof(IsCollectionTableVisible));
                    OnPropertyChanged(nameof(IsTableGallerySectionActive));
                    OnPropertyChanged(nameof(IsAntiquitiesSection));
                    OnPropertyChanged(nameof(IsAntiquitiesLeadsTableVisible));
                    OnPropertyChanged(nameof(IsAntiquitiesCodexTableVisible));
                    OnPropertyChanged(nameof(IsAntiquitiesCodexFilterVisible));
                    OnPropertyChanged(nameof(IsFurnishingsSection));
                    OnPropertyChanged(nameof(IsMotifsSection));
                    OnPropertyChanged(nameof(IsMotifsTableVisible));
                    OnPropertyChanged(nameof(IsOutfitStylesTableVisible));
                    OnPropertyChanged(nameof(IsRecipesSection));
                    OnPropertyChanged(nameof(IsRecipesTableVisible));
                    OnPropertyChanged(nameof(IsGuildStoresSection));
                    OnPropertyChanged(nameof(IsCollectiblesSection));
                    OnPropertyChanged(nameof(IsSeasonTomesSection));
                    OnPropertyChanged(nameof(ShowCodexLegacyBanner));
                    OnPropertyChanged(nameof(ShowOutfitStylesEmptyBanner));
                    OnPropertyChanged(nameof(ShowGuildListingsEmptyState));
                    OnPropertyChanged(nameof(ShowSeasonTomesEmptyState));
                    RebuildLocationFilterOptions();
                    RebuildCollectibleFilterOptions();
                    RebuildActiveGalleryCards();
                }
            }
        }

        public string CurrentSectionTitle =>
            NavItems.FirstOrDefault(n => n.Key == _selectedNavKey)?.Title ?? "Account Summary";

        public bool SupportsGalleryToggle =>
            _selectedNavKey == "Houses" || _selectedNavKey == "Mounts" ||
            _selectedNavKey == "Pets" || _selectedNavKey == "Collectibles" ||
            _selectedNavKey == "Companions" ||
            _selectedNavKey == "Antiquities" || _selectedNavKey == "Furnishings" ||
            _selectedNavKey == "Motifs" || _selectedNavKey == "Recipes";

        public bool SupportsItemFilters =>
            _selectedNavKey == "Inventory" || _selectedNavKey == "CraftBag" ||
            _selectedNavKey == "GuildBanks" || _selectedNavKey == "Furnishings";

        public bool IsItemDataGridVisible =>
            SupportsItemFilters && !(_selectedNavKey == "Furnishings" && _isGalleryMode);

        public IReadOnlyList<CatalogItem> ActiveItemList =>
            _selectedNavKey == "CraftBag" ? FilteredCraftBag :
            _selectedNavKey == "GuildBanks" ? FilteredGuildBanks :
            _selectedNavKey == "Furnishings" ? FilteredFurnishings :
            FilteredInventory;

        public bool IsGalleryRenderVisible => SupportsGalleryToggle && _isGalleryMode;
        public bool IsCollectionTableVisible =>
            SupportsGalleryToggle && !_isGalleryMode &&
            _selectedNavKey != "Furnishings" && _selectedNavKey != "Antiquities" &&
            _selectedNavKey != "Motifs" && _selectedNavKey != "Recipes";

        public bool IsAntiquitiesSection => _selectedNavKey == "Antiquities";
        public bool IsAntiquitiesLeadsTableVisible => _selectedNavKey == "Antiquities" && !_isGalleryMode && _antiquitiesSubMode == "Leads";
        public bool IsAntiquitiesCodexTableVisible => _selectedNavKey == "Antiquities" && !_isGalleryMode && _antiquitiesSubMode == "Codex";

        public bool IsMotifsSection => _selectedNavKey == "Motifs";
        public bool IsMotifsTableVisible => _selectedNavKey == "Motifs" && !_isGalleryMode && _motifsSubMode == "Crafting";
        public bool IsOutfitStylesTableVisible => _selectedNavKey == "Motifs" && !_isGalleryMode && _motifsSubMode == "OutfitStyles";
        public bool IsRecipesSection => _selectedNavKey == "Recipes";
        public bool IsRecipesTableVisible => _selectedNavKey == "Recipes" && !_isGalleryMode;
        public bool IsGuildStoresSection => _selectedNavKey == "GuildStores";
        public bool IsCollectiblesSection => _selectedNavKey == "Collectibles";
        public bool IsSeasonTomesSection => _selectedNavKey == "SeasonTomes";

        public bool IsTableGallerySectionActive =>
            _selectedNavKey != "Summary" && _selectedNavKey != "Accomplishments" &&
            _selectedNavKey != "SeasonTomes" && _selectedNavKey != "Activities" &&
            _selectedNavKey != "SurveysAndMaps" && _selectedNavKey != "Scribing" &&
            _selectedNavKey != "ZoneGuide" &&
            _selectedNavKey != "Characters" && _selectedNavKey != "Achievements" &&
            _selectedNavKey != "Sets" && _selectedNavKey != "Lorebooks" &&
            _selectedNavKey != "GuildStores";

        public string AntiquitiesSubMode
        {
            get => _antiquitiesSubMode;
            set
            {
                string next = string.Equals(value, "Codex", StringComparison.OrdinalIgnoreCase) ? "Codex" : "Leads";
                if (_antiquitiesSubMode != next)
                {
                    _antiquitiesSubMode = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsAntiquitiesLeadsMode));
                    OnPropertyChanged(nameof(IsAntiquitiesCodexMode));
                    OnPropertyChanged(nameof(IsAntiquitiesCodexFilterVisible));
                    OnPropertyChanged(nameof(IsAntiquitiesLeadsTableVisible));
                    OnPropertyChanged(nameof(IsAntiquitiesCodexTableVisible));
                    OnPropertyChanged(nameof(ShowCodexLegacyBanner));
                    UpdateNavBadges();
                    RebuildActiveGalleryCards();
                }
            }
        }
        public bool IsAntiquitiesLeadsMode => _antiquitiesSubMode == "Leads";
        public bool IsAntiquitiesCodexMode => _antiquitiesSubMode == "Codex";
        public bool IsAntiquitiesCodexFilterVisible => _selectedNavKey == "Antiquities" && _antiquitiesSubMode == "Codex";

        public string CodexStatusFilter
        {
            get => _codexStatusFilter;
            set
            {
                string next = string.Equals(value, "Mastered", StringComparison.OrdinalIgnoreCase) ? "Mastered"
                    : string.Equals(value, "All", StringComparison.OrdinalIgnoreCase) ? "All"
                    : "Discovered";
                if (_codexStatusFilter != next)
                {
                    _codexStatusFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsCodexFilterDiscovered));
                    OnPropertyChanged(nameof(IsCodexFilterMastered));
                    OnPropertyChanged(nameof(IsCodexFilterAll));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsCodexFilterDiscovered => _codexStatusFilter == "Discovered";
        public bool IsCodexFilterMastered => _codexStatusFilter == "Mastered";
        public bool IsCodexFilterAll => _codexStatusFilter == "All";

        public bool IsFurnishingsSection => _selectedNavKey == "Furnishings";
        public string FurnishingsSubMode
        {
            get => _furnishingsSubMode;
            set
            {
                string next = string.Equals(value, "Placed", StringComparison.OrdinalIgnoreCase) ? "Placed"
                    : string.Equals(value, "All", StringComparison.OrdinalIgnoreCase) ? "All"
                    : "Storage";
                if (_furnishingsSubMode != next)
                {
                    _furnishingsSubMode = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsFurnishingsStorageMode));
                    OnPropertyChanged(nameof(IsFurnishingsPlacedMode));
                    OnPropertyChanged(nameof(IsFurnishingsAllMode));
                    RebuildLocationFilterOptions();
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsFurnishingsStorageMode => _furnishingsSubMode == "Storage";
        public bool IsFurnishingsPlacedMode => _furnishingsSubMode == "Placed";
        public bool IsFurnishingsAllMode => _furnishingsSubMode == "All";

        public string MotifsSubMode
        {
            get => _motifsSubMode;
            set
            {
                string next = string.Equals(value, "OutfitStyles", StringComparison.OrdinalIgnoreCase) ? "OutfitStyles" : "Crafting";
                if (_motifsSubMode != next)
                {
                    _motifsSubMode = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsMotifsCraftingMode));
                    OnPropertyChanged(nameof(IsMotifsOutfitMode));
                    OnPropertyChanged(nameof(IsMotifsTableVisible));
                    OnPropertyChanged(nameof(IsOutfitStylesTableVisible));
                    OnPropertyChanged(nameof(ShowOutfitStylesEmptyBanner));
                    UpdateNavBadges();
                    RebuildActiveGalleryCards();
                }
            }
        }
        public bool IsMotifsCraftingMode => _motifsSubMode == "Crafting";
        public bool IsMotifsOutfitMode => _motifsSubMode == "OutfitStyles";

        public string MotifStatusFilter
        {
            get => _motifStatusFilter;
            set
            {
                string next = value == "Complete" ? "Complete" : value == "Partial" ? "Partial" : "All";
                if (_motifStatusFilter != next)
                {
                    _motifStatusFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsMotifFilterAll));
                    OnPropertyChanged(nameof(IsMotifFilterComplete));
                    OnPropertyChanged(nameof(IsMotifFilterPartial));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsMotifFilterAll => _motifStatusFilter == "All";
        public bool IsMotifFilterComplete => _motifStatusFilter == "Complete";
        public bool IsMotifFilterPartial => _motifStatusFilter == "Partial";

        public string RecipeTypeFilter
        {
            get => _recipeTypeFilter;
            set
            {
                string next = value == "Furnishing" ? "Furnishing" : value == "Provisioning" ? "Provisioning" : "All";
                if (_recipeTypeFilter != next)
                {
                    _recipeTypeFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsRecipeFilterAll));
                    OnPropertyChanged(nameof(IsRecipeFilterFurnishing));
                    OnPropertyChanged(nameof(IsRecipeFilterProvisioning));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsRecipeFilterAll => _recipeTypeFilter == "All";
        public bool IsRecipeFilterFurnishing => _recipeTypeFilter == "Furnishing";
        public bool IsRecipeFilterProvisioning => _recipeTypeFilter == "Provisioning";

        public string SetCollectionStatusFilter
        {
            get => _setCollectionStatusFilter;
            set
            {
                string next = value == "Complete" ? "Complete" : value == "InProgress" ? "InProgress" : "All";
                if (_setCollectionStatusFilter != next)
                {
                    _setCollectionStatusFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsSetFilterAll));
                    OnPropertyChanged(nameof(IsSetFilterComplete));
                    OnPropertyChanged(nameof(IsSetFilterInProgress));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsSetFilterAll => _setCollectionStatusFilter == "All";
        public bool IsSetFilterComplete => _setCollectionStatusFilter == "Complete";
        public bool IsSetFilterInProgress => _setCollectionStatusFilter == "InProgress";

        public string GuildStoresSubMode
        {
            get => _guildStoresSubMode;
            set
            {
                string next = value == "SellQueue" ? "SellQueue" : "Listings";
                if (_guildStoresSubMode != next)
                {
                    _guildStoresSubMode = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsGuildStoresListingsMode));
                    OnPropertyChanged(nameof(IsGuildStoresSellQueueMode));
                    OnPropertyChanged(nameof(ShowGuildListingsEmptyState));
                    UpdateNavBadges();
                }
            }
        }
        public bool IsGuildStoresListingsMode => _guildStoresSubMode == "Listings";
        public bool IsGuildStoresSellQueueMode => _guildStoresSubMode == "SellQueue";

        public string GuildStoreGuildFilter
        {
            get => _guildStoreGuildFilter;
            set
            {
                string next = string.IsNullOrWhiteSpace(value) ? "All Guilds" : value;
                if (_guildStoreGuildFilter != next)
                {
                    _guildStoreGuildFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsGuildStoreGuildFiltered));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsGuildStoreGuildFiltered => !string.Equals(_guildStoreGuildFilter, "All Guilds", StringComparison.OrdinalIgnoreCase);

        public string GuildStoreStatusFilter
        {
            get => _guildStoreStatusFilter;
            set
            {
                string next = (value == "Competitive" || value == "Underpriced" || value == "Overpriced" || value == "Expiring") ? value : "All";
                if (_guildStoreStatusFilter != next)
                {
                    _guildStoreStatusFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsGuildStoreFilterAll));
                    OnPropertyChanged(nameof(IsGuildStoreFilterCompetitive));
                    OnPropertyChanged(nameof(IsGuildStoreFilterUnderpriced));
                    OnPropertyChanged(nameof(IsGuildStoreFilterOverpriced));
                    OnPropertyChanged(nameof(IsGuildStoreFilterExpiring));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsGuildStoreFilterAll => _guildStoreStatusFilter == "All";
        public bool IsGuildStoreFilterCompetitive => _guildStoreStatusFilter == "Competitive";
        public bool IsGuildStoreFilterUnderpriced => _guildStoreStatusFilter == "Underpriced";
        public bool IsGuildStoreFilterOverpriced => _guildStoreStatusFilter == "Overpriced";
        public bool IsGuildStoreFilterExpiring => _guildStoreStatusFilter == "Expiring";

        public string SellQueueFilter
        {
            get => _sellQueueFilter;
            set
            {
                string next = (value == "HighValue" || value == "Materials" || value == "MotifsPlans") ? value : "All";
                if (_sellQueueFilter != next)
                {
                    _sellQueueFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsSellQueueFilterAll));
                    OnPropertyChanged(nameof(IsSellQueueFilterHighValue));
                    OnPropertyChanged(nameof(IsSellQueueFilterMaterials));
                    OnPropertyChanged(nameof(IsSellQueueFilterMotifsPlans));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsSellQueueFilterAll => _sellQueueFilter == "All";
        public bool IsSellQueueFilterHighValue => _sellQueueFilter == "HighValue";
        public bool IsSellQueueFilterMaterials => _sellQueueFilter == "Materials";
        public bool IsSellQueueFilterMotifsPlans => _sellQueueFilter == "MotifsPlans";

        public string CollectibleTypeFilter
        {
            get => _collectibleTypeFilter;
            set
            {
                string next = string.IsNullOrWhiteSpace(value) ? "All Types" : value;
                if (_collectibleTypeFilter != next)
                {
                    _collectibleTypeFilter = next;
                    _collectibleCategoryFilter = "All Categories";
                    OnPropertyChanged();
                    RebuildCollectibleCategoryOptionsOnly();
                    RebuildFilteredViews();
                }
            }
        }

        public string CollectibleCategoryFilter
        {
            get => _collectibleCategoryFilter;
            set
            {
                string next = string.IsNullOrWhiteSpace(value) ? "All Categories" : value;
                if (_collectibleCategoryFilter != next)
                {
                    _collectibleCategoryFilter = next;
                    OnPropertyChanged();
                    RebuildFilteredViews();
                }
            }
        }

        public string CollectibleSortOption
        {
            get => _collectibleSortOption;
            set
            {
                string next = string.IsNullOrWhiteSpace(value) ? "Priority (Default)" : value;
                if (_collectibleSortOption != next)
                {
                    _collectibleSortOption = next;
                    OnPropertyChanged();
                    RebuildFilteredViews();
                }
            }
        }

        public bool CollectibleFavoritesOnly
        {
            get => _collectibleFavoritesOnly;
            set
            {
                if (_collectibleFavoritesOnly != value)
                {
                    _collectibleFavoritesOnly = value;
                    OnPropertyChanged();
                    RebuildFilteredViews();
                }
            }
        }

        public IReadOnlyList<string> CollectibleTypeFilterOptions { get; private set; } = new[] { "All Types" };
        public IReadOnlyList<string> CollectibleCategoryFilterOptions { get; private set; } = new[] { "All Categories" };
        public IReadOnlyList<string> CollectibleSortOptions { get; } = new[]
        {
            "Priority (Default)",
            "Name (A → Z)",
            "Name (Z → A)",
            "Type (A → Z)",
            "Category (A → Z)",
            "Favorites First",
            "Active First",
            "Unlocked ID (Newest)",
        };

        public bool HasGuildStores => FilteredGuildStores.Count > 0;
        public bool ShowGuildListingsEmptyState => HasData && IsGuildStoresListingsMode && FilteredGuildListings.Count == 0;

        public string SeasonTomeFilter
        {
            get => _seasonTomeFilter;
            set
            {
                string next = string.IsNullOrWhiteSpace(value) ? "All Tomes" : value;
                if (_seasonTomeFilter != next)
                {
                    _seasonTomeFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsSeasonTomeFiltered));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsSeasonTomeFiltered => !string.Equals(_seasonTomeFilter, "All Tomes", StringComparison.OrdinalIgnoreCase);

        public string SeasonTomeTrackFilter
        {
            get => _seasonTomeTrackFilter;
            set
            {
                string next = (value == "Primary" || value == "Secondary") ? value : "All";
                if (_seasonTomeTrackFilter != next)
                {
                    _seasonTomeTrackFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsSeasonTomeTrackAll));
                    OnPropertyChanged(nameof(IsSeasonTomeTrackPrimary));
                    OnPropertyChanged(nameof(IsSeasonTomeTrackSecondary));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsSeasonTomeTrackAll => _seasonTomeTrackFilter == "All";
        public bool IsSeasonTomeTrackPrimary => _seasonTomeTrackFilter == "Primary";
        public bool IsSeasonTomeTrackSecondary => _seasonTomeTrackFilter == "Secondary";

        public string SeasonTomeStatusFilter
        {
            get => _seasonTomeStatusFilter;
            set
            {
                string next = (value == "Base" || value == "Bonus" || value == "Featured" || value == "Claimed") ? value : "All";
                if (_seasonTomeStatusFilter != next)
                {
                    _seasonTomeStatusFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsSeasonTomeStatusAll));
                    OnPropertyChanged(nameof(IsSeasonTomeStatusBase));
                    OnPropertyChanged(nameof(IsSeasonTomeStatusBonus));
                    OnPropertyChanged(nameof(IsSeasonTomeStatusFeatured));
                    OnPropertyChanged(nameof(IsSeasonTomeStatusClaimed));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsSeasonTomeStatusAll => _seasonTomeStatusFilter == "All";
        public bool IsSeasonTomeStatusBase => _seasonTomeStatusFilter == "Base";
        public bool IsSeasonTomeStatusBonus => _seasonTomeStatusFilter == "Bonus";
        public bool IsSeasonTomeStatusFeatured => _seasonTomeStatusFilter == "Featured";
        public bool IsSeasonTomeStatusClaimed => _seasonTomeStatusFilter == "Claimed";

        public bool HasSeasonTomes => FilteredSeasonTomes.Count > 0;
        public bool HasFeaturedTomeRewards => FilteredFeaturedTomeRewards.Count > 0;
        public bool ShowSeasonTomesEmptyState => HasData && IsSeasonTomesSection && FilteredSeasonTomeRewards.Count == 0;

        public string AchievementSubTab
        {
            get => _achievementSubTab;
            set
            {
                string next = value == "InProgress" ? "InProgress" : value == "Titles" ? "Titles" : "Completed";
                if (_achievementSubTab != next)
                {
                    _achievementSubTab = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsAchievementCompletedTab));
                    OnPropertyChanged(nameof(IsAchievementInProgressTab));
                    OnPropertyChanged(nameof(IsAchievementTitlesTab));
                }
            }
        }
        public bool IsAchievementCompletedTab => _achievementSubTab == "Completed";
        public bool IsAchievementInProgressTab => _achievementSubTab == "InProgress";
        public bool IsAchievementTitlesTab => _achievementSubTab == "Titles";

        public bool ShowAccomplishmentsLegacyBanner =>
            HasData && SummaryMetrics.AchievementPointsEarned == 0 && FilteredTitles.Count == 0 && SummaryMetrics.InProgressAchievementsCount == 0;
        public bool ShowStickerbookLegacyBanner =>
            HasData && FilteredSets.Count == 0 && FilteredLorebooks.Count == 0 &&
            string.IsNullOrWhiteSpace(_searchText) && _setCollectionStatusFilter == "All";
        public bool ShowCodexLegacyBanner =>
            HasData && _selectedNavKey == "Antiquities" && _antiquitiesSubMode == "Codex" && FilteredCodex.Count == 0 && string.IsNullOrWhiteSpace(_searchText);
        public bool ShowOutfitStylesEmptyBanner =>
            HasData && _selectedNavKey == "Motifs" && _motifsSubMode == "OutfitStyles" && FilteredOutfitStyles.Count == 0 && string.IsNullOrWhiteSpace(_searchText);

        public string SelectedAchievementCategoryFilter
        {
            get => _selectedAchievementCategoryFilter;
            set
            {
                string next = string.IsNullOrWhiteSpace(value) ? "All Categories" : value;
                if (_selectedAchievementCategoryFilter != next)
                {
                    _selectedAchievementCategoryFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsAchievementCategoryFiltered));
                    RebuildFilteredViews();
                }
            }
        }

        public bool IsAchievementCategoryFiltered => !string.Equals(_selectedAchievementCategoryFilter, "All Categories", StringComparison.OrdinalIgnoreCase);

        public int GalleryColumns
        {
            get => _galleryColumns;
            private set
            {
                if (_galleryColumns != value)
                {
                    _galleryColumns = value;
                    OnPropertyChanged();
                    RechunkGalleryRows();
                }
            }
        }

        public void UpdateGalleryViewportWidth(double availableWidth)
        {
            if (double.IsNaN(availableWidth) || double.IsInfinity(availableWidth) || availableWidth <= 0)
                return;

            int cols = (int)Math.Floor((availableWidth + 12.0) / 224.0);
            cols = Math.Max(2, Math.Min(8, cols));
            GalleryColumns = cols;
        }

        public string SelectedScope
        {
            get => _selectedScope;
            set
            {
                if (_selectedScope != value && !string.IsNullOrWhiteSpace(value))
                {
                    _selectedScope = value;
                    _globalPrefs.SelectedScope = value;
                    SaveGlobalPrefsBestEffort();

                    _scopedPrefs = LoadScopePreferences(value);
                    ApplyScopedPreferencesState();

                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IncludeGuildBanks));
                    OnPropertyChanged(nameof(IncludeHidden));
                    OnPropertyChanged(nameof(ValuationCardHeader));
                    RebuildLocationFilterOptions();
                    RebuildCollectibleFilterOptions();
                    RebuildFilteredViews();
                }
            }
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                string next = value ?? string.Empty;
                if (_searchText != next)
                {
                    _searchText = next;
                    OnPropertyChanged();
                    ScheduleSearchFilter();
                }
            }
        }

        public string QualityFilter
        {
            get => _qualityFilter;
            set { if (_qualityFilter != value) { _qualityFilter = value ?? "All Qualities"; OnPropertyChanged(); RebuildFilteredViews(); } }
        }

        public string BoundFilter
        {
            get => _boundFilter;
            set { if (_boundFilter != value) { _boundFilter = value ?? "All"; OnPropertyChanged(); RebuildFilteredViews(); } }
        }

        public string LocationFilter
        {
            get => _locationFilter;
            set { if (_locationFilter != value) { _locationFilter = value ?? "All Locations"; OnPropertyChanged(); RebuildFilteredViews(); } }
        }

        public string ActiveQuickPill
        {
            get => _activeQuickPill;
            set { if (_activeQuickPill != value) { _activeQuickPill = value ?? "All"; OnPropertyChanged(); } }
        }

        public bool IncludeGuildBanks
        {
            get => _includeGuildBanks;
            set
            {
                if (_includeGuildBanks != value)
                {
                    _includeGuildBanks = value;
                    _scopedPrefs.IncludeGuildBanks = value;
                    SaveScopedPrefsBestEffort();
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(ValuationCardHeader));
                    RebuildFilteredViews();
                }
            }
        }

        public bool IncludeHidden
        {
            get => _includeHidden;
            set
            {
                if (_includeHidden != value)
                {
                    _includeHidden = value;
                    _scopedPrefs.IncludeHidden = value;
                    SaveScopedPrefsBestEffort();
                    OnPropertyChanged();
                    RebuildFilteredViews();
                }
            }
        }

        public bool IsGalleryMode
        {
            get => _isGalleryMode;
            set
            {
                if (_isGalleryMode != value)
                {
                    _isGalleryMode = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsTableMode));
                    OnPropertyChanged(nameof(IsGalleryRenderVisible));
                    OnPropertyChanged(nameof(IsCollectionTableVisible));
                    OnPropertyChanged(nameof(IsItemDataGridVisible));
                    OnPropertyChanged(nameof(IsMotifsTableVisible));
                    OnPropertyChanged(nameof(IsOutfitStylesTableVisible));
                    OnPropertyChanged(nameof(IsRecipesTableVisible));
                    RebuildActiveGalleryCards();
                }
            }
        }

        public bool IsTableMode => !_isGalleryMode;

        public bool IsHiddenDrawerOpen
        {
            get => _isHiddenDrawerOpen;
            set { if (_isHiddenDrawerOpen != value) { _isHiddenDrawerOpen = value; OnPropertyChanged(); } }
        }

        public bool IsUndoToastVisible
        {
            get => _isUndoToastVisible;
            private set { if (_isUndoToastVisible != value) { _isUndoToastVisible = value; OnPropertyChanged(); } }
        }

        public string UndoBannerText
        {
            get => _undoBannerText;
            private set { if (_undoBannerText != value) { _undoBannerText = value; OnPropertyChanged(); } }
        }

        public CharacterProfile? SelectedCharacter
        {
            get => _selectedCharacter;
            set { if (_selectedCharacter != value) { _selectedCharacter = value; OnPropertyChanged(); } }
        }

        public AlmanacVault Vault => _vault;
        public VaultMetrics SummaryMetrics { get; private set; } = new VaultMetrics();

        public string TotalGoldDisplay => $"{SummaryMetrics.TotalCurrencyGold:N0} g";
        public string TotalTtcValueDisplay => $"{SummaryMetrics.TotalTtcGoldValue:N0} g";
        public string GuildBankValueDisplay => $"{SummaryMetrics.GuildBankTtcGoldValue:N0} g";
        public string TransmuteDisplay => $"{SummaryMetrics.TotalTransmuteCrystals:N0}";
        public string WritVoucherDisplay => $"{SummaryMetrics.TotalWritVouchers:N0}";
        public string AchievementPointsDisplay => SummaryMetrics.AchievementPointsTotal > 0
            ? $"{SummaryMetrics.AchievementPointsEarned:N0} / {SummaryMetrics.AchievementPointsTotal:N0}"
            : $"{SummaryMetrics.AchievementPointsEarned:N0}";

        public string PlaytimeTotalDisplay => SummaryMetrics.TotalPlaytimeSeconds > 0
            ? $"{SummaryMetrics.TotalPlaytimeSeconds / 3600:N0}h {(SummaryMetrics.TotalPlaytimeSeconds % 3600) / 60}m"
            : "0h";
        public string SetCompletionDisplay => SummaryMetrics.SetPiecesTotal > 0
            ? $"{SummaryMetrics.SetPiecesUnlocked:N0} / {SummaryMetrics.SetPiecesTotal:N0}"
            : "—";
        public double SetCompletionPercent => SummaryMetrics.SetPiecesTotal > 0
            ? Math.Round(SummaryMetrics.SetPiecesUnlocked * 100.0 / SummaryMetrics.SetPiecesTotal, 1) : 0.0;
        public string LorebooksDisplay => SummaryMetrics.LorebooksTotal > 0
            ? $"{SummaryMetrics.LorebooksKnown:N0} / {SummaryMetrics.LorebooksTotal:N0}"
            : "—";
        public double LorebooksCompletionPercent => SummaryMetrics.LorebooksTotal > 0
            ? Math.Round(SummaryMetrics.LorebooksKnown * 100.0 / SummaryMetrics.LorebooksTotal, 1) : 0.0;
        public string CodexMasteryDisplay => SummaryMetrics.CodexTotalCount > 0
            ? $"{SummaryMetrics.CodexMasteredCount:N0} / {SummaryMetrics.CodexTotalCount:N0}"
            : "—";
        public double CodexCompletionPercent => SummaryMetrics.CodexTotalCount > 0
            ? Math.Round(SummaryMetrics.CodexMasteredCount * 100.0 / SummaryMetrics.CodexTotalCount, 1) : 0.0;
        public string TributeStandingDisplay => SummaryMetrics.AccountTributeRank > 0
            ? (!string.IsNullOrEmpty(SummaryMetrics.AccountTributeRankName) ? $"Rank {SummaryMetrics.AccountTributeRank} · {SummaryMetrics.AccountTributeRankName}" : $"Rank {SummaryMetrics.AccountTributeRank}")
            : "Not scanned yet";
        public double AchievementCompletionPercent => SummaryMetrics.AchievementPointsTotal > 0
            ? Math.Round(SummaryMetrics.AchievementPointsEarned * 100.0 / SummaryMetrics.AchievementPointsTotal, 1) : 0.0;

        public string GuildListingsValueDisplay => $"{SummaryMetrics.ActiveListedGold:N0} g";
        public string GuildListingsNetDisplay => $"{Math.Round(SummaryMetrics.ActiveListedGold * 0.93, 0):N0} g";
        public string GuildListingsCountDisplay => $"{SummaryMetrics.ActiveListingCount:N0} listings · {FilteredGuildStores.Count} guilds";
        public string ExpiringListingsDisplay => $"{SummaryMetrics.ExpiringListingsCount:N0}";
        public string SellQueueTotalDisplay => $"{FilteredSellQueue.Sum(i => i.TtcTotalPrice):N0} g";

        public string TradeBarsDisplay => $"{SummaryMetrics.TotalTradeBars:N0}";
        public string TomePointsDisplay => $"{SummaryMetrics.TotalTomePoints:N0}";
        public string TomeTokensSubDisplay => $"Tokens: {SummaryMetrics.TotalTomeTokens:N0} · Rerolls: {SummaryMetrics.TotalTomeChallengeRerolls:N0}";
        public string ActiveTomeNameDisplay => FilteredSeasonTomes.FirstOrDefault()?.Name ?? "No Active Tome";
        public string ActiveTomeMetaDisplay
        {
            get
            {
                var t = FilteredSeasonTomes.FirstOrDefault();
                return t == null
                    ? "Run /catalog in ESO (Update 49+)"
                    : $"{t.TiersDisplay} · Ends in {t.TimeRemainingText} · {t.TrackOwnershipDisplay}";
            }
        }
        public string SeasonTomeRewardsSummaryDisplay => FilteredSeasonTomeRewards.Count > 0
            ? $"{FilteredSeasonTomeRewards.Count:N0} shown ({FilteredSeasonTomes.Sum(t => t.ClaimedRewardsCount):N0} claimed)"
            : "0 rewards scanned";

        public string ActivitiesSubMode
        {
            get => _activitiesSubMode;
            set
            {
                if (_activitiesSubMode != value && !string.IsNullOrWhiteSpace(value))
                {
                    _activitiesSubMode = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsActivitiesEndeavorsMode));
                    OnPropertyChanged(nameof(IsActivitiesGoldenPursuitsMode));
                    OnPropertyChanged(nameof(IsActivitiesDailyLoginMode));
                    OnPropertyChanged(nameof(IsActivitiesArchiveMode));
                    OnPropertyChanged(nameof(IsActivitiesMailboxMode));
                }
            }
        }
        public bool IsActivitiesEndeavorsMode => _activitiesSubMode == "Endeavors";
        public bool IsActivitiesGoldenPursuitsMode => _activitiesSubMode == "GoldenPursuits";
        public bool IsActivitiesDailyLoginMode => _activitiesSubMode == "DailyLogin";
        public bool IsActivitiesArchiveMode => _activitiesSubMode == "InfiniteArchive";
        public bool IsActivitiesMailboxMode => _activitiesSubMode == "Mailbox";

        public string ScribingSubMode
        {
            get => _scribingSubMode;
            set
            {
                if (_scribingSubMode != value && !string.IsNullOrWhiteSpace(value))
                {
                    _scribingSubMode = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsScribingScriptsMode));
                    OnPropertyChanged(nameof(IsScribingSkillLinesMode));
                    OnPropertyChanged(nameof(IsScribingArmoryMode));
                    UpdateNavBadges();
                }
            }
        }
        public bool IsScribingScriptsMode => _scribingSubMode == "Scribing";
        public bool IsScribingSkillLinesMode => _scribingSubMode == "SkillLines";
        public bool IsScribingArmoryMode => _scribingSubMode == "Armory";

        public string ScribingStatusFilter
        {
            get => _scribingStatusFilter;
            set
            {
                string next = value == "Unlocked" ? "Unlocked" : value == "Locked" ? "Locked" : "All";
                if (_scribingStatusFilter != next)
                {
                    _scribingStatusFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsScribingFilterAll));
                    OnPropertyChanged(nameof(IsScribingFilterUnlocked));
                    OnPropertyChanged(nameof(IsScribingFilterLocked));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsScribingFilterAll => _scribingStatusFilter == "All";
        public bool IsScribingFilterUnlocked => _scribingStatusFilter == "Unlocked";
        public bool IsScribingFilterLocked => _scribingStatusFilter == "Locked";

        public string ZoneGuideSubMode
        {
            get => _zoneGuideSubMode;
            set
            {
                string next = string.Equals(value, "Cadwell", StringComparison.OrdinalIgnoreCase) ? "Cadwell" : "ZoneGuide";
                if (_zoneGuideSubMode != next)
                {
                    _zoneGuideSubMode = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsZoneGuideMainMode));
                    OnPropertyChanged(nameof(IsZoneGuideCadwellMode));
                    UpdateNavBadges();
                }
            }
        }
        public bool IsZoneGuideMainMode => _zoneGuideSubMode == "ZoneGuide";
        public bool IsZoneGuideCadwellMode => _zoneGuideSubMode == "Cadwell";

        public string SurveyTypeFilter
        {
            get => _surveyTypeFilter;
            set
            {
                string next = value == "Survey" ? "Survey" : value == "Treasure Map" ? "Treasure Map" : "All";
                if (_surveyTypeFilter != next)
                {
                    _surveyTypeFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsSurveyFilterAll));
                    OnPropertyChanged(nameof(IsSurveyFilterSurvey));
                    OnPropertyChanged(nameof(IsSurveyFilterMap));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsSurveyFilterAll => _surveyTypeFilter == "All";
        public bool IsSurveyFilterSurvey => _surveyTypeFilter == "Survey";
        public bool IsSurveyFilterMap => _surveyTypeFilter == "Treasure Map";

        public string SurveyZoneFilter
        {
            get => _surveyZoneFilter;
            set
            {
                string next = string.IsNullOrWhiteSpace(value) ? "All Zones" : value;
                if (_surveyZoneFilter != next)
                {
                    _surveyZoneFilter = next;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsSurveyZoneFiltered));
                    RebuildFilteredViews();
                }
            }
        }
        public bool IsSurveyZoneFiltered => !string.Equals(_surveyZoneFilter, "All Zones", StringComparison.OrdinalIgnoreCase);

        public string ArchivalFortunesDisplay => $"{SummaryMetrics.TotalArchivalFortunes:N0}";
        public string InboxGoldDisplay => $"{SummaryMetrics.TotalInboxGold:N0} g";
        public string MailCountDisplay => $"{SummaryMetrics.TotalMailCount:N0}";
        public string SurveysTotalUnitsDisplay => $"{FilteredSurveysAndMaps.Sum(s => s.Count):N0}";
        public string ArchiveProgressDisplay => FilteredInfiniteArchive.FirstOrDefault()?.ProgressionDisplay ?? "—";
        public int ScribingUnlockedCount => FilteredScribingEntries.Count(s => s.IsUnlocked);
        public int DailyLoginClaimedCount => FilteredDailyLoginRewards.Count(d => d.IsClaimed);

        public int HiddenCount => HiddenEntries.Count;

        public IReadOnlyList<string> AccountScopes { get; private set; } = new[] { "All Accounts" };
        public IReadOnlyList<string> QualityFilterOptions { get; } = new[]
        {
            "All Qualities", "Mythic", "Legendary", "Epic", "Superior", "Fine", "Normal", "Trash",
        };
        public IReadOnlyList<string> BoundFilterOptions { get; } = new[] { "All", "Unbound", "Bound" };
        public IReadOnlyList<string> LocationFilterOptions { get; private set; } = new[] { "All Locations" };

        public IReadOnlyList<ChartSlice> QualitySlices { get; private set; } = Array.Empty<ChartSlice>();
        public IReadOnlyList<ChartSlice> LocationBars { get; private set; } = Array.Empty<ChartSlice>();

        public IReadOnlyList<AccountSummary> FilteredAccounts { get; private set; } = Array.Empty<AccountSummary>();
        public IReadOnlyList<CharacterProfile> FilteredCharacters { get; private set; } = Array.Empty<CharacterProfile>();
        public IReadOnlyList<CatalogItem> FilteredInventory { get; private set; } = Array.Empty<CatalogItem>();
        public IReadOnlyList<CatalogItem> FilteredCraftBag { get; private set; } = Array.Empty<CatalogItem>();
        public IReadOnlyList<CatalogItem> FilteredGuildBanks { get; private set; } = Array.Empty<CatalogItem>();
        public IReadOnlyList<CatalogItem> FilteredFurnishings { get; private set; } = Array.Empty<CatalogItem>();
        public IReadOnlyList<CatalogItem> HiddenInventory { get; private set; } = Array.Empty<CatalogItem>();
        public IReadOnlyList<HiddenVaultEntry> HiddenEntries { get; private set; } = Array.Empty<HiddenVaultEntry>();
        public IReadOnlyList<RecipeEntry> FilteredRecipes { get; private set; } = Array.Empty<RecipeEntry>();
        public IReadOnlyList<MotifEntry> FilteredMotifs { get; private set; } = Array.Empty<MotifEntry>();
        public IReadOnlyList<TraitResearchEntry> FilteredTraits { get; private set; } = Array.Empty<TraitResearchEntry>();
        public IReadOnlyList<CollectibleEntry> FilteredHouses { get; private set; } = Array.Empty<CollectibleEntry>();
        public IReadOnlyList<CollectibleEntry> FilteredMounts { get; private set; } = Array.Empty<CollectibleEntry>();
        public IReadOnlyList<CollectibleEntry> FilteredPets { get; private set; } = Array.Empty<CollectibleEntry>();
        public IReadOnlyList<CollectibleEntry> FilteredCollectibles { get; private set; } = Array.Empty<CollectibleEntry>();
        public IReadOnlyList<CollectibleEntry> FilteredOutfitStyles { get; private set; } = Array.Empty<CollectibleEntry>();
        public IReadOnlyList<AntiquityLeadEntry> FilteredAntiquities { get; private set; } = Array.Empty<AntiquityLeadEntry>();
        public IReadOnlyList<AchievementCategorySummary> FilteredAchievementCategories { get; private set; } = Array.Empty<AchievementCategorySummary>();
        public IReadOnlyList<CompletedAchievementEntry> FilteredAchievements { get; private set; } = Array.Empty<CompletedAchievementEntry>();
        public IReadOnlyList<InProgressAchievementEntry> FilteredInProgressAchievements { get; private set; } = Array.Empty<InProgressAchievementEntry>();
        public IReadOnlyList<TitleEntry> FilteredTitles { get; private set; } = Array.Empty<TitleEntry>();
        public IReadOnlyList<SetCollectionEntry> FilteredSets { get; private set; } = Array.Empty<SetCollectionEntry>();
        public IReadOnlyList<LorebookCollectionEntry> FilteredLorebooks { get; private set; } = Array.Empty<LorebookCollectionEntry>();
        public IReadOnlyList<AntiquityCodexEntry> FilteredCodex { get; private set; } = Array.Empty<AntiquityCodexEntry>();
        public IReadOnlyList<GuildStoreSummary> FilteredGuildStores { get; private set; } = Array.Empty<GuildStoreSummary>();
        public IReadOnlyList<GuildListingEntry> FilteredGuildListings { get; private set; } = Array.Empty<GuildListingEntry>();
        public IReadOnlyList<CatalogItem> FilteredSellQueue { get; private set; } = Array.Empty<CatalogItem>();
        public IReadOnlyList<SeasonTomeEntry> FilteredSeasonTomes { get; private set; } = Array.Empty<SeasonTomeEntry>();
        public IReadOnlyList<SeasonTomeRewardEntry> FilteredFeaturedTomeRewards { get; private set; } = Array.Empty<SeasonTomeRewardEntry>();
        public IReadOnlyList<SeasonTomeRewardEntry> FilteredSeasonTomeRewards { get; private set; } = Array.Empty<SeasonTomeRewardEntry>();
        public IReadOnlyList<CompanionEntry> FilteredCompanions { get; private set; } = Array.Empty<CompanionEntry>();
        public IReadOnlyList<SurveyAndMapEntry> FilteredSurveysAndMaps { get; private set; } = Array.Empty<SurveyAndMapEntry>();
        public IReadOnlyList<ChartSlice> SurveyZoneCounts { get; private set; } = Array.Empty<ChartSlice>();
        public IReadOnlyList<ScribingEntry> FilteredScribingEntries { get; private set; } = Array.Empty<ScribingEntry>();
        public IReadOnlyList<SkillLineEntry> FilteredSkillLines { get; private set; } = Array.Empty<SkillLineEntry>();
        public IReadOnlyList<ArmoryBuildEntry> FilteredArmoryBuilds { get; private set; } = Array.Empty<ArmoryBuildEntry>();
        public IReadOnlyList<ZoneCompletionEntry> FilteredZoneCompletions { get; private set; } = Array.Empty<ZoneCompletionEntry>();
        public IReadOnlyList<CadwellZoneEntry> FilteredCadwellZones { get; private set; } = Array.Empty<CadwellZoneEntry>();
        public IReadOnlyList<TimedActivityEntry> FilteredEndeavors { get; private set; } = Array.Empty<TimedActivityEntry>();
        public IReadOnlyList<GoldenPursuitEntry> FilteredGoldenPursuits { get; private set; } = Array.Empty<GoldenPursuitEntry>();
        public IReadOnlyList<DailyLoginRewardEntry> FilteredDailyLoginRewards { get; private set; } = Array.Empty<DailyLoginRewardEntry>();
        public IReadOnlyList<InfiniteArchiveSummary> FilteredInfiniteArchive { get; private set; } = Array.Empty<InfiniteArchiveSummary>();
        public IReadOnlyList<MailItemEntry> FilteredMailItems { get; private set; } = Array.Empty<MailItemEntry>();
        public IReadOnlyList<GalleryCardItem> ActiveGalleryCards { get; private set; } = Array.Empty<GalleryCardItem>();
        public IReadOnlyList<IReadOnlyList<GalleryCardItem>> ActiveGalleryRows { get; private set; } = Array.Empty<IReadOnlyList<GalleryCardItem>>();

        public async Task InitializeAsync()
        {
            string? sv = EsoPathDiscovery.FindSavedVariablesPath(_globalPrefs.SavedVarsPathOverride);
            string? esoRoot = EsoPathDiscovery.ResolveEsoRootFromSavedVars(sv);
            string ttcDir = EsoPathDiscovery.FindTtcDirectory(esoRoot);

            if (sv != null)
            {
                await LoadDataFromFilesAsync(sv, ttcDir).ConfigureAwait(false);
            }
            else
            {
                await RunOnUiThreadAsync(() =>
                {
                    SavedVarsPath = null;
                    _ttcDirPath = ttcDir;
                    StatusMessage = "Select SavedVariables\\AccountCataloger.lua to begin.";
                }).ConfigureAwait(false);
            }
        }

        public Task SetSavedVariablesPathAndReloadAsync(string newPath)
        {
            if (string.IsNullOrWhiteSpace(newPath) || !File.Exists(newPath))
                return Task.CompletedTask;

            _globalPrefs.SavedVarsPathOverride = Path.GetFullPath(newPath);
            SaveGlobalPrefsBestEffort();
            string? esoRoot = EsoPathDiscovery.ResolveEsoRootFromSavedVars(newPath);
            string ttcDir = EsoPathDiscovery.FindTtcDirectory(esoRoot);
            return LoadDataFromFilesAsync(newPath, ttcDir);
        }

        private AccountMergeResult LoadAndMergeSavedVars(string luaPath)
        {
            var rawEntries = SavedVarsLoader.LoadFile(luaPath);
            var cached = _snapshotStore.LoadAll();
            var mergeResult = AccountMergeService.Merge(rawEntries, cached);
            if (mergeResult.UpdatedSnapshots.Count > 0)
                _snapshotStore.SaveSnapshots(mergeResult.UpdatedSnapshots);
            return mergeResult;
        }

        private void ApplyMergeOutcome(AccountMergeResult mergeResult, string loadedPrefix)
        {
            OnPropertyChanged(nameof(MergeSafetyStatusText));
            if (mergeResult.HasProtections)
            {
                string summary = mergeResult.BuildSummaryNotice();
                ProtectedMergeBannerText = summary;
                IsMergeProtectionBannerVisible = true;
                StatusMessage = $"{loadedPrefix} · {summary}";
            }
            else
            {
                StatusMessage = loadedPrefix;
            }
        }

        public void LoadDataFromFiles(string savedVarsPath, string? ttcDirectory)
        {
            _loadCts?.Cancel();
            SavedVarsPath = savedVarsPath;
            _ttcDirPath = ttcDirectory;
            ReplaceImageService(new UespImageService(null, EsoPathDiscovery.FindSeedImageCacheFiles(savedVarsPath)));

            var mergeResult = LoadAndMergeSavedVars(savedVarsPath);
            var entries = mergeResult.MergedEntries;
            var servers = entries.Select(e => e.Server).ToList();
            _ttcByServer = !string.IsNullOrWhiteSpace(ttcDirectory)
                ? TtcPriceEngine.LoadMultiServerFromDirectory(ttcDirectory, servers)
                : new Dictionary<string, TtcPriceEngine>(StringComparer.OrdinalIgnoreCase);

            _vault = AlmanacVaultBuilder.Build(entries, _ttcByServer);
            ApplyLoadedVault();
            IsBusy = false;
            ApplyMergeOutcome(mergeResult, $"Loaded {_vault.Items.Count:N0} items across {_vault.Characters.Count} characters.");
            EnsureWatcher(savedVarsPath);
        }

        public async Task LoadDataFromFilesAsync(string savedVarsPath, string? ttcDirectory)
        {
            if (_disposed) return;

            var prevLoad = Interlocked.Exchange(ref _loadCts, null);
            prevLoad?.Cancel();
            var cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;
            _loadCts = cts;

            try
            {
                await _loadGate.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    await RunOnUiThreadAsync(() =>
                    {
                        if (_disposed) return;
                        IsBusy = true;
                        StatusMessage = "Parsing ESO SavedVariables & TTC markets...";
                    }).ConfigureAwait(false);

                    var result = await Task.Run(() =>
                    {
                        token.ThrowIfCancellationRequested();
                        var mergeResult = LoadAndMergeSavedVars(savedVarsPath);
                        token.ThrowIfCancellationRequested();
                        var entries = mergeResult.MergedEntries;
                        var servers = entries.Select(e => e.Server).ToList();
                        var ttcMap = !string.IsNullOrWhiteSpace(ttcDirectory)
                            ? TtcPriceEngine.LoadMultiServerFromDirectory(ttcDirectory, servers)
                            : new Dictionary<string, TtcPriceEngine>(StringComparer.OrdinalIgnoreCase);
                        token.ThrowIfCancellationRequested();
                        var vault = AlmanacVaultBuilder.Build(entries, ttcMap);
                        var seedPaths = EsoPathDiscovery.FindSeedImageCacheFiles(savedVarsPath);
                        var imgSvc = new UespImageService(null, seedPaths);
                        return (vault, ttcMap, imgSvc, mergeResult);
                    }, token).ConfigureAwait(false);

                    if (token.IsCancellationRequested || _disposed)
                    {
                        result.imgSvc.Dispose();
                        return;
                    }

                    await RunOnUiThreadAsync(() =>
                    {
                        if (_disposed)
                        {
                            result.imgSvc.Dispose();
                            return;
                        }
                        SavedVarsPath = savedVarsPath;
                        _ttcDirPath = ttcDirectory;
                        _ttcByServer = result.ttcMap;
                        _vault = result.vault;
                        ReplaceImageService(result.imgSvc);
                        ApplyLoadedVault();
                        EnsureWatcher(savedVarsPath);
                        ApplyMergeOutcome(result.mergeResult, $"Loaded {_vault.Items.Count:N0} items across {_vault.Characters.Count} characters.");
                        IsBusy = false;
                    }).ConfigureAwait(false);
                }
                finally
                {
                    try { _loadGate.Release(); } catch (ObjectDisposedException) { }
                }
            }
            catch (OperationCanceledException)
            {
                await RunOnUiThreadAsync(() =>
                {
                    if (!_disposed && ReferenceEquals(_loadCts, cts))
                        IsBusy = false;
                }).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
            }
            catch (Exception ex)
            {
                await RunOnUiThreadAsync(() =>
                {
                    if (_disposed) return;
                    StatusMessage = "Load failed: " + ex.Message;
                    IsBusy = false;
                }).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.CompareExchange(ref _loadCts, null, cts);
                cts.Dispose();
            }
        }

        public async Task ImportAndMergeSavedVarsAsync(string importLuaPath)
        {
            if (_disposed || string.IsNullOrWhiteSpace(importLuaPath) || !File.Exists(importLuaPath))
                return;

            await _loadGate.WaitAsync().ConfigureAwait(false);
            try
            {
                await RunOnUiThreadAsync(() =>
                {
                    if (_disposed) return;
                    IsBusy = true;
                    StatusMessage = "Merging SavedVariables backup with protected account cache...";
                }).ConfigureAwait(false);

                var outcome = await Task.Run(() =>
                {
                    var importMerge = LoadAndMergeSavedVars(importLuaPath);
                    var finalMerge = !string.IsNullOrWhiteSpace(_savedVarsPath) && File.Exists(_savedVarsPath)
                        ? LoadAndMergeSavedVars(_savedVarsPath!)
                        : importMerge;

                    var entries = finalMerge.MergedEntries;
                    var servers = entries.Select(e => e.Server).ToList();
                    var ttcMap = !string.IsNullOrWhiteSpace(_ttcDirPath)
                        ? TtcPriceEngine.LoadMultiServerFromDirectory(_ttcDirPath, servers)
                        : _ttcByServer;
                    var vault = AlmanacVaultBuilder.Build(entries, ttcMap);
                    return (vault, ttcMap, importMerge);
                }).ConfigureAwait(false);

                await RunOnUiThreadAsync(() =>
                {
                    if (_disposed) return;
                    _ttcByServer = outcome.ttcMap;
                    _vault = outcome.vault;
                    ApplyLoadedVault();
                    string fileName = Path.GetFileName(importLuaPath);
                    ApplyMergeOutcome(
                        outcome.importMerge,
                        $"Merged {fileName} ({outcome.importMerge.UpdatedSnapshots.Count} updated, {_vault.Accounts.Count} total accounts).");
                    IsBusy = false;
                }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await RunOnUiThreadAsync(() =>
                {
                    if (_disposed) return;
                    StatusMessage = "Backup merge failed: " + ex.Message;
                    IsBusy = false;
                }).ConfigureAwait(false);
            }
            finally
            {
                try { _loadGate.Release(); } catch (ObjectDisposedException) { }
            }
        }

        public async Task ClearAccountSnapshotCacheAsync()
        {
            if (_disposed) return;
            await _loadGate.WaitAsync().ConfigureAwait(false);
            try
            {
                _snapshotStore.ClearAll();
                await RunOnUiThreadAsync(() =>
                {
                    if (_disposed) return;
                    IsMergeProtectionBannerVisible = false;
                    ProtectedMergeBannerText = string.Empty;
                    OnPropertyChanged(nameof(MergeSafetyStatusText));
                    StatusMessage = "Cleared protected account snapshot cache.";
                }).ConfigureAwait(false);
            }
            finally
            {
                try { _loadGate.Release(); } catch (ObjectDisposedException) { }
            }
        }

        public Task ReloadAsync()
        {
            if (string.IsNullOrWhiteSpace(_savedVarsPath) || !File.Exists(_savedVarsPath))
            {
                StatusMessage = "No SavedVariables file configured.";
                return Task.CompletedTask;
            }
            return LoadDataFromFilesAsync(_savedVarsPath!, _ttcDirPath);
        }

        public async Task SyncTtcPricesAsync()
        {
            if (_disposed) return;

            await _loadGate.WaitAsync().ConfigureAwait(false);
            try
            {
                var snapshotEntries = _vault.SourceEntries;
                var servers = snapshotEntries.Select(e => e.Server)
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (servers.Count == 0)
                    servers.Add("NA Megaserver");

                await RunOnUiThreadAsync(() =>
                {
                    IsBusy = true;
                    StatusMessage = "Downloading Tamriel Trade Centre price tables...";
                }).ConfigureAwait(false);

                string targetDir = EsoPathDiscovery.LocalTtcCacheDirectory;
                bool downloadedNa = false;
                bool downloadedEu = false;

                foreach (string srv in servers)
                {
                    bool isEu = TtcPriceEngine.IsEuServer(srv);
                    if (isEu && downloadedEu) continue;
                    if (!isEu && downloadedNa) continue;
                    await TtcPriceEngine.DownloadRegionAsync(targetDir, srv).ConfigureAwait(false);
                    if (isEu) downloadedEu = true;
                    else downloadedNa = true;
                }

                var rebuilt = await Task.Run(() =>
                {
                    var ttcMap = TtcPriceEngine.LoadMultiServerFromDirectory(targetDir, servers);
                    var rebuiltVault = AlmanacVaultBuilder.Build(snapshotEntries, ttcMap);
                    return (rebuiltVault, ttcMap);
                }).ConfigureAwait(false);

                await RunOnUiThreadAsync(() =>
                {
                    if (_disposed) return;
                    _ttcByServer = rebuilt.ttcMap;
                    _ttcDirPath = targetDir;
                    _vault = rebuilt.rebuiltVault;
                    ApplyLoadedVault();
                    StatusMessage = $"TTC synced: {(_ttcByServer.Values.FirstOrDefault(v => v.IsLoaded)?.IndexedItemCount ?? 0):N0} items indexed.";
                    IsBusy = false;
                }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await RunOnUiThreadAsync(() =>
                {
                    if (_disposed) return;
                    StatusMessage = "TTC sync failed: " + ex.Message;
                    IsBusy = false;
                }).ConfigureAwait(false);
            }
            finally
            {
                try { _loadGate.Release(); } catch (ObjectDisposedException) { }
            }
        }

        public void ExportAllCsvs(string? directoryOverride = null)
        {
            if (!HasData) return;
            try
            {
                string dir = string.IsNullOrWhiteSpace(directoryOverride)
                    ? EsoPathDiscovery.DefaultExportDirectory(_savedVarsPath)
                    : directoryOverride!;
                var files = CatalogExporter.ExportAllCsvs(_vault, dir);
                StatusMessage = $"Exported {files.Count} full CSVs to {dir}";
            }
            catch (Exception ex)
            {
                StatusMessage = "Export failed: " + ex.Message;
            }
        }

        public void ExportFullJson(string? filePathOverride = null)
        {
            if (!HasData) return;
            try
            {
                string path = string.IsNullOrWhiteSpace(filePathOverride)
                    ? Path.Combine(EsoPathDiscovery.DefaultExportDirectory(_savedVarsPath), "eso_account_catalog.json")
                    : filePathOverride!;
                CatalogExporter.ExportFullJson(_vault, path);
                StatusMessage = $"Exported full JSON catalog to {path}";
            }
            catch (Exception ex)
            {
                StatusMessage = "Export failed: " + ex.Message;
            }
        }

        public void ExportCurrentTabCsv(string? filePathOverride = null)
        {
            if (!HasData) return;
            try
            {
                string sectionKey = _selectedNavKey == "Antiquities" && string.Equals(_antiquitiesSubMode, "Codex", StringComparison.OrdinalIgnoreCase)
                    ? "AntiquityCodex"
                    : _selectedNavKey == "Furnishings" && string.Equals(_furnishingsSubMode, "Placed", StringComparison.OrdinalIgnoreCase)
                        ? "PlacedFurnishings"
                        : _selectedNavKey == "GuildStores"
                            ? (string.Equals(_guildStoresSubMode, "SellQueue", StringComparison.OrdinalIgnoreCase) ? "SellQueue" : "GuildListings")
                            : _selectedNavKey == "Activities"
                                ? (_activitiesSubMode == "GoldenPursuits" ? "GoldenPursuits"
                                    : _activitiesSubMode == "DailyLogin" ? "DailyLogin"
                                    : _activitiesSubMode == "Mailbox" ? "Mailbox"
                                    : "Activities")
                                : _selectedNavKey == "Scribing"
                                    ? (_scribingSubMode == "SkillLines" ? "SkillLines"
                                        : _scribingSubMode == "Armory" ? "ArmoryBuilds"
                                        : "Scribing")
                                    : _selectedNavKey == "ZoneGuide" && string.Equals(_zoneGuideSubMode, "Cadwell", StringComparison.OrdinalIgnoreCase)
                                        ? "Cadwell"
                                        : _selectedNavKey;
                string dir = EsoPathDiscovery.DefaultExportDirectory(_savedVarsPath);
                string path = string.IsNullOrWhiteSpace(filePathOverride)
                    ? Path.Combine(dir, $"eso_tab_{sectionKey.ToLowerInvariant()}.csv")
                    : filePathOverride!;

                CatalogExporter.ExportSectionCsv(_vault, sectionKey, path, _selectedScope);
                StatusMessage = $"Exported unfiltered {sectionKey} CSV to {path}";
            }
            catch (Exception ex)
            {
                StatusMessage = "Export failed: " + ex.Message;
            }
        }

        public void HideObject(object? obj)
        {
            if (obj == null) return;

            string? uid = null;
            string? name = null;
            string location = string.Empty;

            if (obj is GalleryCardItem card)
                obj = card.SourceObject;

            if (obj is CatalogItem item)
            {
                uid = item.UniqueId;
                name = item.Name;
                location = item.Location;
            }
            else if (obj is CollectibleEntry ce)
            {
                uid = ce.UniqueId;
                name = ce.Name;
                location = ce.CategoryTypeName;
            }
            else if (obj is AntiquityLeadEntry al)
            {
                uid = al.UniqueId;
                name = al.Name;
                location = al.Zone;
            }
            else if (obj is GuildListingEntry gl)
            {
                uid = gl.UniqueId;
                name = gl.Name;
                location = gl.GuildName;
            }

            if (string.IsNullOrEmpty(uid)) return;
            if (_hiddenIds.Add(uid!))
            {
                _undoHideStack.Push(uid!);
                SyncHiddenIdsToPrefs();
                UndoBannerText = string.IsNullOrEmpty(location) ? $"Hidden \"{name}\"" : $"Hidden \"{name}\" ({location})";
                IsUndoToastVisible = true;
                UndoLastHideCommand.RaiseCanExecuteChanged();
                RebuildFilteredViews();
            }
        }

        public void UnhideItem(string uniqueId)
        {
            if (_hiddenIds.Remove(uniqueId))
            {
                SyncHiddenIdsToPrefs();
                RebuildFilteredViews();
            }
        }

        public void UndoLastHide()
        {
            if (_undoHideStack.Count == 0) return;
            string lastId = _undoHideStack.Pop();
            _hiddenIds.Remove(lastId);
            SyncHiddenIdsToPrefs();
            if (_undoHideStack.Count == 0)
                IsUndoToastVisible = false;
            UndoLastHideCommand.RaiseCanExecuteChanged();
            RebuildFilteredViews();
        }

        public void UnhideAll()
        {
            _hiddenIds.Clear();
            _undoHideStack.Clear();
            IsUndoToastVisible = false;
            SyncHiddenIdsToPrefs();
            UndoLastHideCommand.RaiseCanExecuteChanged();
            RebuildFilteredViews();
        }

        public async void OpenPreviewForObject(object? item)
        {
            if (item == null)
            {
                ClosePreview();
                return;
            }

            var prevCts = Interlocked.Exchange(ref _previewCts, null);
            prevCts?.Cancel();
            var previewCts = new CancellationTokenSource();
            CancellationToken token = previewCts.Token;
            _previewCts = previewCts;

            try
            {
                string lookupName;
                string? uniqueId = null;
                ImageLookupKind lookupKind = ImageLookupKind.Default;
                PreviewCard.ChapterChecklist = Array.Empty<MotifChapterStatus>();
                PreviewCard.SetBonuses = Array.Empty<SetBonusEntry>();
                PreviewCard.ShowMissingSetBonusesHint = false;

                if (item is CatalogItem ci)
                {
                    lookupName = ci.Name;
                    uniqueId = ci.UniqueId;
                    PreviewCard.Title = ci.Name;
                    PreviewCard.Subtitle = $"{ci.QualityName} · {ci.Category}";
                    PreviewCard.AccentColor = ci.QualityColor;
                    PreviewCard.MetaLine = ci.IsPlaced
                        ? $"{ci.Location} · {ci.Count:N0}× placed · {ci.BoundLabel}"
                        : $"{ci.Location} · Stack ×{ci.Count} · {ci.BoundLabel}";
                    PreviewCard.DetailLine = ci.TtcUnitPrice > 0
                        ? $"TTC: {ci.TtcUnitPrice:N0} g / ea ({ci.TtcTotalPrice:N0} g total) · Trend: {ci.TtcTrendLabel} · {ci.TtcListingsCount:N0} listings"
                        : "No TTC market data";
                    PreviewCard.StatsBadgesText = ci.WritVouchers > 0
                        ? $"Master Writ · {ci.WritVouchers} Vouchers"
                        : (ci.IsPlaced ? "Placed Furnishing" : ci.LocationGroup);
                }
                else if (item is CollectibleEntry ce)
                {
                    lookupName = ce.Name;
                    uniqueId = ce.UniqueId;
                    if (ce.CategoryType == 28 ||
                        ce.CategoryTypeName.IndexOf("Outfit Style", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        ce.Category.IndexOf("Outfit Style", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        lookupKind = ImageLookupKind.Style;
                    }
                    PreviewCard.Title = ce.Name;
                    PreviewCard.Subtitle = $"{ce.Tier} · {ce.Category}".Trim(' ', '·');
                    PreviewCard.AccentColor = ce.Tier == "Radiant Apex" || ce.Tier == "Notable" ? "#EECC33" : "#C89B3C";
                    PreviewCard.MetaLine = !string.IsNullOrEmpty(ce.Zone) ? $"Zone: {ce.Zone}" : ce.CategoryTypeName;
                    if (ce.Bucket == CollectibleBucket.House && ce.HasPlacementData)
                    {
                        PreviewCard.DetailLine = string.IsNullOrEmpty(ce.LimitBreakdownText)
                            ? $"Furnishings: {ce.PlacementBudgetText}"
                            : $"Furnishings: {ce.PlacementBudgetText}\n{ce.LimitBreakdownText}";
                    }
                    else
                    {
                        PreviewCard.DetailLine = !string.IsNullOrEmpty(ce.Hint) ? ce.Hint : ce.Nickname;
                    }
                    PreviewCard.StatsBadgesText = ce.IsPrimary ? "★ Primary Residence" : (ce.IsFavorite ? "★ Favorite" : ce.Account);
                }
                else if (item is AntiquityLeadEntry al)
                {
                    lookupName = al.Name;
                    uniqueId = al.UniqueId;
                    PreviewCard.Title = al.Name;
                    PreviewCard.Subtitle = $"{al.Difficulty} Antiquity Lead · {al.Zone}";
                    PreviewCard.AccentColor = al.DifficultyRank >= 4 ? "#EECC33" : "#A02EF7";
                    PreviewCard.MetaLine = $"Expires in: {al.TimeRemainingText} ({al.Urgency})";
                    PreviewCard.DetailLine = $"Recovered: {al.NumRecovered}×";
                    PreviewCard.StatsBadgesText = $"{al.Difficulty} · {al.Account}";
                }
                else if (item is AntiquityCodexEntry acx)
                {
                    lookupName = acx.Name;
                    PreviewCard.Title = acx.Name;
                    PreviewCard.Subtitle = string.IsNullOrEmpty(acx.SetName)
                        ? $"{acx.Difficulty} Antiquity · {acx.Zone}"
                        : $"{acx.Difficulty} · Set: {acx.SetName} · {acx.Zone}";
                    PreviewCard.AccentColor = acx.AccentColor;
                    PreviewCard.MetaLine = $"Codex Lore: {acx.LoreProgressText} · Recovered: {acx.NumRecovered}×";
                    PreviewCard.DetailLine = acx.HasActiveLead ? "Currently has active unexcavated Lead" : (acx.IsMastered ? "Codex Mastered" : "In progress");
                    PreviewCard.StatsBadgesText = $"{acx.Zone} · {acx.Account}";
                }
                else if (item is MotifEntry me)
                {
                    me.RefreshChapterChecklist();
                    lookupName = me.Name;
                    lookupKind = ImageLookupKind.Style;
                    PreviewCard.Title = me.Name;
                    PreviewCard.Subtitle = me.IsComplete
                        ? "Crafting Style · Mastered (14/14)"
                        : $"Crafting Style · {me.ProgressDisplay} Chapters ({me.CompletionPercent:0}%)";
                    PreviewCard.AccentColor = me.AccentColor;
                    PreviewCard.MetaLine = string.IsNullOrEmpty(me.KnownByDisplay) ? me.Account : $"Known by: {me.KnownByDisplay}";
                    PreviewCard.DetailLine = me.MissingChaptersDisplay;
                    PreviewCard.StatsBadgesText = $"{me.Account} · {me.ProgressDisplay}";
                    PreviewCard.ChapterChecklist = me.ChapterChecklist;
                }
                else if (item is RecipeEntry re)
                {
                    lookupName = re.Name;
                    lookupKind = ImageLookupKind.Recipe;
                    PreviewCard.Title = re.Name;
                    PreviewCard.Subtitle = $"{re.TypeLabel} · {re.Category}".Trim(' ', '·');
                    PreviewCard.AccentColor = re.IsFurnishingPlan ? "#A02EF7" : "#3FB950";
                    PreviewCard.MetaLine = string.IsNullOrEmpty(re.Station) ? re.TypeLabel : $"Station: {re.Station}";
                    PreviewCard.DetailLine = string.IsNullOrEmpty(re.KnownByDisplay) ? "Known recipe" : $"Known by: {re.KnownByDisplay}";
                    PreviewCard.StatsBadgesText = re.TtcUnitPrice > 0 ? $"TTC: {re.TtcPriceLabel}" : re.Account;
                }
                else if (item is GuildListingEntry gl)
                {
                    lookupName = gl.Name;
                    uniqueId = gl.UniqueId;
                    PreviewCard.Title = gl.Name;
                    PreviewCard.Subtitle = $"{gl.QualityName} · {gl.Category} · {gl.PriceStatus}";
                    PreviewCard.AccentColor = gl.QualityColor;
                    string kioskPart = string.IsNullOrWhiteSpace(gl.KioskName) ? "" : $" ({gl.KioskName})";
                    PreviewCard.MetaLine = $"{gl.GuildName}{kioskPart} · Stack ×{gl.StackCount} · Expires: {gl.TimeRemainingText}";
                    PreviewCard.DetailLine = gl.HasTtcRef
                        ? $"Listed: {gl.UnitPriceDisplay}/ea ({gl.TotalPriceDisplay}) · Est Net: {gl.EstimatedNetDisplay} · TTC Ref: {gl.TtcRefDisplay} ({gl.PriceDeltaDisplay})"
                        : $"Listed: {gl.UnitPriceDisplay}/ea ({gl.TotalPriceDisplay}) · Est Net: {gl.EstimatedNetDisplay} · No TTC market data";
                    PreviewCard.StatsBadgesText = $"{gl.GuildName} · {gl.PriceStatus}";
                }
                else if (item is SetCollectionEntry sc)
                {
                    lookupName = sc.Name;
                    PreviewCard.Title = sc.Name;
                    PreviewCard.Subtitle = string.IsNullOrWhiteSpace(sc.Category)
                        ? "Gear Set Collection"
                        : $"Gear Set · {sc.Category}";
                    PreviewCard.AccentColor = sc.IsComplete ? "#3FB950" : "#C89B3C";
                    PreviewCard.MetaLine = $"Stickerbook: {sc.ProgressText} pieces ({sc.CompletionPercent:0.0}%) · Reconstruct: {sc.ReconstructCostDisplay}";
                    PreviewCard.DetailLine = sc.IsComplete
                        ? "Set collection complete — minimum reconstruct cost (25 transmute crystals)."
                        : $"Collect {Math.Max(0, sc.TotalPieces - sc.UnlockedPieces)} more piece(s) to reduce reconstruct cost toward 25 tc.";
                    PreviewCard.StatsBadgesText = sc.IsComplete ? "✓ Complete Set" : sc.ProgressText;
                    PreviewCard.SetBonuses = sc.Bonuses;
                    PreviewCard.ShowMissingSetBonusesHint = !sc.HasBonuses;
                }
                else if (item is SeasonTomeRewardEntry tr)
                {
                    lookupName = tr.Name;
                    PreviewCard.Title = tr.Name;
                    PreviewCard.Subtitle = $"{tr.QualityName} · {tr.RewardType} · {tr.TrackDisplay} Track";
                    PreviewCard.AccentColor = tr.QualityColor;
                    PreviewCard.MetaLine = $"{tr.TomeName} · {tr.TierDisplay} · Qty: {tr.QuantityDisplay}";
                    PreviewCard.DetailLine = $"Tier Unlock: {tr.TierCostDisplay} · Claim Cost: {tr.RewardCostDisplay} · Status: {tr.StatusDisplay}" +
                                             (tr.IsRepeatable ? " · Repeatable" : "");
                    PreviewCard.StatsBadgesText = tr.IsFeatured ? $"★ Featured · {tr.TierDisplay}" : $"{tr.TierDisplay} · {tr.TrackDisplay}";
                }
                else if (item is CompanionEntry comp)
                {
                    lookupName = comp.Name;
                    uniqueId = comp.UniqueId;
                    PreviewCard.Title = comp.Name;
                    PreviewCard.Subtitle = comp.Level > 0 ? $"Companion · Lv {comp.Level}" : "Companion (Unlocked)";
                    PreviewCard.AccentColor = comp.AccentColor;
                    PreviewCard.MetaLine = $"Rapport: {comp.RapportDisplay}" + (string.IsNullOrEmpty(comp.Character) ? "" : $" · Best on: {comp.Character}");
                    PreviewCard.DetailLine = string.IsNullOrEmpty(comp.Nickname) ? "Summon a companion in ESO and /reloadui to record per-character level and rapport." : $"Nickname: {comp.Nickname}";
                    PreviewCard.StatsBadgesText = comp.IsActive ? "★ Active Companion" : comp.LevelDisplay;
                }
                else if (item is SurveyAndMapEntry sm)
                {
                    lookupName = sm.Name;
                    uniqueId = sm.UniqueId;
                    PreviewCard.Title = sm.Name;
                    PreviewCard.Subtitle = $"{sm.Kind} · {sm.Zone}";
                    PreviewCard.AccentColor = sm.IsSurvey ? "#3FB950" : "#C89B3C";
                    PreviewCard.MetaLine = $"{sm.Location} · Stack ×{sm.Count:N0}";
                    PreviewCard.DetailLine = sm.TtcUnitPrice > 0 ? $"TTC: {sm.TtcUnitPrice:N0} g/ea ({sm.TtcTotalLabel} total)" : "Bound survey/map";
                    PreviewCard.StatsBadgesText = sm.Zone;
                }
                else if (item is ScribingEntry scr)
                {
                    lookupName = scr.Name;
                    PreviewCard.Title = scr.Name;
                    PreviewCard.Subtitle = $"Scribing · {scr.EntryType}";
                    PreviewCard.AccentColor = scr.StatusColor;
                    PreviewCard.MetaLine = $"{scr.SlotOrSkillLine} · {scr.StatusDisplay}";
                    PreviewCard.DetailLine = !string.IsNullOrEmpty(scr.Description) ? scr.Description : scr.AcquireHint;
                    PreviewCard.StatsBadgesText = scr.StatusDisplay;
                }
                else
                {
                    return;
                }

                var sequence = GetActiveLightboxSequence();
                int idx = sequence.IndexOf(item);
                if (idx < 0 && !string.IsNullOrEmpty(uniqueId))
                {
                    idx = sequence.FindIndex(x =>
                        ReferenceEquals(x, item) ||
                        (x is CatalogItem xci && xci.UniqueId == uniqueId) ||
                        (x is CollectibleEntry xce && xce.UniqueId == uniqueId) ||
                        (x is AntiquityLeadEntry xal && xal.UniqueId == uniqueId) ||
                        (x is AntiquityCodexEntry xac && x.Equals(item)));
                }
                PreviewCard.CurrentIndex = idx >= 0 ? idx : 0;
                PreviewCard.TotalCount = sequence.Count > 0 ? sequence.Count : 1;
                PreviewCard.CurrentObject = item;
                PreviewCard.CanHideCurrent = !string.IsNullOrEmpty(uniqueId);
                PreviewCard.IsCurrentHidden = !string.IsNullOrEmpty(uniqueId) && _hiddenIds.Contains(uniqueId!);
                PreviewCard.WikiUrl = UespImageService.BuildUespWikiUrl(lookupName, lookupKind);

                PreviewCard.ImagePath = _imageService.TryGetCachedImagePath(lookupName, lookupKind);
                PreviewCard.HighResImagePath = _imageService.TryGetHighResCachedImagePath(lookupName, lookupKind);
                PreviewCard.IsOpen = true;
                NextPreviewCommand.RaiseCanExecuteChanged();
                PreviousPreviewCommand.RaiseCanExecuteChanged();
                ToggleHideCurrentPreviewCommand.RaiseCanExecuteChanged();
                OpenUespPageCommand.RaiseCanExecuteChanged();

                if (PreviewCard.HighResImagePath == null)
                {
                    string? hd = await _imageService.ResolveHighResAsync(lookupName, token, lookupKind).ConfigureAwait(false);
                    if (hd != null && !token.IsCancellationRequested && !_disposed)
                    {
                        await RunOnUiThreadAsync(() =>
                        {
                            if (!token.IsCancellationRequested && !_disposed && PreviewCard.IsOpen && PreviewCard.Title == lookupName)
                                PreviewCard.HighResImagePath = hd;
                        }).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                Interlocked.CompareExchange(ref _previewCts, null, previewCts);
                previewCts.Dispose();
            }
        }

        public void ClosePreview()
        {
            var prev = Interlocked.Exchange(ref _previewCts, null);
            prev?.Cancel();
            PreviewCard.IsOpen = false;
            PreviewCard.ChapterChecklist = Array.Empty<MotifChapterStatus>();
            PreviewCard.SetBonuses = Array.Empty<SetBonusEntry>();
            PreviewCard.ShowMissingSetBonusesHint = false;
            PreviewCard.WikiUrl = string.Empty;
            NextPreviewCommand.RaiseCanExecuteChanged();
            PreviousPreviewCommand.RaiseCanExecuteChanged();
            ToggleHideCurrentPreviewCommand.RaiseCanExecuteChanged();
            OpenUespPageCommand.RaiseCanExecuteChanged();
        }

        private void OpenPreviewWikiUrl()
        {
            string url = PreviewCard.WikiUrl;
            if (string.IsNullOrWhiteSpace(url))
                return;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                !string.Equals(uri.Host, "en.uesp.net", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch
            {
            }
        }

        private List<object> GetActiveLightboxSequence()
        {
            if (_isGalleryMode && ActiveGalleryCards.Count > 0)
                return ActiveGalleryCards.Where(c => c.SourceObject != null).Select(c => c.SourceObject!).ToList();

            return _selectedNavKey switch
            {
                "Houses" => FilteredHouses.Cast<object>().ToList(),
                "Mounts" => FilteredMounts.Cast<object>().ToList(),
                "Pets" => FilteredPets.Cast<object>().ToList(),
                "Collectibles" => FilteredCollectibles.Cast<object>().ToList(),
                "Companions" => FilteredCompanions.Cast<object>().ToList(),
                "SurveysAndMaps" => FilteredSurveysAndMaps.Cast<object>().ToList(),
                "Scribing" => FilteredScribingEntries.Cast<object>().ToList(),
                "Sets" => FilteredSets.Cast<object>().ToList(),
                "SeasonTomes" => FilteredSeasonTomeRewards.Cast<object>().ToList(),
                "Motifs" => _motifsSubMode == "OutfitStyles"
                    ? FilteredOutfitStyles.Cast<object>().ToList()
                    : FilteredMotifs.Cast<object>().ToList(),
                "Recipes" => FilteredRecipes.Cast<object>().ToList(),
                "Antiquities" => _antiquitiesSubMode == "Codex"
                    ? FilteredCodex.Cast<object>().ToList()
                    : FilteredAntiquities.Cast<object>().ToList(),
                "Inventory" => FilteredInventory.Cast<object>().ToList(),
                "CraftBag" => FilteredCraftBag.Cast<object>().ToList(),
                "GuildBanks" => FilteredGuildBanks.Cast<object>().ToList(),
                "GuildStores" => _guildStoresSubMode == "SellQueue"
                    ? FilteredSellQueue.Cast<object>().ToList()
                    : FilteredGuildListings.Cast<object>().ToList(),
                "Furnishings" => FilteredFurnishings.Cast<object>().ToList(),
                _ => new List<object>(),
            };
        }

        private void CyclePreview(int delta)
        {
            var seq = GetActiveLightboxSequence();
            if (seq.Count <= 1) return;
            int nextIdx = ((PreviewCard.CurrentIndex + delta) % seq.Count + seq.Count) % seq.Count;
            OpenPreviewForObject(seq[nextIdx]);
        }

        private void ToggleHideCurrentPreview()
        {
            object? obj = PreviewCard.CurrentObject;
            if (obj == null) return;
            string? uid = obj is CatalogItem ci ? ci.UniqueId
                        : obj is CollectibleEntry ce ? ce.UniqueId
                        : obj is AntiquityLeadEntry al ? al.UniqueId
                        : null;
            if (string.IsNullOrEmpty(uid)) return;

            if (_hiddenIds.Contains(uid!))
            {
                UnhideItem(uid!);
                PreviewCard.IsCurrentHidden = false;
            }
            else
            {
                HideObject(obj);
                PreviewCard.IsCurrentHidden = true;
                if (_includeHidden)
                    return;

                var nextSeq = GetActiveLightboxSequence();
                if (nextSeq.Count > 0)
                {
                    int targetIdx = Math.Min(PreviewCard.CurrentIndex, nextSeq.Count - 1);
                    OpenPreviewForObject(nextSeq[Math.Max(0, targetIdx)]);
                }
                else
                {
                    ClosePreview();
                }
            }
        }

        private void ApplyLoadedVault()
        {
            HasData = _vault.Accounts.Count > 0 || _vault.Characters.Count > 0 || _vault.Items.Count > 0;

            var scopes = new List<string> { "All Accounts" };
            foreach (var acc in _vault.Accounts)
            {
                if (!scopes.Contains(acc.DisplayName))
                    scopes.Add(acc.DisplayName);
            }
            AccountScopes = scopes;
            if (!scopes.Contains(_selectedScope))
            {
                _selectedScope = "All Accounts";
                _scopedPrefs = LoadScopePreferences(_selectedScope);
                ApplyScopedPreferencesState();
                OnPropertyChanged(nameof(SelectedScope));
            }

            OnPropertyChanged(nameof(AccountScopes));
            OnPropertyChanged(nameof(SelectedScope));
            OnPropertyChanged(nameof(IncludeGuildBanks));
            OnPropertyChanged(nameof(IncludeHidden));
            OnPropertyChanged(nameof(ValuationCardHeader));
            OnPropertyChanged(nameof(TtcStatusText));
            OnPropertyChanged(nameof(LastScanText));

            RebuildLocationFilterOptions();
            RebuildCollectibleFilterOptions();
            RebuildFilteredViews();
        }

        private void RebuildCollectibleFilterOptions()
        {
            var types = new List<string> { "All Types" };
            foreach (string t in _vault.Collectibles
                .Where(c => ScopeMatches(c.Server, c.Account))
                .Select(c => c.CategoryTypeName)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t, StringComparer.OrdinalIgnoreCase))
            {
                types.Add(t);
            }

            CollectibleTypeFilterOptions = types;
            if (!types.Contains(_collectibleTypeFilter))
                _collectibleTypeFilter = "All Types";

            OnPropertyChanged(nameof(CollectibleTypeFilterOptions));
            OnPropertyChanged(nameof(CollectibleTypeFilter));
            RebuildCollectibleCategoryOptionsOnly();
        }

        private void RebuildCollectibleCategoryOptionsOnly()
        {
            var cats = new List<string> { "All Categories" };
            foreach (string cat in _vault.Collectibles
                .Where(c => ScopeMatches(c.Server, c.Account) &&
                            (_collectibleTypeFilter == "All Types" || string.Equals(c.CategoryTypeName, _collectibleTypeFilter, StringComparison.OrdinalIgnoreCase)))
                .Select(c => c.Category)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
            {
                cats.Add(cat);
            }

            CollectibleCategoryFilterOptions = cats;
            if (!cats.Contains(_collectibleCategoryFilter))
                _collectibleCategoryFilter = "All Categories";

            OnPropertyChanged(nameof(CollectibleCategoryFilterOptions));
            OnPropertyChanged(nameof(CollectibleCategoryFilter));
        }

        private void RebuildLocationFilterOptions()
        {
            var locs = new List<string> { "All Locations" };
            var source = _selectedNavKey == "CraftBag" ? _vault.Items.Where(i => i.IsCraftBag)
                       : _selectedNavKey == "GuildBanks" ? _vault.Items.Where(i => i.IsGuildBank)
                       : _selectedNavKey == "Furnishings" ? GetActiveFurnishingsSource()
                       : _vault.Items;

            foreach (string loc in source.Where(i => ScopeMatches(i.Server, i.Account))
                                         .Select(i => i.Location)
                                         .Where(l => !string.IsNullOrEmpty(l))
                                         .Distinct(StringComparer.OrdinalIgnoreCase)
                                         .OrderBy(l => l, StringComparer.OrdinalIgnoreCase))
            {
                locs.Add(loc);
            }

            LocationFilterOptions = locs;
            if (!locs.Contains(_locationFilter))
                _locationFilter = "All Locations";

            OnPropertyChanged(nameof(LocationFilterOptions));
            OnPropertyChanged(nameof(LocationFilter));
        }

        private void ScheduleSearchFilter()
        {
            if (_searchDebounceMs <= 0)
            {
                RebuildFilteredViews();
                return;
            }

            var prevSearch = Interlocked.Exchange(ref _searchCts, null);
            prevSearch?.Cancel();
            var cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;
            _searchCts = cts;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(_searchDebounceMs, token).ConfigureAwait(false);
                    if (!token.IsCancellationRequested && !_disposed)
                    {
                        await RunOnUiThreadAsync(() =>
                        {
                            if (!token.IsCancellationRequested && !_disposed)
                                RebuildFilteredViews();
                        }).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                }
                finally
                {
                    Interlocked.CompareExchange(ref _searchCts, null, cts);
                    cts.Dispose();
                }
            }, token);
        }

        private void RebuildFilteredViews()
        {
            SummaryMetrics = _vault.ComputeMetrics(_includeGuildBanks, _includeHidden ? null : _hiddenIds, _selectedScope);
            OnPropertyChanged(nameof(SummaryMetrics));
            OnPropertyChanged(nameof(TotalGoldDisplay));
            OnPropertyChanged(nameof(TotalTtcValueDisplay));
            OnPropertyChanged(nameof(GuildBankValueDisplay));
            OnPropertyChanged(nameof(TransmuteDisplay));
            OnPropertyChanged(nameof(WritVoucherDisplay));
            OnPropertyChanged(nameof(AchievementPointsDisplay));
            OnPropertyChanged(nameof(PlaytimeTotalDisplay));
            OnPropertyChanged(nameof(SetCompletionDisplay));
            OnPropertyChanged(nameof(SetCompletionPercent));
            OnPropertyChanged(nameof(LorebooksDisplay));
            OnPropertyChanged(nameof(LorebooksCompletionPercent));
            OnPropertyChanged(nameof(CodexMasteryDisplay));
            OnPropertyChanged(nameof(CodexCompletionPercent));
            OnPropertyChanged(nameof(TributeStandingDisplay));
            OnPropertyChanged(nameof(AchievementCompletionPercent));

            BuildCharts(SummaryMetrics);

            string q = (_searchText ?? string.Empty).Trim().ToLowerInvariant();
            bool hasQ = q.Length > 0;

            FilteredAccounts = _vault.Accounts.Where(a => ScopeMatches(a.Server, a.Account)).ToList();

            FilteredCharacters = _vault.Characters
                .Where(c => ScopeMatches(c.Server, c.Account) &&
                            (!hasQ || c.Name.ToLowerInvariant().Contains(q) || c.ClassName.ToLowerInvariant().Contains(q) || c.Race.ToLowerInvariant().Contains(q)))
                .OrderByDescending(c => c.Level)
                .ThenByDescending(c => c.Gold)
                .ToList();

            if (_selectedCharacter == null || !FilteredCharacters.Contains(_selectedCharacter))
                SelectedCharacter = FilteredCharacters.FirstOrDefault();

            var hiddenInv = new List<CatalogItem>();
            var hiddenEntries = new List<HiddenVaultEntry>();
            foreach (var i in _vault.Items)
            {
                if (ScopeMatches(i.Server, i.Account) && _hiddenIds.Contains(i.UniqueId))
                {
                    hiddenInv.Add(i);
                    hiddenEntries.Add(new HiddenVaultEntry { UniqueId = i.UniqueId, Name = i.Name, Location = i.Location, AccentColor = i.QualityColor });
                }
            }
            foreach (var c in _vault.Houses.Concat(_vault.Mounts).Concat(_vault.Pets).Concat(_vault.Collectibles))
            {
                if (ScopeMatches(c.Server, c.Account) && _hiddenIds.Contains(c.UniqueId))
                    hiddenEntries.Add(new HiddenVaultEntry { UniqueId = c.UniqueId, Name = c.Name, Location = c.CategoryTypeName, AccentColor = "#C89B3C" });
            }
            foreach (var a in _vault.Antiquities)
            {
                if (ScopeMatches(a.Server, a.Account) && _hiddenIds.Contains(a.UniqueId))
                    hiddenEntries.Add(new HiddenVaultEntry { UniqueId = a.UniqueId, Name = a.Name, Location = a.Zone, AccentColor = "#A02EF7" });
            }
            foreach (var g in _vault.GuildListings)
            {
                if (ScopeMatches(g.Server, g.Account) && _hiddenIds.Contains(g.UniqueId))
                    hiddenEntries.Add(new HiddenVaultEntry { UniqueId = g.UniqueId, Name = g.Name, Location = g.GuildName, AccentColor = g.QualityColor });
            }

            HiddenInventory = hiddenInv.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            HiddenEntries = hiddenEntries.OrderBy(h => h.Name, StringComparer.OrdinalIgnoreCase).ToList();

            bool MatchItemFilters(CatalogItem i, bool respectGuildToggle)
            {
                if (!ScopeMatches(i.Server, i.Account)) return false;
                if (respectGuildToggle && i.IsGuildBank && !_includeGuildBanks) return false;
                if (!_includeHidden && _hiddenIds.Contains(i.UniqueId)) return false;
                if (_qualityFilter != "All Qualities" && !string.Equals(i.QualityName, _qualityFilter, StringComparison.OrdinalIgnoreCase)) return false;
                if (_boundFilter == "Bound" && !i.IsBound) return false;
                if (_boundFilter == "Unbound" && i.IsBound) return false;
                if (_locationFilter != "All Locations" && !string.Equals(i.Location, _locationFilter, StringComparison.OrdinalIgnoreCase)) return false;
                if (_activeQuickPill == "Valuable" && i.TtcTotalPrice < 1000) return false;
                if (_activeQuickPill == "Master Writs" && i.WritVouchers <= 0) return false;
                if (hasQ && !i.SearchText.Contains(q)) return false;
                return true;
            }

            FilteredInventory = _vault.Items.Where(i => MatchItemFilters(i, respectGuildToggle: true))
                .OrderByDescending(i => i.TtcTotalPrice).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            FilteredCraftBag = _vault.Items.Where(i => i.IsCraftBag && MatchItemFilters(i, respectGuildToggle: false))
                .OrderByDescending(i => i.TtcTotalPrice).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            FilteredGuildBanks = _vault.Items.Where(i => i.IsGuildBank && MatchItemFilters(i, respectGuildToggle: false))
                .OrderByDescending(i => i.TtcTotalPrice).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            FilteredFurnishings = GetActiveFurnishingsSource().Where(i => MatchItemFilters(i, respectGuildToggle: true))
                .OrderByDescending(i => i.TtcTotalPrice).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();

            FilteredRecipes = _vault.Recipes
                .Where(r => ScopeMatches(r.Server, r.Account) &&
                            (_recipeTypeFilter == "All" ||
                             (_recipeTypeFilter == "Furnishing" && r.IsFurnishingPlan) ||
                             (_recipeTypeFilter == "Provisioning" && !r.IsFurnishingPlan)) &&
                            (!hasQ || r.Name.ToLowerInvariant().Contains(q) || r.Category.ToLowerInvariant().Contains(q) || r.KnownByDisplay.ToLowerInvariant().Contains(q)))
                .ToList();

            FilteredMotifs = _vault.Motifs
                .Where(m => ScopeMatches(m.Server, m.Account) &&
                            (_motifStatusFilter == "All" ||
                             (_motifStatusFilter == "Complete" && m.IsComplete) ||
                             (_motifStatusFilter == "Partial" && !m.IsComplete && m.KnownCount > 0)) &&
                            (!hasQ || m.Name.ToLowerInvariant().Contains(q) || m.KnownByDisplay.ToLowerInvariant().Contains(q)))
                .OrderByDescending(m => m.KnownCount)
                .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            FilteredTraits = _vault.Traits
                .Where(t => ScopeMatches(t.Server, t.Account) &&
                            (!hasQ || t.Character.ToLowerInvariant().Contains(q) || t.ItemLine.ToLowerInvariant().Contains(q) || t.Trait.ToLowerInvariant().Contains(q)))
                .OrderBy(t => t.CompletesAt)
                .ToList();

            bool MatchCollectible(CollectibleEntry c) =>
                ScopeMatches(c.Server, c.Account) &&
                (_includeHidden || !_hiddenIds.Contains(c.UniqueId)) &&
                (!hasQ || c.Name.ToLowerInvariant().Contains(q) || c.Category.ToLowerInvariant().Contains(q) || c.Zone.ToLowerInvariant().Contains(q) || c.Tier.ToLowerInvariant().Contains(q));

            FilteredHouses = _vault.Houses.Where(MatchCollectible)
                .OrderByDescending(h => h.IsPrimary).ThenByDescending(h => h.PriorityRank).ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase).ToList();
            FilteredMounts = _vault.Mounts.Where(MatchCollectible)
                .OrderByDescending(m => m.PriorityRank).ThenByDescending(m => m.IsFavorite).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
            FilteredPets = _vault.Pets.Where(MatchCollectible)
                .OrderByDescending(p => p.PriorityRank).ThenByDescending(p => p.IsFavorite).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
            IEnumerable<CollectibleEntry> cols = _vault.Collectibles
                .Where(c => MatchCollectible(c) &&
                            (_collectibleTypeFilter == "All Types" || string.Equals(c.CategoryTypeName, _collectibleTypeFilter, StringComparison.OrdinalIgnoreCase)) &&
                            (_collectibleCategoryFilter == "All Categories" || string.Equals(c.Category, _collectibleCategoryFilter, StringComparison.OrdinalIgnoreCase)) &&
                            (!_collectibleFavoritesOnly || c.IsFavorite));

            FilteredCollectibles = (_collectibleSortOption switch
            {
                "Name (A → Z)" => cols.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase),
                "Name (Z → A)" => cols.OrderByDescending(c => c.Name, StringComparer.OrdinalIgnoreCase),
                "Type (A → Z)" => cols.OrderBy(c => c.CategoryTypeName, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Category, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase),
                "Category (A → Z)" => cols.OrderBy(c => c.Category, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase),
                "Favorites First" => cols.OrderByDescending(c => c.IsFavorite).ThenByDescending(c => c.IsActive).ThenByDescending(c => c.PriorityRank).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase),
                "Active First" => cols.OrderByDescending(c => c.IsActive).ThenByDescending(c => c.IsFavorite).ThenByDescending(c => c.PriorityRank).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase),
                "Unlocked ID (Newest)" => cols.OrderByDescending(c => c.Id).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase),
                _ => cols.OrderByDescending(c => c.PriorityRank).ThenByDescending(c => c.IsFavorite).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase),
            }).ToList();
            FilteredOutfitStyles = _vault.OutfitStyles.Where(MatchCollectible)
                .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();

            FilteredAntiquities = _vault.Antiquities
                .Where(a => ScopeMatches(a.Server, a.Account) &&
                            (_includeHidden || !_hiddenIds.Contains(a.UniqueId)) &&
                            (!hasQ || a.Name.ToLowerInvariant().Contains(q) || a.Zone.ToLowerInvariant().Contains(q) || a.Difficulty.ToLowerInvariant().Contains(q)))
                .OrderBy(a => a.ExpiresAt)
                .ThenByDescending(a => a.DifficultyRank)
                .ToList();

            FilteredAchievementCategories = _vault.AchievementCategories
                .Where(c => ScopeMatches(c.Server, c.Account))
                .OrderByDescending(c => c.Percent)
                .ToList();

            bool MatchAchCategory(string categoryName) =>
                !IsAchievementCategoryFiltered ||
                string.Equals(categoryName, _selectedAchievementCategoryFilter, StringComparison.OrdinalIgnoreCase);

            FilteredAchievements = _vault.Achievements
                .Where(a => ScopeMatches(a.Server, a.Account) &&
                            MatchAchCategory(a.Category) &&
                            (!hasQ || a.Name.ToLowerInvariant().Contains(q) || a.Category.ToLowerInvariant().Contains(q) || a.Description.ToLowerInvariant().Contains(q)))
                .OrderByDescending(a => a.Points)
                .ToList();

            FilteredInProgressAchievements = _vault.InProgressAchievements
                .Where(a => ScopeMatches(a.Server, a.Account) &&
                            MatchAchCategory(a.Category) &&
                            (!hasQ || a.Name.ToLowerInvariant().Contains(q) || a.Category.ToLowerInvariant().Contains(q) || a.Description.ToLowerInvariant().Contains(q)))
                .OrderByDescending(a => a.Percent)
                .ThenByDescending(a => a.Points)
                .ToList();

            FilteredTitles = _vault.Titles
                .Where(t => ScopeMatches(t.Server, t.Account) && (!hasQ || t.Name.ToLowerInvariant().Contains(q)))
                .OrderByDescending(t => t.IsCurrent)
                .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            FilteredSets = _vault.SetCollections
                .Where(s => ScopeMatches(s.Server, s.Account) &&
                            (_setCollectionStatusFilter == "All" ||
                             (_setCollectionStatusFilter == "Complete" && (s.IsComplete || (s.TotalPieces > 0 && s.UnlockedPieces >= s.TotalPieces))) ||
                             (_setCollectionStatusFilter == "InProgress" && !s.IsComplete && s.UnlockedPieces > 0)) &&
                            (!hasQ || s.Name.ToLowerInvariant().Contains(q) || s.Category.ToLowerInvariant().Contains(q)))
                .OrderByDescending(s => s.CompletionPercent)
                .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            FilteredLorebooks = _vault.LorebookCollections
                .Where(l => ScopeMatches(l.Server, l.Account) &&
                            (!hasQ || l.Name.ToLowerInvariant().Contains(q) || l.Category.ToLowerInvariant().Contains(q) || l.BestCharacterName.ToLowerInvariant().Contains(q)))
                .OrderByDescending(l => l.CompletionPercent)
                .ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            FilteredCodex = _vault.AntiquityCodex
                .Where(c => ScopeMatches(c.Server, c.Account) &&
                            (_codexStatusFilter == "All" ||
                             (_codexStatusFilter == "Mastered" && c.IsMastered) ||
                             (_codexStatusFilter == "Discovered" && c.IsDiscovered)) &&
                            (!hasQ || c.Name.ToLowerInvariant().Contains(q) || c.Zone.ToLowerInvariant().Contains(q) || c.SetName.ToLowerInvariant().Contains(q) || c.Difficulty.ToLowerInvariant().Contains(q)))
                .OrderByDescending(c => c.HasActiveLead)
                .ThenByDescending(c => c.DifficultyRank)
                .ThenByDescending(c => c.NumRecovered)
                .ToList();

            FilteredGuildStores = _vault.GuildStores
                .Where(g => ScopeMatches(g.Server, g.Account))
                .OrderByDescending(g => g.UsedSlots)
                .ThenBy(g => g.GuildName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            FilteredCompanions = _vault.Companions
                .Where(c => ScopeMatches(c.Server, c.Account) &&
                            (!hasQ || c.Name.ToLowerInvariant().Contains(q) || c.Character.ToLowerInvariant().Contains(q) || c.Nickname.ToLowerInvariant().Contains(q)))
                .ToList();

            var scopedSurveys = _vault.SurveysAndMaps
                .Where(s => ScopeMatches(s.Server, s.Account) &&
                            (_includeGuildBanks || !s.IsGuildBank) &&
                            (_includeHidden || !_hiddenIds.Contains(s.UniqueId)) &&
                            (_surveyTypeFilter == "All" ||
                             (_surveyTypeFilter == "Survey" && s.IsSurvey) ||
                             (_surveyTypeFilter == "Treasure Map" && !s.IsSurvey)))
                .ToList();

            SurveyZoneCounts = scopedSurveys
                .GroupBy(s => string.IsNullOrEmpty(s.Zone) ? "Other" : s.Zone, StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    int tot = g.Sum(x => x.Count);
                    return new ChartSlice { Label = g.Key, Value = tot, ValueDisplay = $"{tot:N0}" };
                })
                .OrderByDescending(x => x.Value)
                .ThenBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
                .Take(18)
                .ToList();

            FilteredSurveysAndMaps = scopedSurveys
                .Where(s => (!IsSurveyZoneFiltered || string.Equals(s.Zone, _surveyZoneFilter, StringComparison.OrdinalIgnoreCase)) &&
                            (!hasQ || s.Name.ToLowerInvariant().Contains(q) || s.Zone.ToLowerInvariant().Contains(q) || s.Kind.ToLowerInvariant().Contains(q) || s.Location.ToLowerInvariant().Contains(q)))
                .OrderBy(s => s.Zone, StringComparer.OrdinalIgnoreCase)
                .ThenByDescending(s => s.Count)
                .ToList();

            FilteredScribingEntries = _vault.ScribingEntries
                .Where(s => ScopeMatches(s.Server, s.Account) &&
                            (_scribingStatusFilter == "All" ||
                             (_scribingStatusFilter == "Unlocked" && s.IsUnlocked) ||
                             (_scribingStatusFilter == "Locked" && !s.IsUnlocked)) &&
                            (!hasQ || s.Name.ToLowerInvariant().Contains(q) || s.EntryType.ToLowerInvariant().Contains(q) || s.SlotOrSkillLine.ToLowerInvariant().Contains(q)))
                .OrderByDescending(s => s.IsUnlocked)
                .ThenBy(s => s.EntryType, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            FilteredSkillLines = _vault.SkillLines
                .Where(s => ScopeMatches(s.Server, s.Account) &&
                            (!hasQ || s.Name.ToLowerInvariant().Contains(q) || s.TypeName.ToLowerInvariant().Contains(q) || s.Character.ToLowerInvariant().Contains(q)))
                .OrderBy(s => s.Character, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.TypeName, StringComparer.OrdinalIgnoreCase)
                .ThenByDescending(s => s.Rank)
                .ToList();

            FilteredArmoryBuilds = _vault.ArmoryBuilds
                .Where(b => ScopeMatches(b.Server, b.Account) &&
                            (!hasQ || b.Name.ToLowerInvariant().Contains(q) || b.Character.ToLowerInvariant().Contains(q) || b.SetsSummary.ToLowerInvariant().Contains(q)))
                .OrderBy(b => b.Character, StringComparer.OrdinalIgnoreCase)
                .ThenBy(b => b.BuildIndex)
                .ToList();

            FilteredZoneCompletions = _vault.ZoneCompletions
                .Where(z => ScopeMatches(z.Server, z.Account) &&
                            (!hasQ || z.ZoneName.ToLowerInvariant().Contains(q) || z.BestCharacterName.ToLowerInvariant().Contains(q)))
                .OrderByDescending(z => z.CompletedActivities > 0)
                .ThenByDescending(z => z.CompletionPercent)
                .ThenBy(z => z.ZoneName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            FilteredCadwellZones = _vault.CadwellZones
                .Where(c => ScopeMatches(c.Server, c.Account) &&
                            (!hasQ || c.ZoneName.ToLowerInvariant().Contains(q) || c.Tier.ToLowerInvariant().Contains(q) || c.BestCharacterName.ToLowerInvariant().Contains(q)))
                .ToList();

            FilteredEndeavors = _vault.Endeavors
                .Where(e => ScopeMatches(e.Server, e.Account) &&
                            (!hasQ || e.Name.ToLowerInvariant().Contains(q) || e.Kind.ToLowerInvariant().Contains(q) || e.Description.ToLowerInvariant().Contains(q)))
                .OrderBy(e => e.Kind, StringComparer.OrdinalIgnoreCase)
                .ThenByDescending(e => e.IsCompleted)
                .ToList();

            FilteredGoldenPursuits = _vault.GoldenPursuits
                .Where(g => ScopeMatches(g.Server, g.Account) &&
                            (!hasQ || g.ActivityName.ToLowerInvariant().Contains(q) || g.CampaignName.ToLowerInvariant().Contains(q) || g.RewardText.ToLowerInvariant().Contains(q)))
                .ToList();

            FilteredDailyLoginRewards = _vault.DailyLoginRewards
                .Where(d => ScopeMatches(d.Server, d.Account) &&
                            (!hasQ || d.Name.ToLowerInvariant().Contains(q)))
                .OrderBy(d => d.Day)
                .ToList();

            FilteredInfiniteArchive = _vault.InfiniteArchiveStats
                .Where(i => ScopeMatches(i.Server, i.Account))
                .ToList();

            FilteredMailItems = _vault.MailItems
                .Where(m => ScopeMatches(m.Server, m.Account) &&
                            (!hasQ || m.Subject.ToLowerInvariant().Contains(q) || m.Sender.ToLowerInvariant().Contains(q) || m.CharacterName.ToLowerInvariant().Contains(q)))
                .OrderByDescending(m => m.AttachedGold)
                .ThenBy(m => m.ExpiresInDays)
                .ToList();

            FilteredGuildListings = _vault.GuildListings
                .Where(l => ScopeMatches(l.Server, l.Account) &&
                            (_includeHidden || !_hiddenIds.Contains(l.UniqueId)) &&
                            (_guildStoreGuildFilter == "All Guilds" || string.Equals(l.GuildName, _guildStoreGuildFilter, StringComparison.OrdinalIgnoreCase)) &&
                            (_guildStoreStatusFilter == "All" ||
                             (_guildStoreStatusFilter == "Expiring" ? (l.Urgency == "Expiring" || l.Urgency == "Expired")
                                                                    : string.Equals(l.PriceStatus, _guildStoreStatusFilter, StringComparison.OrdinalIgnoreCase))) &&
                            (!hasQ || l.Name.ToLowerInvariant().Contains(q) || l.GuildName.ToLowerInvariant().Contains(q) || l.Category.ToLowerInvariant().Contains(q)))
                .OrderByDescending(l => l.TotalPrice)
                .ThenBy(l => l.HoursRemaining)
                .ToList();

            FilteredSellQueue = _vault.Items
                .Where(i => ScopeMatches(i.Server, i.Account) &&
                            !i.IsBound &&
                            !i.IsGuildBank &&
                            (_includeHidden || !_hiddenIds.Contains(i.UniqueId)) &&
                            i.TtcTotalPrice > 0 &&
                            (_sellQueueFilter == "All" ||
                             (_sellQueueFilter == "HighValue" && i.TtcTotalPrice >= 10000) ||
                             (_sellQueueFilter == "Materials" && i.IsCraftBag) ||
                             (_sellQueueFilter == "MotifsPlans" && (i.Name.IndexOf("Motif", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Name.IndexOf("Blueprint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Name.IndexOf("Pattern", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Name.IndexOf("Diagram", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Name.IndexOf("Formula", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Name.IndexOf("Design", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Name.IndexOf("Sketch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Name.IndexOf("Praxis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Name.IndexOf("Recipe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Category.IndexOf("Motif", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Category.IndexOf("Recipe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                                    i.Category.IndexOf("Furnishing", StringComparison.OrdinalIgnoreCase) >= 0))) &&
                            (!hasQ || i.SearchText.Contains(q)))
                .OrderByDescending(i => i.TtcTotalPrice)
                .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            FilteredSeasonTomes = _vault.SeasonTomes
                .Where(t => ScopeMatches(t.Server, t.Account))
                .OrderByDescending(t => t.IsPremiumOwned)
                .ThenBy(t => t.EndTime > 0 ? t.EndTime : long.MaxValue)
                .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            FilteredFeaturedTomeRewards = _vault.SeasonTomeRewards
                .Where(r => ScopeMatches(r.Server, r.Account) && r.IsFeatured &&
                            (_seasonTomeFilter == "All Tomes" || string.Equals(r.TomeName, _seasonTomeFilter, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(r => r.Tier)
                .ToList();

            FilteredSeasonTomeRewards = _vault.SeasonTomeRewards
                .Where(r => ScopeMatches(r.Server, r.Account) &&
                            (_seasonTomeFilter == "All Tomes" || string.Equals(r.TomeName, _seasonTomeFilter, StringComparison.OrdinalIgnoreCase)) &&
                            (_seasonTomeTrackFilter == "All" || string.Equals(r.Track, _seasonTomeTrackFilter, StringComparison.OrdinalIgnoreCase)) &&
                            (_seasonTomeStatusFilter == "All" ||
                             (_seasonTomeStatusFilter == "Base" && !r.IsBonusTier) ||
                             (_seasonTomeStatusFilter == "Bonus" && r.IsBonusTier) ||
                             (_seasonTomeStatusFilter == "Featured" && r.IsFeatured) ||
                             (_seasonTomeStatusFilter == "Claimed" && r.IsClaimed)) &&
                            (!hasQ || r.Name.ToLowerInvariant().Contains(q) || r.TomeName.ToLowerInvariant().Contains(q) || r.RewardType.ToLowerInvariant().Contains(q)))
                .OrderBy(r => r.TomeName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Tier)
                .ThenBy(r => r.Track, StringComparer.OrdinalIgnoreCase)
                .ToList();

            UpdateNavBadges();

            OnPropertyChanged(nameof(FilteredAccounts));
            OnPropertyChanged(nameof(FilteredCharacters));
            OnPropertyChanged(nameof(FilteredInventory));
            OnPropertyChanged(nameof(FilteredCraftBag));
            OnPropertyChanged(nameof(FilteredGuildBanks));
            OnPropertyChanged(nameof(FilteredFurnishings));
            OnPropertyChanged(nameof(FilteredGuildStores));
            OnPropertyChanged(nameof(FilteredGuildListings));
            OnPropertyChanged(nameof(FilteredSellQueue));
            OnPropertyChanged(nameof(FilteredSeasonTomes));
            OnPropertyChanged(nameof(FilteredFeaturedTomeRewards));
            OnPropertyChanged(nameof(FilteredSeasonTomeRewards));
            OnPropertyChanged(nameof(TradeBarsDisplay));
            OnPropertyChanged(nameof(TomePointsDisplay));
            OnPropertyChanged(nameof(TomeTokensSubDisplay));
            OnPropertyChanged(nameof(ActiveTomeNameDisplay));
            OnPropertyChanged(nameof(ActiveTomeMetaDisplay));
            OnPropertyChanged(nameof(SeasonTomeRewardsSummaryDisplay));
            OnPropertyChanged(nameof(HasSeasonTomes));
            OnPropertyChanged(nameof(HasFeaturedTomeRewards));
            OnPropertyChanged(nameof(ShowSeasonTomesEmptyState));
            OnPropertyChanged(nameof(GuildListingsValueDisplay));
            OnPropertyChanged(nameof(GuildListingsNetDisplay));
            OnPropertyChanged(nameof(GuildListingsCountDisplay));
            OnPropertyChanged(nameof(ExpiringListingsDisplay));
            OnPropertyChanged(nameof(SellQueueTotalDisplay));
            OnPropertyChanged(nameof(HasGuildStores));
            OnPropertyChanged(nameof(ShowGuildListingsEmptyState));
            OnPropertyChanged(nameof(ActiveItemList));
            OnPropertyChanged(nameof(HiddenInventory));
            OnPropertyChanged(nameof(HiddenEntries));
            OnPropertyChanged(nameof(HiddenCount));
            OnPropertyChanged(nameof(FilteredRecipes));
            OnPropertyChanged(nameof(FilteredMotifs));
            OnPropertyChanged(nameof(FilteredTraits));
            OnPropertyChanged(nameof(FilteredHouses));
            OnPropertyChanged(nameof(FilteredMounts));
            OnPropertyChanged(nameof(FilteredPets));
            OnPropertyChanged(nameof(FilteredCollectibles));
            OnPropertyChanged(nameof(FilteredOutfitStyles));
            OnPropertyChanged(nameof(FilteredAntiquities));
            OnPropertyChanged(nameof(FilteredAchievementCategories));
            OnPropertyChanged(nameof(FilteredAchievements));
            OnPropertyChanged(nameof(FilteredInProgressAchievements));
            OnPropertyChanged(nameof(FilteredTitles));
            OnPropertyChanged(nameof(FilteredSets));
            OnPropertyChanged(nameof(FilteredLorebooks));
            OnPropertyChanged(nameof(FilteredCodex));
            OnPropertyChanged(nameof(FilteredCompanions));
            OnPropertyChanged(nameof(FilteredSurveysAndMaps));
            OnPropertyChanged(nameof(SurveyZoneCounts));
            OnPropertyChanged(nameof(SurveysTotalUnitsDisplay));
            OnPropertyChanged(nameof(FilteredScribingEntries));
            OnPropertyChanged(nameof(ScribingUnlockedCount));
            OnPropertyChanged(nameof(FilteredSkillLines));
            OnPropertyChanged(nameof(FilteredArmoryBuilds));
            OnPropertyChanged(nameof(FilteredZoneCompletions));
            OnPropertyChanged(nameof(FilteredCadwellZones));
            OnPropertyChanged(nameof(FilteredEndeavors));
            OnPropertyChanged(nameof(FilteredGoldenPursuits));
            OnPropertyChanged(nameof(FilteredDailyLoginRewards));
            OnPropertyChanged(nameof(DailyLoginClaimedCount));
            OnPropertyChanged(nameof(FilteredInfiniteArchive));
            OnPropertyChanged(nameof(ArchiveProgressDisplay));
            OnPropertyChanged(nameof(FilteredMailItems));
            OnPropertyChanged(nameof(ArchivalFortunesDisplay));
            OnPropertyChanged(nameof(InboxGoldDisplay));
            OnPropertyChanged(nameof(MailCountDisplay));
            OnPropertyChanged(nameof(ShowAccomplishmentsLegacyBanner));
            OnPropertyChanged(nameof(ShowStickerbookLegacyBanner));
            OnPropertyChanged(nameof(ShowCodexLegacyBanner));
            OnPropertyChanged(nameof(ShowOutfitStylesEmptyBanner));
            RebuildActiveGalleryCards();
        }

        private void RebuildActiveGalleryCards()
        {
            var cards = new List<GalleryCardItem>();
            string MakeInitials(string s)
            {
                var parts = (s ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2) return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
                if (parts.Length == 1 && parts[0].Length >= 2) return parts[0].Substring(0, 2).ToUpperInvariant();
                return parts.Length == 1 ? parts[0].ToUpperInvariant() : "ESO";
            }

            if (_selectedNavKey == "Houses")
            {
                foreach (var h in FilteredHouses)
                {
                    cards.Add(new GalleryCardItem
                    {
                        UniqueId = h.UniqueId,
                        Title = h.Name,
                        Subtitle = !string.IsNullOrEmpty(h.Zone) ? $"{h.Zone} · {h.Category}" : h.Category,
                        Badge = h.IsPrimary ? "Primary Residence" : h.Tier,
                        AccentColor = h.IsPrimary ? "#EECC33" : (h.Tier == "Notable" ? "#A02EF7" : "#C89B3C"),
                        MetaLeft = h.Account,
                        MetaRight = h.HasPlacementData ? h.PlacementBudgetText : h.Nickname,
                        Initials = MakeInitials(h.Name),
                        ImagePath = _imageService.TryGetCachedImagePath(h.Name),
                        SourceObject = h,
                    });
                }
            }
            else if (_selectedNavKey == "Mounts")
            {
                foreach (var m in FilteredMounts)
                {
                    cards.Add(new GalleryCardItem
                    {
                        UniqueId = m.UniqueId,
                        Title = m.Name,
                        Subtitle = m.Category,
                        Badge = m.Tier,
                        AccentColor = m.Tier == "Radiant Apex" ? "#FF9922" : (m.Tier == "Apex" ? "#A02EF7" : (m.Tier == "Legendary" ? "#EECC33" : "#C89B3C")),
                        MetaLeft = m.IsFavorite ? "★ Favorite" : m.Account,
                        MetaRight = m.Nickname,
                        Initials = MakeInitials(m.Name),
                        ImagePath = _imageService.TryGetCachedImagePath(m.Name),
                        SourceObject = m,
                    });
                }
            }
            else if (_selectedNavKey == "Pets")
            {
                foreach (var p in FilteredPets)
                {
                    cards.Add(new GalleryCardItem
                    {
                        UniqueId = p.UniqueId,
                        Title = p.Name,
                        Subtitle = p.Category,
                        Badge = p.IsFavorite ? "Favorite" : "Pet",
                        AccentColor = p.IsFavorite ? "#EECC33" : "#3A92FF",
                        MetaLeft = p.Account,
                        MetaRight = p.Nickname,
                        Initials = MakeInitials(p.Name),
                        ImagePath = _imageService.TryGetCachedImagePath(p.Name),
                        SourceObject = p,
                    });
                }
            }
            else if (_selectedNavKey == "Collectibles")
            {
                foreach (var c in FilteredCollectibles)
                {
                    cards.Add(new GalleryCardItem
                    {
                        UniqueId = c.UniqueId,
                        Title = c.Name,
                        Subtitle = c.Category,
                        Badge = string.IsNullOrEmpty(c.CategoryTypeName) ? "Collectible" : c.CategoryTypeName,
                        AccentColor = c.IsActive ? "#3FB950" : "#C89B3C",
                        MetaLeft = c.Account,
                        MetaRight = c.Nickname,
                        Initials = MakeInitials(c.Name),
                        ImagePath = _imageService.TryGetCachedImagePath(c.Name),
                        SourceObject = c,
                    });
                }
            }
            else if (_selectedNavKey == "Companions")
            {
                foreach (var comp in FilteredCompanions)
                {
                    cards.Add(new GalleryCardItem
                    {
                        UniqueId = comp.UniqueId,
                        Title = comp.Name,
                        Subtitle = string.IsNullOrEmpty(comp.Character) ? "Companion" : $"Best: {comp.Character}",
                        Badge = comp.LevelDisplay,
                        AccentColor = comp.AccentColor,
                        MetaLeft = $"Rapport: {comp.RapportDisplay}",
                        MetaRight = comp.Nickname,
                        Initials = MakeInitials(comp.Name),
                        ImagePath = _imageService.TryGetCachedImagePath(comp.Name),
                        SourceObject = comp,
                    });
                }
            }
            else if (_selectedNavKey == "Antiquities" && _antiquitiesSubMode == "Leads")
            {
                foreach (var a in FilteredAntiquities)
                {
                    cards.Add(new GalleryCardItem
                    {
                        UniqueId = a.UniqueId,
                        Title = a.Name,
                        Subtitle = $"{a.Zone} · {a.Difficulty}",
                        Badge = a.Urgency,
                        AccentColor = a.DifficultyRank >= 4 ? "#EECC33" : "#A02EF7",
                        MetaLeft = $"Expires: {a.TimeRemainingText}",
                        MetaRight = $"{a.NumRecovered}× found",
                        Initials = MakeInitials(a.Name),
                        ImagePath = _imageService.TryGetCachedImagePath(a.Name),
                        SourceObject = a,
                    });
                }
            }
            else if (_selectedNavKey == "Antiquities" && _antiquitiesSubMode == "Codex")
            {
                foreach (var c in FilteredCodex)
                {
                    cards.Add(new GalleryCardItem
                    {
                        UniqueId = c.UniqueId,
                        Title = c.Name,
                        Subtitle = string.IsNullOrEmpty(c.SetName) ? $"{c.Zone} · {c.Difficulty}" : $"{c.SetName} · {c.Zone}",
                        Badge = c.IsMastered ? "Mastered" : (c.HasActiveLead ? "Lead Active" : c.Difficulty),
                        AccentColor = c.AccentColor,
                        MetaLeft = $"Lore: {c.LoreProgressText}",
                        MetaRight = $"{c.NumRecovered}× dug",
                        Initials = MakeInitials(c.Name),
                        ImagePath = _imageService.TryGetCachedImagePath(c.Name),
                        SourceObject = c,
                    });
                }
            }
            else if (_selectedNavKey == "Furnishings" && _isGalleryMode)
            {
                foreach (var f in FilteredFurnishings)
                {
                    cards.Add(new GalleryCardItem
                    {
                        UniqueId = f.UniqueId,
                        Title = f.Name,
                        Subtitle = $"{f.QualityName} · {f.Location}",
                        Badge = f.TtcTotalPrice > 0 ? $"{f.TtcTotalPrice:N0} g" : $"×{f.Count}",
                        AccentColor = f.QualityColor,
                        MetaLeft = f.Category,
                        MetaRight = f.BoundLabel,
                        Initials = MakeInitials(f.Name),
                        ImagePath = _imageService.TryGetCachedImagePath(f.Name),
                        SourceObject = f,
                    });
                }
            }
            else if (_selectedNavKey == "Motifs" && _isGalleryMode)
            {
                if (_motifsSubMode == "OutfitStyles")
                {
                    foreach (var c in FilteredOutfitStyles)
                    {
                        cards.Add(new GalleryCardItem
                        {
                            UniqueId = c.UniqueId,
                            Title = c.Name,
                            Subtitle = c.Category,
                            Badge = "Outfit Style",
                            AccentColor = "#A371F7",
                            MetaLeft = c.Account,
                            MetaRight = string.IsNullOrEmpty(c.CategoryTypeName) ? "Style" : c.CategoryTypeName,
                            Initials = MakeInitials(c.Name),
                            LookupKind = ImageLookupKind.Style,
                            ImagePath = _imageService.TryGetCachedImagePath(c.Name, ImageLookupKind.Style),
                            SourceObject = c,
                        });
                    }
                }
                else
                {
                    foreach (var m in FilteredMotifs)
                    {
                        m.RefreshChapterChecklist();
                        cards.Add(new GalleryCardItem
                        {
                            UniqueId = $"motif:{m.Server}:{m.Account}:{m.Name}",
                            Title = m.Name,
                            Subtitle = m.IsComplete
                                ? "Mastered · All 14 Chapters"
                                : $"{m.KnownCount} / {Math.Max(m.TotalChapters, 14)} Chapters",
                            Badge = m.IsComplete ? "Mastered" : m.ProgressDisplay,
                            AccentColor = m.AccentColor,
                            MetaLeft = string.IsNullOrEmpty(m.KnownByDisplay) ? m.Account : $"Known: {m.KnownByDisplay}",
                            MetaRight = $"{m.CompletionPercent:0}%",
                            Initials = MakeInitials(m.Name),
                            LookupKind = ImageLookupKind.Style,
                            ImagePath = _imageService.TryGetCachedImagePath(m.Name, ImageLookupKind.Style),
                            ChapterPips = m.ChapterChecklist,
                            SourceObject = m,
                        });
                    }
                }
            }
            else if (_selectedNavKey == "Recipes" && _isGalleryMode)
            {
                foreach (var r in FilteredRecipes)
                {
                    cards.Add(new GalleryCardItem
                    {
                        UniqueId = $"recipe:{r.Server}:{r.Account}:{r.Name}",
                        Title = r.Name,
                        Subtitle = string.IsNullOrEmpty(r.Station) ? r.Category : $"{r.Category} · {r.Station}",
                        Badge = r.IsFurnishingPlan ? "Furnishing" : "Provisioning",
                        AccentColor = r.IsFurnishingPlan ? "#A02EF7" : "#3FB950",
                        MetaLeft = string.IsNullOrEmpty(r.KnownByDisplay) ? r.Account : r.KnownByDisplay,
                        MetaRight = r.TtcPriceLabel,
                        Initials = MakeInitials(r.Name),
                        LookupKind = ImageLookupKind.Recipe,
                        ImagePath = _imageService.TryGetCachedImagePath(r.Name, ImageLookupKind.Recipe),
                        SourceObject = r,
                    });
                }
            }

            ActiveGalleryCards = cards;
            RechunkGalleryRows();

            if (_autoStartWatcher && _isGalleryMode && cards.Count > 0)
            {
                var prevGallery = Interlocked.Exchange(ref _galleryHydrateCts, null);
                prevGallery?.Cancel();
                var galleryCts = new CancellationTokenSource();
                _galleryHydrateCts = galleryCts;
                _ = HydrateGalleryThumbnailsAsync(cards.Take(60).ToList(), galleryCts);
            }
        }

        private void RechunkGalleryRows()
        {
            var cards = ActiveGalleryCards;
            int cols = Math.Max(2, _galleryColumns);
            var rows = new List<IReadOnlyList<GalleryCardItem>>((cards.Count + cols - 1) / cols);
            for (int i = 0; i < cards.Count; i += cols)
                rows.Add(cards.Skip(i).Take(cols).ToList());
            ActiveGalleryRows = rows;

            OnPropertyChanged(nameof(ActiveGalleryCards));
            OnPropertyChanged(nameof(ActiveGalleryRows));
        }

        private async Task HydrateGalleryThumbnailsAsync(List<GalleryCardItem> sample, CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            var imgSvc = _imageService;
            try
            {
                var tasks = sample.Where(c => string.IsNullOrEmpty(c.ImagePath))
                    .Select(async card =>
                    {
                        if (ct.IsCancellationRequested || _disposed) return;
                        string? path = await imgSvc.ResolveAndCacheAsync(card.Title, ct, card.LookupKind).ConfigureAwait(false);
                        if (!string.IsNullOrEmpty(path) && !ct.IsCancellationRequested && !_disposed)
                        {
                            await RunOnUiThreadAsync(() =>
                            {
                                if (!ct.IsCancellationRequested && !_disposed)
                                    card.ImagePath = path;
                            }).ConfigureAwait(false);
                        }
                    });

                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                Interlocked.CompareExchange(ref _galleryHydrateCts, null, cts);
                cts.Dispose();
            }
        }

        private void BuildCharts(VaultMetrics metrics)
        {
            double totalQ = metrics.QualityDistribution.Values.Sum();
            string[] qualityOrder = { "Mythic", "Legendary", "Epic", "Superior", "Fine", "Normal", "Trash" };
            var qSlices = new List<ChartSlice>();
            foreach (string qName in qualityOrder)
            {
                if (!metrics.QualityDistribution.TryGetValue(qName, out double val) || val <= 0)
                    continue;
                int qCode = qName == "Mythic" ? 6 : qName == "Legendary" ? 5 : qName == "Epic" ? 4 : qName == "Superior" ? 3 : qName == "Fine" ? 2 : qName == "Normal" ? 1 : 0;
                qSlices.Add(new ChartSlice
                {
                    Label = qName,
                    Value = val,
                    Percent = totalQ > 0 ? Math.Round(val * 100.0 / totalQ, 1) : 0,
                    ColorHex = CatalogClassifier.GetQualityColorHex(qCode),
                    ValueDisplay = $"{val:N0}",
                });
            }
            QualitySlices = qSlices;

            double maxLoc = metrics.LocationDistribution.Values.DefaultIfEmpty(1).Max();
            var lBars = metrics.LocationDistribution
                .OrderByDescending(kv => kv.Value)
                .Take(7)
                .Select(kv => new ChartSlice
                {
                    Label = kv.Key,
                    Value = kv.Value,
                    Percent = maxLoc > 0 ? Math.Round(kv.Value * 100.0 / maxLoc, 1) : 0,
                    ColorHex = kv.Key == "Guild Banks" ? "#7C9DF2" : "#C89B3C",
                    ValueDisplay = kv.Value >= 1000 ? $"{kv.Value:N0} g" : $"{kv.Value:N0}",
                })
                .ToList();
            LocationBars = lBars;

            OnPropertyChanged(nameof(QualitySlices));
            OnPropertyChanged(nameof(LocationBars));
        }

        private void UpdateNavBadges()
        {
            SetBadge("Accomplishments", FilteredInProgressAchievements.Count);
            SetBadge("SeasonTomes", FilteredSeasonTomeRewards.Count);
            SetBadge("Activities", FilteredEndeavors.Count + FilteredGoldenPursuits.Count + FilteredMailItems.Count);
            SetBadge("Characters", FilteredCharacters.Count);
            SetBadge("Inventory", FilteredInventory.Count);
            SetBadge("CraftBag", FilteredCraftBag.Count);
            SetBadge("GuildBanks", FilteredGuildBanks.Count);
            SetBadge("GuildStores", _guildStoresSubMode == "SellQueue" ? FilteredSellQueue.Count : FilteredGuildListings.Count);
            SetBadge("Furnishings", FilteredFurnishings.Count);
            SetBadge("SurveysAndMaps", FilteredSurveysAndMaps.Sum(s => s.Count));
            SetBadge("Recipes", FilteredRecipes.Count);
            SetBadge("Motifs", _motifsSubMode == "OutfitStyles" ? FilteredOutfitStyles.Count : FilteredMotifs.Count);
            SetBadge("Traits", FilteredTraits.Count);
            SetBadge("Sets", FilteredSets.Count);
            SetBadge("Scribing", _scribingSubMode == "SkillLines" ? FilteredSkillLines.Count : _scribingSubMode == "Armory" ? FilteredArmoryBuilds.Count : FilteredScribingEntries.Count);
            SetBadge("Houses", FilteredHouses.Count);
            SetBadge("Mounts", FilteredMounts.Count);
            SetBadge("Pets", FilteredPets.Count);
            SetBadge("Collectibles", FilteredCollectibles.Count);
            SetBadge("Companions", FilteredCompanions.Count);
            SetBadge("ZoneGuide", _zoneGuideSubMode == "Cadwell" ? FilteredCadwellZones.Count : FilteredZoneCompletions.Count);
            SetBadge("Lorebooks", FilteredLorebooks.Count);
            SetBadge("Antiquities", _antiquitiesSubMode == "Codex" ? FilteredCodex.Count : FilteredAntiquities.Count);
            SetBadge("Achievements", FilteredAchievements.Count);
        }

        private void SetBadge(string key, int count)
        {
            var nav = NavItems.FirstOrDefault(n => n.Key == key);
            if (nav != null) nav.BadgeCount = count;
        }

        private IEnumerable<CatalogItem> GetActiveFurnishingsSource() =>
            _furnishingsSubMode == "Placed" ? _vault.PlacedFurnishings
            : _furnishingsSubMode == "All" ? _vault.Furnishings.Concat(_vault.PlacedFurnishings)
            : _vault.Furnishings;

        private bool ScopeMatches(string server, string account)
        {
            if (string.IsNullOrEmpty(_selectedScope) || _selectedScope == "All Accounts")
                return true;
            string label = string.IsNullOrEmpty(server) || server == "Default" ? account : $"{account} ({server})";
            return string.Equals(label, _selectedScope, StringComparison.Ordinal);
        }

        private static IReadOnlyList<NavItemInfo> BuildNavItems()
        {
            var items = new[]
            {
                new NavItemInfo { Key = "Summary", Title = "Account Summary", Group = "OVERVIEW", Glyph = "◆", IconKey = "IconOverview" },
                new NavItemInfo { Key = "Accomplishments", Title = "Accomplishments Ledger", Group = "OVERVIEW", Glyph = "★", IconKey = "IconAccomplishments" },
                new NavItemInfo { Key = "SeasonTomes", Title = "Season Tomes", Group = "OVERVIEW", Glyph = "✦", IconKey = "IconSeasonTomes" },
                new NavItemInfo { Key = "Activities", Title = "Activities & Login", Group = "OVERVIEW", Glyph = "⚡", IconKey = "IconActivities" },
                new NavItemInfo { Key = "Characters", Title = "Characters & Builds", Group = "OVERVIEW", Glyph = "♟", IconKey = "IconCharacters" },
                new NavItemInfo { Key = "Inventory", Title = "All Inventory", Group = "STORAGE & TRADE", Glyph = "▣", IconKey = "IconInventory" },
                new NavItemInfo { Key = "CraftBag", Title = "Craft Bag", Group = "STORAGE & TRADE", Glyph = "⚗", IconKey = "IconCraftBag" },
                new NavItemInfo { Key = "GuildBanks", Title = "Guild Banks", Group = "STORAGE & TRADE", Glyph = "🏛", IconKey = "IconGuildBanks" },
                new NavItemInfo { Key = "GuildStores", Title = "Guild Stores", Group = "STORAGE & TRADE", Glyph = "⚖", IconKey = "IconGuildStores" },
                new NavItemInfo { Key = "Furnishings", Title = "Furnishings", Group = "STORAGE & TRADE", Glyph = "★", IconKey = "IconFurnishings" },
                new NavItemInfo { Key = "SurveysAndMaps", Title = "Surveys & Maps", Group = "STORAGE & TRADE", Glyph = "🗺", IconKey = "IconSurveys" },
                new NavItemInfo { Key = "Recipes", Title = "Recipes & Plans", Group = "CRAFTING", Glyph = "📜", IconKey = "IconRecipes" },
                new NavItemInfo { Key = "Motifs", Title = "Styles & Motifs", Group = "CRAFTING", Glyph = "⚔", IconKey = "IconMotifs" },
                new NavItemInfo { Key = "Traits", Title = "Trait Research", Group = "CRAFTING", Glyph = "⏳", IconKey = "IconTraits" },
                new NavItemInfo { Key = "Sets", Title = "Set Collections", Group = "CRAFTING", Glyph = "🛡", IconKey = "IconSets" },
                new NavItemInfo { Key = "Scribing", Title = "Scribing & Skills", Group = "CRAFTING", Glyph = "✒", IconKey = "IconScribing" },
                new NavItemInfo { Key = "Houses", Title = "Houses", Group = "COLLECTIONS", Glyph = "🏰", IconKey = "IconHouses" },
                new NavItemInfo { Key = "Mounts", Title = "Mounts", Group = "COLLECTIONS", Glyph = "🐎", IconKey = "IconMounts" },
                new NavItemInfo { Key = "Pets", Title = "Non-Combat Pets", Group = "COLLECTIONS", Glyph = "🐾", IconKey = "IconPets" },
                new NavItemInfo { Key = "Collectibles", Title = "Collectibles", Group = "COLLECTIONS", Glyph = "✦", IconKey = "IconCollectibles" },
                new NavItemInfo { Key = "Companions", Title = "Companions", Group = "COLLECTIONS", Glyph = "🤝", IconKey = "IconCompanions" },
                new NavItemInfo { Key = "ZoneGuide", Title = "Zone Completion", Group = "EXPLORATION", Glyph = "⚑", IconKey = "IconZoneGuide" },
                new NavItemInfo { Key = "Lorebooks", Title = "Lorebooks & Eidetic", Group = "EXPLORATION", Glyph = "📖", IconKey = "IconLorebooks" },
                new NavItemInfo { Key = "Antiquities", Title = "Antiquities", Group = "EXPLORATION", Glyph = "🧭", IconKey = "IconAntiquities" },
                new NavItemInfo { Key = "Achievements", Title = "Achievements & Titles", Group = "EXPLORATION", Glyph = "🏆", IconKey = "IconAchievements" },
            };

            string lastGroup = string.Empty;
            foreach (var item in items)
            {
                item.IsFirstInGroup = !string.Equals(item.Group, lastGroup, StringComparison.Ordinal);
                lastGroup = item.Group;
            }
            return items;
        }

        private void SyncNavSelection()
        {
            foreach (var n in NavItems)
                n.IsSelected = n.Key == _selectedNavKey;
        }

        private void EnsureWatcher(string savedVarsPath)
        {
            if (!_autoStartWatcher || _disposed) return;
            _watcher?.Dispose();
            _watcher = new EsoFileWatcherService(savedVarsPath, debounceMs: 500);
            _watcher.FileUpdated += (_, _) =>
            {
                if (_disposed) return;
                if (_uiSyncContext != null)
                    _uiSyncContext.Post(__ => { if (!_disposed) _ = ReloadAsync(); }, null);
                else
                    _ = ReloadAsync();
            };
        }

        private void ReplaceImageService(UespImageService next)
        {
            var prev = _imageService;
            _imageService = next;
            if (!ReferenceEquals(prev, next))
                prev.Dispose();
        }

        private UserPreferences LoadScopePreferences(string scope)
        {
            string scopedPath = EsoPathDiscovery.GetScopedPreferencesPath(_globalPrefsPath, scope);
            return UserPreferencesStore.Load(scopedPath);
        }

        private void ApplyScopedPreferencesState()
        {
            _includeGuildBanks = _scopedPrefs.IncludeGuildBanks;
            _includeHidden = _scopedPrefs.IncludeHidden;
            _hiddenIds.Clear();
            _undoHideStack.Clear();
            IsUndoToastVisible = false;
            foreach (string id in _scopedPrefs.HiddenItemIds)
            {
                if (!string.IsNullOrWhiteSpace(id))
                    _hiddenIds.Add(id);
            }
        }

        private void SyncHiddenIdsToPrefs()
        {
            _scopedPrefs.HiddenItemIds = _hiddenIds.ToList();
            SaveScopedPrefsBestEffort();
        }

        private void SaveGlobalPrefsBestEffort()
        {
            try { UserPreferencesStore.Save(_globalPrefs, _globalPrefsPath); } catch { }
        }

        private void SaveScopedPrefsBestEffort()
        {
            try
            {
                string scopedPath = EsoPathDiscovery.GetScopedPreferencesPath(_globalPrefsPath, _selectedScope);
                UserPreferencesStore.Save(_scopedPrefs, scopedPath);
            }
            catch
            {
            }
        }

        private Task RunOnUiThreadAsync(Action action)
        {
            if (_uiDispatcher != null)
            {
                _uiDispatcher(action);
                return Task.CompletedTask;
            }

            if (_uiSyncContext != null && SynchronizationContext.Current != _uiSyncContext)
            {
                var tcs = new TaskCompletionSource<object?>();
                _uiSyncContext.Post(_ =>
                {
                    try
                    {
                        action();
                        tcs.TrySetResult(null);
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                }, null);
                return tcs.Task;
            }

            action();
            return Task.CompletedTask;
        }

        private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Interlocked.Exchange(ref _searchCts, null)?.Cancel();
            Interlocked.Exchange(ref _galleryHydrateCts, null)?.Cancel();
            Interlocked.Exchange(ref _previewCts, null)?.Cancel();
            Interlocked.Exchange(ref _loadCts, null)?.Cancel();
            _watcher?.Dispose();
            _watcher = null;
            _imageService.Dispose();
            _loadGate.Dispose();
        }
    }
}
