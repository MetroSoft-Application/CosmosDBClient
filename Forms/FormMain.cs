using System.Collections.ObjectModel;
using System.Data;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using CosmosDBClient.CosmosDB;
using FastColoredTextBoxNS;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Zuby.ADGV;

namespace CosmosDBClient
{
    /// <summary>
    /// Cosmos DB クライアントのデータを表示および管理するフォームクラス
    /// </summary>
    public partial class FormMain : Form
    {
        private CosmosDBService _cosmosDBService;
        private readonly int _maxItemCount;
        private readonly bool _useHyperlinkHandler;
        private HyperlinkHandler _hyperlinkHandler;
        private TabControl _queryTabControl;
        private FastColoredTextBox _jsonData;
        private AdvancedDataGridView dataGridViewResults;
        private TextStyle jsonStringStyle = new TextStyle(Brushes.Black, null, FontStyle.Regular);
        private bool _suppressMetadataSelectionEvents;
        private int _metadataSelectionVersion;
        private string _pendingDatabaseName;
        private string _pendingContainerName;
        private readonly SemaphoreSlim _containerSelectionLock = new SemaphoreSlim(1, 1);
        private int _activeOperations;
        private bool _restoreInsertEnabled;
        private bool _restoreUpdateEnabled;
        private bool _restoreDeleteEnabled;
        private CancellationTokenSource _operationCancellation;
        private DataTable _virtualDataTable;
        private DataTable _originalDataTable;
        private List<string> _columnNames;
        private bool _virtualModeEnabled = true;
        private HashSet<(int Row, int Column)> _modifiedCells = new HashSet<(int, int)>();
        private HashSet<int> _modifiedRows = new HashSet<int>();

        // コンテキストメニュー関連
        private ContextMenuStrip _cellContextMenu;
        private int _rightClickedRowIndex = -1;
        private int _rightClickedColumnIndex = -1;

        // ページング関連のフィールド
        private List<DataTable> _pageCache = new List<DataTable>();
        private List<string> _pageContinuationTokens = new List<string>();
        private List<double> _pageRequestCharges = new List<double>();
        private List<long> _pageElapsedTimes = new List<long>();
        private List<long> _pageCosmosLatencies = new List<long>();
        private List<IReadOnlyList<QueryMetricsPerPartitionRecord>> _pageQueryMetrics = new List<IReadOnlyList<QueryMetricsPerPartitionRecord>>();
        private int _currentPageIndex = 0;
        private int _totalFetchedDocuments = 0;
        private bool _isPagingMode = false;
        private IReadOnlyList<QueryMetricsPerPartitionRecord> _currentQueryMetrics = Array.Empty<QueryMetricsPerPartitionRecord>();
        private IConfigurationRoot _configuration;

        /// <summary>
        /// 接続先プロファイルの一覧
        /// </summary>
        private List<ConnectionProfile> _connectionProfiles = new List<ConnectionProfile>();

        /// <summary>
        /// 現在選択中の接続先プロファイル名
        /// </summary>
        private string _activeConnectionProfileName;

        /// <summary>
        /// 接続先プロファイルの選択イベントを抑制するフラグ
        /// </summary>
        private bool _suppressConnectionProfileEvents;

        /// <summary>
        /// ページキャッシュの最大保持数
        /// </summary>
        private const int MaxPageCacheSize = 10;

        /// <summary>
        /// 新しく作成するタブで使用する既定のクエリ文字列
        /// </summary>
        private const string DefaultQueryText = "SELECT\n    *\nFROM\n    c\nWHERE\n    1 = 1";

        /// <summary>
        /// TOP句の自動挿入を除外する句の一覧
        /// </summary>
        private static readonly string[] TopClauseInsertionExclusionClauses =
        {
            // 追加時は除外したい句を 1 行足すだけでよい。
            "OFFSET LIMIT",
            "GROUP BY",
            "DISTINCT"
        };

        /// <summary>
        /// SELECT 句を判定するための基本キーワード
        /// </summary>
        private const string SelectClause = "SELECT";

        /// <summary>
        /// TOP 句付き SELECT を判定するためのキーワード
        /// </summary>
        private const string SelectTopClause = "SELECT TOP";

        /// <summary>
        /// ReadOnly列のインデックスキャッシュ（CellFormatting高速化用）
        /// </summary>
        private HashSet<int> _readOnlyColumnIndices = new HashSet<int>();

        /// <summary>
        /// 現在選択中コンテナのパーティションキー列名キャッシュ
        /// </summary>
        private HashSet<string> _partitionKeyColumnNames = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// ページサイズを取得する
        /// </summary>
        /// <returns>現在設定されているページサイズ</returns>
        private int GetPageSize()
        {
            return (int)numericUpDownPageSize.Value;
        }

        /// <summary>
        /// FormMain クラスのコンストラクタ設定を読み込み、CosmosDBServiceのインスタンスを初期化する
        /// </summary>
        public FormMain()
        {
            InitializeComponent();
            AutoScaleMode = AutoScaleMode.Dpi;

            var iconStream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("CosmosDBClient.Resources.azure-cosmos-db.ico");
            if (iconStream != null)
                this.Icon = new Icon(iconStream);

            _configuration = LoadConfiguration();
            FormClosing += FormMain_FormClosing;
            FormClosed += FormMain_FormClosed;

            SetupDatagridview();
            SetupQueryTabs();
            HookMetadataSelectionEvents();

            _jsonData = new FastColoredTextBox();
            _jsonData.Language = Language.JSON;
            _jsonData.Dock = DockStyle.Fill;
            _jsonData.ImeMode = ImeMode.Hiragana;
            _jsonData.BorderStyle = BorderStyle.Fixed3D;
            _jsonData.BackColor = SystemColors.ButtonFace;
            _jsonData.Font = new Font("Yu Gothic UI", 9);
            _jsonData.TabLength = 4;
            _jsonData.WordWrap = true;
            _jsonData.ShowLineNumbers = false;
            _jsonData.ReadOnly = true;
            _jsonData.TextChangedDelayed += (sender, args) =>
            {
                _jsonData.BeginUpdate();
                // 全範囲を対象にクリアしてから、JSON文字列にスタイル適用
                _jsonData.Range.ClearStyle(_jsonData.SyntaxHighlighter.StringStyle);
                _jsonData.Range.ClearStyle(jsonStringStyle);
                _jsonData.Range.SetStyle(jsonStringStyle, "\".*?\"");
                _jsonData.EndUpdate();
            };

            splitContainer3.Panel1.Controls.Add(_jsonData);

            _useHyperlinkHandler = _configuration.GetValue<bool>("AppSettings:EnableHyperlinkHandler");
            _maxItemCount = _configuration.GetValue<int>("AppSettings:MaxItemCount");
            LoadConnectionProfiles();
            numericUpDownMaxCount.Value = _maxItemCount;

            if (_useHyperlinkHandler)
            {
                _hyperlinkHandler = new HyperlinkHandler();
            }

        }

        /// <summary>
        /// Database / Container 選択に関するイベントを登録する
        /// </summary>
        private void HookMetadataSelectionEvents()
        {
            cmbBoxConnectionProfile.SelectionChangeCommitted += cmbBoxConnectionProfile_SelectionChangeCommitted;
            cmbBoxDatabaseName.SelectionChangeCommitted += cmbBoxDatabaseName_SelectionChangeCommitted;
            cmbBoxDatabaseName.Leave += cmbBoxDatabaseName_Leave;
            cmbBoxContainerName.SelectionChangeCommitted += cmbBoxContainerName_SelectionChangeCommitted;
            cmbBoxContainerName.Leave += cmbBoxContainerName_Leave;
            textBoxConnectionString.Leave += textBoxConnectionString_Leave;
        }

        /// <summary>
        /// 接続先プロファイルを読み込む
        /// </summary>
        private void LoadConnectionProfiles()
        {
            _connectionProfiles = _configuration
                .GetSection("ConnectionProfiles")
                .Get<List<ConnectionProfile>>() ?? new List<ConnectionProfile>();

            _connectionProfiles = _connectionProfiles
                .Where(profile => profile != null && !string.IsNullOrWhiteSpace(profile.Name))
                .ToList();

            if (_connectionProfiles.Count == 0)
            {
                var legacyConnectionString = _configuration.GetValue<string>("AppSettings:ConnectionString");
                if (!string.IsNullOrWhiteSpace(legacyConnectionString))
                {
                    _connectionProfiles.Add(new ConnectionProfile
                    {
                        Name = "Default",
                        ConnectionString = legacyConnectionString,
                        DatabaseName = _configuration.GetValue<string>("AppSettings:DatabaseName"),
                        ContainerName = _configuration.GetValue<string>("AppSettings:ContainerName")
                    });
                }
            }

            var preferredProfileName = _configuration.GetValue<string>("AppSettings:ActiveConnectionProfile");
            _activeConnectionProfileName = _connectionProfiles
                .FirstOrDefault(profile => string.Equals(profile.Name, preferredProfileName, StringComparison.Ordinal))
                ?.Name ?? _connectionProfiles.FirstOrDefault()?.Name;

            BindConnectionProfiles(_activeConnectionProfileName);
            ApplyActiveConnectionProfile();
        }

        /// <summary>
        /// 接続先プロファイルの一覧をコンボボックスへ反映する
        /// </summary>
        private void BindConnectionProfiles(string selectedProfileName)
        {
            _suppressConnectionProfileEvents = true;
            try
            {
                cmbBoxConnectionProfile.Items.Clear();
                foreach (var profile in _connectionProfiles)
                {
                    cmbBoxConnectionProfile.Items.Add(profile);
                }

                var selectedIndex = _connectionProfiles.FindIndex(profile =>
                    string.Equals(profile.Name, selectedProfileName, StringComparison.Ordinal));
                if (selectedIndex >= 0)
                {
                    cmbBoxConnectionProfile.SelectedIndex = selectedIndex;
                }
            }
            finally
            {
                _suppressConnectionProfileEvents = false;
            }
        }

        /// <summary>
        /// 選択中の接続先プロファイルを画面へ反映する
        /// </summary>
        private void ApplyActiveConnectionProfile()
        {
            var profile = _connectionProfiles.FirstOrDefault(item =>
                string.Equals(item.Name, _activeConnectionProfileName, StringComparison.Ordinal));

            // 切替前の参照と一覧を解除し、取得中の結果を無効にする。
            _metadataSelectionVersion++;
            _cosmosDBService = null;
            _suppressMetadataSelectionEvents = true;
            try
            {
                cmbBoxDatabaseName.Items.Clear();
                cmbBoxContainerName.Items.Clear();
                textBoxConnectionString.Text = profile?.ConnectionString ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(profile?.DatabaseName))
                {
                    cmbBoxDatabaseName.Items.Add(profile.DatabaseName);
                    cmbBoxDatabaseName.SelectedItem = profile.DatabaseName;
                }
                else
                {
                    cmbBoxDatabaseName.Text = string.Empty;
                }
                cmbBoxContainerName.Text = profile?.ContainerName ?? string.Empty;
                _pendingDatabaseName = cmbBoxDatabaseName.Text;
                _pendingContainerName = cmbBoxContainerName.Text;
            }
            finally
            {
                _suppressMetadataSelectionEvents = false;
            }

            ClearContainerSettings();
            ClearConnectionResults();
            buttonLoadData.Enabled = !string.IsNullOrWhiteSpace(textBoxConnectionString.Text);

            if (profile != null)
            {
                InitializeDatabaseAndContainerSelections(profile.DatabaseName, profile.ContainerName);
            }
        }

        /// <summary>
        /// 接続先プロファイルの選択変更時に接続先を切り替える
        /// </summary>
        private void cmbBoxConnectionProfile_SelectionChangeCommitted(object sender, EventArgs e)
        {
            if (_suppressConnectionProfileEvents)
            {
                return;
            }

            SaveCurrentProfileMetadata();
            if (cmbBoxConnectionProfile.SelectedItem is ConnectionProfile profile)
            {
                _activeConnectionProfileName = profile.Name;
                ApplyActiveConnectionProfile();
                SaveConnectionProfiles();
            }
        }

        /// <summary>
        /// 接続先プロファイル管理画面を表示する
        /// </summary>
        private void buttonManageProfiles_Click(object sender, EventArgs e)
        {
            SaveCurrentProfileMetadata();

            using var profileForm = new FormConnectionProfiles(_connectionProfiles, _activeConnectionProfileName);
            if (profileForm.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            _connectionProfiles = profileForm.Profiles
                .Select(profile => profile.Clone())
                .ToList();

            _activeConnectionProfileName = profileForm.SelectedProfileName;
            if (string.IsNullOrWhiteSpace(_activeConnectionProfileName) ||
                !_connectionProfiles.Any(profile => string.Equals(profile.Name, _activeConnectionProfileName, StringComparison.Ordinal)))
            {
                _activeConnectionProfileName = _connectionProfiles.FirstOrDefault()?.Name;
            }

            BindConnectionProfiles(_activeConnectionProfileName);
            ApplyActiveConnectionProfile();
            SaveConnectionProfiles();
        }

        /// <summary>
        /// 現在の Database / Container を選択中プロファイルへ反映する
        /// </summary>
        private void SaveCurrentProfileMetadata()
        {
            var profile = _connectionProfiles.FirstOrDefault(item =>
                string.Equals(item.Name, _activeConnectionProfileName, StringComparison.Ordinal));
            if (profile == null)
            {
                return;
            }

            profile.ConnectionString = textBoxConnectionString.Text;
            profile.DatabaseName = cmbBoxDatabaseName.Text;
            profile.ContainerName = cmbBoxContainerName.Text;
        }

        /// <summary>
        /// 接続先プロファイルを設定ファイルへ保存する
        /// </summary>
        private void SaveConnectionProfiles()
        {
            try
            {
                var settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");
                var settings = JObject.Parse(File.ReadAllText(settingsPath));
                settings["ConnectionProfiles"] = JArray.FromObject(_connectionProfiles);

                var appSettings = settings["AppSettings"] as JObject ?? new JObject();
                appSettings["ActiveConnectionProfile"] = _activeConnectionProfileName ?? string.Empty;

                settings["AppSettings"] = appSettings;
                File.WriteAllText(settingsPath, settings.ToString(Formatting.Indented), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Profile Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// フォーム終了時に選択中プロファイルの状態を保存する
        /// </summary>
        private void FormMain_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveCurrentProfileMetadata();
            SaveConnectionProfiles();
        }

        /// <summary>
        /// フォーム終了後に共有クライアントを破棄する
        /// </summary>
        private void FormMain_FormClosed(object sender, FormClosedEventArgs e)
        {
            _metadataSelectionVersion++;
            CosmosDBService.DisposeClients();
        }

        /// <summary>
        /// 切替前の接続先に属する結果とページング状態をクリアする
        /// </summary>
        private void ClearConnectionResults()
        {
            _virtualDataTable = null;
            _originalDataTable = null;
            _columnNames = null;
            dataGridViewResults.DataSource = null;
            dataGridViewResults.Columns.Clear();
            dataGridViewResults.RowCount = 0;
            _readOnlyColumnIndices.Clear();
            ClearModificationMarks();
            _jsonData.Clear();
            ResetPagingState();
            UpdateStatusStrip(0, 0, 0, 0);
            buttonInsert.Enabled = false;
            buttonUpdate.Enabled = false;
            buttonDelete.Enabled = false;
        }

        /// <summary>
        /// 起動時の Database / Container 選択状態を初期化する
        /// </summary>
        /// <param name="databaseName">初期 Database 名</param>
        /// <param name="containerName">初期 Container 名</param>
        private async void InitializeDatabaseAndContainerSelections(string databaseName, string containerName)
        {
            try
            {
                await LoadDatabasesIntoComboBoxAsync(databaseName, containerName);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// ConnectionString 変更後に Database 一覧を再読み込みする
        /// </summary>
        private async void textBoxConnectionString_Leave(object sender, EventArgs e)
        {
            if (_suppressMetadataSelectionEvents)
            {
                return;
            }

            await LoadDatabasesIntoComboBoxAsync(cmbBoxDatabaseName.Text, cmbBoxContainerName.Text);
        }

        /// <summary>
        /// Database 選択変更時に Container 一覧を再読み込みする
        /// </summary>
        private async void cmbBoxDatabaseName_SelectionChangeCommitted(object sender, EventArgs e)
        {
            if (_suppressMetadataSelectionEvents)
            {
                return;
            }

            await LoadContainersIntoComboBoxAsync(cmbBoxDatabaseName.Text);
        }

        /// <summary>
        /// Database を手入力した際に Container 一覧を再読み込みする
        /// </summary>
        private async void cmbBoxDatabaseName_Leave(object sender, EventArgs e)
        {
            if (_suppressMetadataSelectionEvents ||
                string.Equals(_pendingDatabaseName, cmbBoxDatabaseName.Text, StringComparison.Ordinal))
            {
                return;
            }

            await LoadContainersIntoComboBoxAsync(cmbBoxDatabaseName.Text);
        }

        /// <summary>
        /// Container 選択変更時にコンテナ設定を表示する
        /// </summary>
        private async void cmbBoxContainerName_SelectionChangeCommitted(object sender, EventArgs e)
        {
            if (_suppressMetadataSelectionEvents)
            {
                return;
            }

            await ApplySelectedContainerAsync();
        }

        /// <summary>
        /// Container を手入力した際にコンテナ設定を表示する
        /// </summary>
        private async void cmbBoxContainerName_Leave(object sender, EventArgs e)
        {
            if (_suppressMetadataSelectionEvents ||
                string.Equals(_pendingContainerName, cmbBoxContainerName.Text, StringComparison.Ordinal))
            {
                return;
            }

            await ApplySelectedContainerAsync();
        }

        /// <summary>
        /// DataGridView の設定を行う
        /// </summary>
        private void SetupDatagridview()
        {
            dataGridViewResults = new AdvancedDataGridView();
            dataGridViewResults.AllowUserToAddRows = false;
            dataGridViewResults.AllowUserToDeleteRows = false;
            dataGridViewResults.AllowUserToOrderColumns = true;

            // 仮想モードを有効化
            dataGridViewResults.VirtualMode = _virtualModeEnabled;

            DataGridViewCellStyle dataGridViewCellStyle1 = new DataGridViewCellStyle();
            dataGridViewCellStyle1.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle1.BackColor = SystemColors.ActiveCaption;
            dataGridViewCellStyle1.Font = new Font("Yu Gothic UI", 9F);
            dataGridViewCellStyle1.ForeColor = SystemColors.WindowText;
            dataGridViewCellStyle1.SelectionBackColor = SystemColors.Highlight;
            dataGridViewCellStyle1.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle1.WrapMode = DataGridViewTriState.True;
            dataGridViewResults.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle1;
            dataGridViewResults.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridViewResults.Dock = DockStyle.Fill;
            dataGridViewResults.Location = new Point(0, 0);
            dataGridViewResults.Name = "dataGridViewResults";
            DataGridViewCellStyle dataGridViewCellStyle2 = new DataGridViewCellStyle();
            dataGridViewCellStyle2.Alignment = DataGridViewContentAlignment.MiddleCenter;
            dataGridViewCellStyle2.BackColor = SystemColors.ControlDarkDark;
            dataGridViewCellStyle2.Font = new Font("Yu Gothic UI", 9F);
            dataGridViewCellStyle2.ForeColor = SystemColors.WindowText;
            dataGridViewCellStyle2.SelectionBackColor = SystemColors.Highlight;
            dataGridViewCellStyle2.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle2.WrapMode = DataGridViewTriState.True;
            dataGridViewResults.RowHeadersDefaultCellStyle = dataGridViewCellStyle2;
            dataGridViewResults.RowHeadersWidth = 51;
            dataGridViewResults.Size = new Size(1026, 478);
            dataGridViewResults.TabIndex = 19;

            // 仮想モード用のイベントハンドラを追加
            if (_virtualModeEnabled)
            {
                dataGridViewResults.CellValueNeeded += dataGridViewResults_CellValueNeeded;
                dataGridViewResults.CellValuePushed += dataGridViewResults_CellValuePushed;
                dataGridViewResults.RowCount = 0;
            }

            // AdvancedDataGridViewのフィルタとソート関連のイベントを追加
            if (dataGridViewResults is AdvancedDataGridView advancedGrid)
            {
                dataGridViewResults.FilterStringChanged += dataGridViewResults_FilterStringChanged;
                dataGridViewResults.SortStringChanged += dataGridViewResults_SortStringChanged;
            }

            dataGridViewResults.CellClick += dataGridViewResults_CellClick;
            dataGridViewResults.CurrentCellChanged += dataGridViewResults_CurrentCellChanged;
            dataGridViewResults.ColumnHeaderMouseDoubleClick += dataGridViewResults_ColumnHeaderMouseDoubleClick;
            dataGridViewResults.CellFormatting += dataGridViewResults_CellFormatting;
            dataGridViewResults.CellValueChanged += dataGridViewResults_CellValueChanged;
            dataGridViewResults.RowPostPaint += dataGridViewResults_RowPostPaint;
            dataGridViewResults.KeyUp += dataGridViewResults_KeyUp;
            dataGridViewResults.CellMouseClick += dataGridViewResults_CellMouseClick;

            // DoubleBufferedを有効化（ちらつき防止・描画高速化）
            typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(dataGridViewResults, true, null);

            // セル用コンテキストメニューの設定
            SetupCellContextMenu();

            splitContainer2.Panel1.Controls.Add(dataGridViewResults);
        }

        /// <summary>
        /// セル用コンテキストメニューの設定を行う
        /// </summary>
        private void SetupCellContextMenu()
        {
            _cellContextMenu = new ContextMenuStrip();
            _cellContextMenu.Opening += CellContextMenu_Opening;
        }

        /// <summary>
        /// コンテキストメニューが開かれる際の処理
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private void CellContextMenu_Opening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _cellContextMenu.Items.Clear();

            // 右クリックされた位置が有効かチェック
            if (_rightClickedRowIndex < 0 || _rightClickedColumnIndex < 0 ||
                _rightClickedRowIndex >= dataGridViewResults.RowCount ||
                _rightClickedColumnIndex >= dataGridViewResults.ColumnCount)
            {
                e.Cancel = true;
                return;
            }

            // 列名と値を取得
            var columnName = _columnNames[_rightClickedColumnIndex];
            var cellValue = _virtualDataTable.Rows[_rightClickedRowIndex][_rightClickedColumnIndex];
            var displayValue = cellValue?.ToString() ?? string.Empty;

            // 表示用の値を短縮
            if (displayValue.Length > 50)
            {
                displayValue = displayValue.Substring(0, 47) + "...";
            }

            // 列のデータ型を確認
            var columnType = _virtualDataTable.Columns[_rightClickedColumnIndex].DataType;
            var isNumericType = IsNumericValue(cellValue);

            // メニュー項目を作成
            var equalDisplayText = isNumericType
                ? $"Add to WHERE: {columnName} = {displayValue}"
                : $"Add to WHERE: {columnName} = '{displayValue}'";
            var equalMenuItem = new ToolStripMenuItem(equalDisplayText);
            equalMenuItem.Click += (s, args) => AddWhereCondition(columnName, cellValue?.ToString() ?? string.Empty, "=", isNumericType);

            var notEqualDisplayText = isNumericType
                ? $"Add to WHERE: {columnName} != {displayValue}"
                : $"Add to WHERE: {columnName} != '{displayValue}'";
            var notEqualMenuItem = new ToolStripMenuItem(notEqualDisplayText);
            notEqualMenuItem.Click += (s, args) => AddWhereCondition(columnName, cellValue?.ToString() ?? string.Empty, "!=", isNumericType);

            _cellContextMenu.Items.Add(equalMenuItem);
            _cellContextMenu.Items.Add(notEqualMenuItem);

            // 数値型以外の場合のみLIKE条件を追加
            if (!isNumericType)
            {
                var likeMenuItem = new ToolStripMenuItem($"Add to WHERE: {columnName} LIKE '%{displayValue}%'");
                likeMenuItem.Click += (s, args) => AddWhereCondition(columnName, cellValue?.ToString() ?? string.Empty, "LIKE", false);

                var notLikeMenuItem = new ToolStripMenuItem($"Add to WHERE: {columnName} NOT LIKE '%{displayValue}%'");
                notLikeMenuItem.Click += (s, args) => AddWhereCondition(columnName, cellValue?.ToString() ?? string.Empty, "NOT LIKE", false);

                _cellContextMenu.Items.Add(likeMenuItem);
                _cellContextMenu.Items.Add(notLikeMenuItem);
            }
        }

        /// <summary>
        /// データ型が数値型かどうかを判定する
        /// </summary>
        /// <param name="dataType">データ型</param>
        /// <returns>数値型の場合true</returns>
        private bool IsNumericType(Type dataType)
        {
            return dataType == typeof(int) || dataType == typeof(long) || dataType == typeof(short) ||
                   dataType == typeof(decimal) || dataType == typeof(double) || dataType == typeof(float) ||
                   dataType == typeof(byte) || dataType == typeof(sbyte) || dataType == typeof(uint) ||
                   dataType == typeof(ulong) || dataType == typeof(ushort);
        }

        /// <summary>
        /// 値の内容が数値かどうかを判定する
        /// </summary>
        /// <param name="value">値</param>
        /// <returns>数値の場合true</returns>
        private bool IsNumericValue(object value)
        {
            if (value == null) return false;

            // データ型が数値型の場合
            if (IsNumericType(value.GetType())) return true;

            // 文字列の場合、内容が数値かどうかを判定
            var stringValue = value.ToString();
            if (HasSignificantLeadingZeros(stringValue)) return false;

            return double.TryParse(stringValue, out _);
        }

        /// <summary>
        /// 先頭ゼロを持つ数値風文字列は識別子として扱い、数値変換しない
        /// </summary>
        /// <param name="value">判定対象の文字列</param>
        /// <returns>先頭ゼロを保持すべき文字列の場合は true</returns>
        private bool HasSignificantLeadingZeros(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            var startIndex = value[0] == '-' || value[0] == '+' ? 1 : 0;
            if (value.Length - startIndex <= 1)
            {
                return false;
            }

            return value[startIndex] == '0' && char.IsDigit(value[startIndex + 1]);
        }

        /// <summary>
        /// クエリタブの設定を行う
        /// </summary>
        private void SetupQueryTabs()
        {
            _queryTabControl = new TabControl();
            _queryTabControl.Dock = DockStyle.Fill;
            _queryTabControl.Alignment = TabAlignment.Top;
            _queryTabControl.HotTrack = true;
            _queryTabControl.DrawMode = TabDrawMode.OwnerDrawFixed;

            // タブの描画イベントを追加（アクティブなタブを強調表示）
            _queryTabControl.DrawItem += QueryTabControl_DrawItem;

            // ダブルクリックで新しいタブを追加
            _queryTabControl.DoubleClick += (sender, e) => AddNewQueryTab();

            // キーボードイベントの処理
            _queryTabControl.KeyDown += QueryTabControl_KeyDown;

            // タブ選択変更時の再描画
            _queryTabControl.SelectedIndexChanged += (sender, e) => _queryTabControl.Invalidate();

            // 右クリックメニューを追加
            var contextMenu = new ContextMenuStrip();
            var addTabMenuItem = new ToolStripMenuItem("Add New Tab (Ctrl+T)");
            var closeTabMenuItem = new ToolStripMenuItem("Close Tab (Ctrl+W)");
            var closeAllTabsMenuItem = new ToolStripMenuItem("Close All Tabs");
            var renameTabMenuItem = new ToolStripMenuItem("Rename Tab (F2)");

            addTabMenuItem.Click += (sender, e) => AddNewQueryTab();
            closeTabMenuItem.Click += (sender, e) => CloseCurrentTab();
            closeAllTabsMenuItem.Click += (sender, e) => CloseAllTabs();
            renameTabMenuItem.Click += (sender, e) => RenameCurrentTab();

            contextMenu.Items.AddRange(new ToolStripItem[] {
                addTabMenuItem,
                new ToolStripSeparator(),
                closeTabMenuItem,
                closeAllTabsMenuItem,
                new ToolStripSeparator(),
                renameTabMenuItem
            });
            _queryTabControl.ContextMenuStrip = contextMenu;

            panel1.Controls.Add(_queryTabControl);

            InitializeDefaultQueryTabs();
        }

        /// <summary>
        /// 既定のクエリタブを再作成する
        /// </summary>
        private void InitializeDefaultQueryTabs()
        {
            _queryTabControl.TabPages.Clear();

            var tabs = _configuration.GetSection("QueryTabs").GetChildren();
            foreach (var tab in tabs)
            {
                var tabName = tab["TabName"] ?? string.Empty;
                var query = tab["Query"] ?? string.Empty;
                if (!string.IsNullOrEmpty(tabName))
                    AddNewQueryTab(tabName, query);
            }

            if (_queryTabControl.TabPages.Count > 0)
            {
                _queryTabControl.SelectedIndex = 0;
            }
        }

        /// <summary>
        /// クエリタブコントロールのキーボードイベントを処理
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">キーイベントデータ</param>
        private void QueryTabControl_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.T)
            {
                // Ctrl+T: 新しいタブを追加
                AddNewQueryTab();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.W)
            {
                // Ctrl+W: 現在のタブを閉じる
                CloseCurrentTab();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F2)
            {
                // F2: タブ名を変更
                RenameCurrentTab();
                e.Handled = true;
            }
        }

        /// <summary>
        /// タブのカスタム描画処理（アクティブなタブを強調表示）
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">描画イベントデータ</param>
        private void QueryTabControl_DrawItem(object sender, DrawItemEventArgs e)
        {
            var tabControl = sender as TabControl;
            var tabPage = tabControl.TabPages[e.Index];
            var tabRect = tabControl.GetTabRect(e.Index);

            // アクティブなタブかどうか判定
            bool isSelected = (e.Index == tabControl.SelectedIndex);

            // 標準的なWindows Formsのテーマに合わせた色設定
            var backColor = isSelected ? SystemColors.Window : SystemColors.Control;
            var textColor = isSelected ? SystemColors.WindowText : SystemColors.ControlText;
            var borderColor = SystemColors.ControlDark;

            // 背景を描画
            using (var brush = new SolidBrush(backColor))
            {
                e.Graphics.FillRectangle(brush, tabRect);
            }

            // 境界線を描画（Windowsの標準的なスタイル）
            using (var pen = new Pen(borderColor))
            {
                // 上と左右の境界線
                e.Graphics.DrawLine(pen, tabRect.Left, tabRect.Bottom, tabRect.Left, tabRect.Top + 2);
                e.Graphics.DrawLine(pen, tabRect.Left, tabRect.Top + 2, tabRect.Left + 2, tabRect.Top);
                e.Graphics.DrawLine(pen, tabRect.Left + 2, tabRect.Top, tabRect.Right - 3, tabRect.Top);
                e.Graphics.DrawLine(pen, tabRect.Right - 3, tabRect.Top, tabRect.Right - 1, tabRect.Top + 2);
                e.Graphics.DrawLine(pen, tabRect.Right - 1, tabRect.Top + 2, tabRect.Right - 1, tabRect.Bottom);

                // 非アクティブタブのみ下線を描画
                if (!isSelected)
                {
                    e.Graphics.DrawLine(pen, tabRect.Left, tabRect.Bottom - 1, tabRect.Right - 1, tabRect.Bottom - 1);
                }
            }

            // アクティブなタブの強調効果（内側の明るいハイライト）
            if (isSelected)
            {
                using (var pen = new Pen(SystemColors.ControlLightLight))
                {
                    e.Graphics.DrawLine(pen, tabRect.Left + 1, tabRect.Bottom - 1, tabRect.Left + 1, tabRect.Top + 3);
                    e.Graphics.DrawLine(pen, tabRect.Left + 1, tabRect.Top + 3, tabRect.Left + 3, tabRect.Top + 1);
                    e.Graphics.DrawLine(pen, tabRect.Left + 3, tabRect.Top + 1, tabRect.Right - 4, tabRect.Top + 1);
                }
            }

            // テキストを描画
            var textFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            var font = tabControl.Font;

            // アクティブタブは若干太字で
            if (isSelected)
            {
                font = new Font(tabControl.Font, FontStyle.Bold);
            }

            TextRenderer.DrawText(e.Graphics, tabPage.Text, font, tabRect, textColor, textFlags);

            // フォントをクリーンアップ
            if (isSelected && font != tabControl.Font)
            {
                font.Dispose();
            }
        }

        /// <summary>
        /// 新しいクエリタブを追加する
        /// </summary>
        /// <param name="tabName">タブ名（省略時は自動生成）</param>
        /// <param name="initialQuery">初期クエリ（省略時はデフォルトクエリ）</param>
        private void AddNewQueryTab(string tabName = null, string initialQuery = null)
        {
            if (tabName == null)
            {
                tabName = $"Query {_queryTabControl.TabPages.Count + 1}";
            }

            if (initialQuery == null)
            {
                initialQuery = DefaultQueryText;
            }

            var tabPage = new TabPage(tabName);

            var textBoxQuery = new FastColoredTextBox();
            textBoxQuery.Language = Language.SQL;
            textBoxQuery.Dock = DockStyle.Fill;
            textBoxQuery.ImeMode = ImeMode.Hiragana;
            textBoxQuery.BorderStyle = BorderStyle.Fixed3D;
            textBoxQuery.Text = initialQuery;
            textBoxQuery.TabLength = 4;
            textBoxQuery.WordWrap = false;
            textBoxQuery.ShowLineNumbers = true;
            textBoxQuery.Font = new Font("Yu Gothic UI", 9);

            tabPage.Controls.Add(textBoxQuery);
            _queryTabControl.TabPages.Add(tabPage);
            _queryTabControl.SelectedTab = tabPage;
        }

        /// <summary>
        /// 現在のタブを閉じる
        /// </summary>
        private void CloseCurrentTab()
        {
            if (_queryTabControl.TabPages.Count <= 1)
            {
                MessageBox.Show("At least one tab is required.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var selectedTab = _queryTabControl.SelectedTab;
            if (selectedTab != null)
            {
                _queryTabControl.TabPages.Remove(selectedTab);
            }
        }

        /// <summary>
        /// すべてのタブを閉じて初期状態に戻す
        /// </summary>
        private void CloseAllTabs()
        {
            InitializeDefaultQueryTabs();
        }

        /// <summary>
        /// 現在のタブ名を変更する
        /// </summary>
        private void RenameCurrentTab()
        {
            var selectedTab = _queryTabControl.SelectedTab;
            if (selectedTab == null) return;

            using (var inputForm = new Form())
            {
                inputForm.Text = "Rename Tab";
                inputForm.Size = new Size(300, 120);
                inputForm.StartPosition = FormStartPosition.CenterParent;
                inputForm.FormBorderStyle = FormBorderStyle.FixedDialog;
                inputForm.MaximizeBox = false;
                inputForm.MinimizeBox = false;

                var textBox = new TextBox
                {
                    Text = selectedTab.Text,
                    Location = new Point(20, 20),
                    Size = new Size(240, 20)
                };

                var okButton = new Button
                {
                    Text = "OK",
                    DialogResult = DialogResult.OK,
                    Location = new Point(110, 50),
                    Size = new Size(75, 23)
                };

                var cancelButton = new Button
                {
                    Text = "Cancel",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(190, 50),
                    Size = new Size(75, 23)
                };

                inputForm.Controls.AddRange(new Control[] { textBox, okButton, cancelButton });
                inputForm.AcceptButton = okButton;
                inputForm.CancelButton = cancelButton;

                if (inputForm.ShowDialog() == DialogResult.OK && !string.IsNullOrWhiteSpace(textBox.Text))
                {
                    selectedTab.Text = textBox.Text;
                }
            }
        }

        /// <summary>
        /// 現在選択されているクエリテキストを取得する
        /// </summary>
        /// <returns>現在選択されているタブのクエリテキスト</returns>
        private string GetCurrentQueryText()
        {
            var selectedTab = _queryTabControl.SelectedTab;
            if (selectedTab?.Controls[0] is FastColoredTextBox textBox)
            {
                return textBox.Text;
            }
            return "SELECT * FROM c";
        }

        /// <summary>
        /// AdvancedDataGridViewのフィルタリングイベントハンドラ
        /// </summary>
        /// <summary>
        /// 現在のフィルタ文字列とソート文字列を _originalDataTable に適用して _virtualDataTable を更新する
        /// </summary>
        private void ApplySortAndFilter()
        {
            if (_originalDataTable == null) return;

            try
            {
                var filterString = dataGridViewResults.FilterString;
                var sortString = dataGridViewResults.SortString;

                // フィルタを適用
                DataTable baseTable;
                if (string.IsNullOrEmpty(filterString))
                {
                    baseTable = _originalDataTable;
                }
                else
                {
                    var filteredRows = _originalDataTable.Select(filterString);
                    baseTable = _originalDataTable.Clone();
                    foreach (var row in filteredRows)
                        baseTable.ImportRow(row);
                }

                // ソートを適用
                if (string.IsNullOrEmpty(sortString))
                {
                    _virtualDataTable = baseTable;
                }
                else
                {
                    baseTable.DefaultView.Sort = sortString;
                    _virtualDataTable = baseTable.DefaultView.ToTable();
                }

                dataGridViewResults.RowCount = _virtualDataTable.Rows.Count;
                dataGridViewResults.Invalidate();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ApplySortAndFilter error: {ex.Message}");
            }
        }

        /// <summary>
        /// AdvancedDataGridViewのフィルタ変更イベントハンドラ
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">フィルタ変更イベントデータ</param>
        private void dataGridViewResults_FilterStringChanged(object sender, AdvancedDataGridView.FilterEventArgs e)
        {
            if (_virtualModeEnabled && _originalDataTable != null)
            {
                ApplySortAndFilter();
            }
        }

        /// <summary>
        /// AdvancedDataGridViewの並べ替えイベントハンドラ
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">並べ替えイベントデータ</param>
        private void dataGridViewResults_SortStringChanged(object sender, AdvancedDataGridView.SortEventArgs e)
        {
            if (_virtualModeEnabled && _originalDataTable != null)
            {
                ApplySortAndFilter();
            }
        }

        /// <summary>
        /// 設定ファイルと環境変数からアプリケーション設定を読み込む
        /// </summary>
        /// <returns>設定情報を含む IConfigurationRoot オブジェクト</returns>
        private IConfigurationRoot LoadConfiguration()
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .AddEnvironmentVariables()
                .Build();

            return configuration;
        }

        /// <summary>
        /// ボタンクリック時にデータをロードし、DataGridView に表示する
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private async void buttonLoadData_Click(object sender, EventArgs e)
        {
            await LoadDataAsync();
        }

        /// <summary>
        /// 現在の検索条件でデータをロードし、DataGridView に表示する（ページングモードや大量データの読み込み方法も検索時と同じ）
        /// </summary>
        /// <returns>読み込み処理の完了を表す Task</returns>
        private async Task LoadDataAsync()
        {
            var cancellationToken = CancellationToken.None;
            try
            {
                buttonDelete.Enabled = true;
                buttonUpdate.Enabled = true;

                // ページング状態をリセット
                _pageCache.Clear();
                _pageContinuationTokens.Clear();
                _pageRequestCharges.Clear();
                _pageElapsedTimes.Clear();
                _pageCosmosLatencies.Clear();
                _pageQueryMetrics.Clear();
                _currentPageIndex = 0;
                _totalFetchedDocuments = 0;

                // 最大行数が1ページの行数を超える場合のみ、ページングを使用する
                _isPagingMode = checkBoxPagingMode.Checked && GetMaxItemCount() > GetPageSize();
                UpdatePagingButtons();

                // 大量データの場合は進捗表示を行う
                ShowProgressUI(true, "Loading data...");
                cancellationToken = OperationCancellationToken;

                var connectionString = textBoxConnectionString.Text;
                var databaseName = cmbBoxDatabaseName.Text;
                var containerName = cmbBoxContainerName.Text;
                _cosmosDBService = await Task.Run(() => new CosmosDBService(connectionString, databaseName, containerName));

                if (_isPagingMode)
                {
                    // ページングモードの場合
                    var query = BuildQuery(GetCurrentQueryText(), GetMaxItemCount());
                    var result = await _cosmosDBService.FetchDataPageAsync(query, GetPageSize(), currentPageNumber: 1, cancellationToken: cancellationToken);

                    // 最初のページをキャッシュに追加（サイズ制限付き）
                    AddToPageCache(result.Data.Copy());
                    _pageContinuationTokens.Add(result.ContinuationToken);
                    _pageRequestCharges.Add(result.TotalRequestCharge);
                    _pageElapsedTimes.Add(result.ElapsedMilliseconds);
                    _pageCosmosLatencies.Add(result.CosmosLatencyMilliseconds);
                    _pageQueryMetrics.Add(result.QueryMetricsPerPartition);
                    _totalFetchedDocuments = result.DocumentCount;

                    // データを表示
                    await UpdateGridWithPageData(result);

                    // ボタンの状態を更新
                    UpdatePagingButtons();

                    UpdateStatusStrip(result.TotalRequestCharge, result.DocumentCount, result.PageCount, result.ElapsedMilliseconds, result.CosmosLatencyMilliseconds);
                }
                else if (_virtualModeEnabled && GetMaxItemCount() > 1000)
                {
                    // 大量データの場合はバッファリングを使用
                    await UpdateVirtualDataGridView(BuildQuery(GetCurrentQueryText(), GetMaxItemCount()), 1000, cancellationToken);
                }
                else
                {
                    // 通常の更新処理
                    await UpdateDatagridView(cancellationToken);
                }

                await DisplayContainerSettingsAsync();
                UpdateDetailsPane();

                ResizeRowHeader();

                buttonInsert.Enabled = true;

                // メモリ最適化
                OptimizeMemoryUsage();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                ShowCanceledEmptyResults();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
            finally
            {
                ShowProgressUI(false);
            }
        }

        /// <summary>
        /// 進捗表示用UIの表示/非表示を切り替える
        /// </summary>
        /// <param name="show">進捗表示を有効にする場合は true</param>
        /// <param name="message">表示するメッセージ</param>
        private void ShowProgressUI(bool show, string message = "")
        {
            if (show)
            {
                if (_activeOperations++ == 0)
                {
                    // 操作開始時の選択を固定し、先行する一覧取得を無効にする。
                    _metadataSelectionVersion++;
                    _pendingDatabaseName = cmbBoxDatabaseName.Text;
                    _pendingContainerName = cmbBoxContainerName.Text;
                    _restoreInsertEnabled = buttonInsert.Enabled;
                    _restoreUpdateEnabled = buttonUpdate.Enabled;
                    _restoreDeleteEnabled = buttonDelete.Enabled;

                    // 処理単位のキャンセル通知を用意し、ステータスバーの Cancel ボタンを表示する
                    _operationCancellation = new CancellationTokenSource();
                    toolStripButtonCancel.Enabled = true;
                    toolStripButtonCancel.Visible = true;
                }
            }
            else if (_activeOperations > 0)
            {
                _activeOperations--;
                if (_activeOperations == 0)
                {
                    // 処理がすべて終わったらキャンセル通知を破棄し、Cancel ボタンを隠す
                    _operationCancellation = null;
                    toolStripButtonCancel.Visible = false;
                }
            }

            var isBusy = _activeOperations > 0;
            cmbBoxConnectionProfile.Enabled = !isBusy;
            buttonManageProfiles.Enabled = !isBusy;
            cmbBoxDatabaseName.Enabled = !isBusy;
            cmbBoxContainerName.Enabled = !isBusy;
            buttonLoadData.Enabled = !isBusy && !string.IsNullOrWhiteSpace(textBoxConnectionString.Text);
            if (isBusy)
            {
                // ページ移動や別の書込みが進行中の処理を追い越さないようにする。
                _restoreInsertEnabled |= buttonInsert.Enabled;
                _restoreUpdateEnabled |= buttonUpdate.Enabled;
                _restoreDeleteEnabled |= buttonDelete.Enabled;
                buttonInsert.Enabled = false;
                buttonUpdate.Enabled = false;
                buttonDelete.Enabled = false;
                buttonPrevPage.Enabled = false;
                buttonNextPage.Enabled = false;
            }
            else
            {
                buttonInsert.Enabled |= _restoreInsertEnabled;
                buttonUpdate.Enabled |= _restoreUpdateEnabled;
                buttonDelete.Enabled |= _restoreDeleteEnabled;
                UpdatePagingButtons();
            }

            // ステータスバーに進捗を表示
            if (show)
            {
                toolStripStatusLabel1.Text = message;
                Cursor = Cursors.WaitCursor;
            }
            else if (!isBusy)
            {
                // RU等のステータス情報が既に設定されている場合は上書きしない
                Cursor = Cursors.Default;
            }
        }

        /// <summary>
        /// 実行中の処理のキャンセル通知を取得する（処理中でなければキャンセルされない通知）
        /// </summary>
        private CancellationToken OperationCancellationToken => _operationCancellation?.Token ?? CancellationToken.None;

        /// <summary>
        /// 実行中の処理がキャンセル済みの場合、後続の処理（削除後の再取得など）を個別にキャンセルできるよう新しいキャンセル通知へ切り替える
        /// </summary>
        private void RenewOperationCancellationIfCanceled()
        {
            if (_operationCancellation != null && _operationCancellation.IsCancellationRequested)
            {
                _operationCancellation = new CancellationTokenSource();
                toolStripButtonCancel.Enabled = true;
            }
        }

        /// <summary>
        /// 検索結果の取得がキャンセルされたとき、途中までの結果を残さないようグリッドを空にする
        /// </summary>
        private void ShowCanceledEmptyResults()
        {
            ClearConnectionResults();
            toolStripStatusLabel1.Text = "Canceled.";
        }

        /// <summary>
        /// 進捗状況を更新する
        /// </summary>
        /// <param name="message">表示する進捗メッセージ</param>
        private void UpdateProgressUI(string message)
        {
            toolStripStatusLabel1.Text = message;
        }

        /// <summary>
        /// 大量データ処理時のメモリ使用状況を最適化
        /// </summary>
        private void OptimizeMemoryUsage()
        {
            // .NETのGCに最適化を委ねる（明示的なGC.Collect()はパフォーマンスを低下させるため使用しない）
            // 以前のデータテーブルへの参照を解放するのみ
            if (_originalDataTable != null && _virtualDataTable != null && !ReferenceEquals(_originalDataTable, _virtualDataTable))
            {
                // フィルタリング中でなければオリジナルデータテーブルの参照を保持しない
            }
        }

        /// <summary>
        /// バッファリングを活用した仮想モードの更新処理
        /// </summary>
        /// <param name="query">実行するクエリ文字列</param>
        /// <param name="batchSize">1 回の取得で読み込む件数</param>
        /// <param name="cancellationToken">キャンセル通知（キャンセル時は OperationCanceledException を送出する）</param>
        /// <returns>グリッド更新処理の完了を表す Task</returns>
        private async Task UpdateVirtualDataGridView(string query, int batchSize = 1000, CancellationToken cancellationToken = default)
        {
            var stopwatch = new Stopwatch();
            stopwatch.Start();

            try
            {
                // 新しいデータテーブルを作成
                var newDataTable = new DataTable();
                var totalItems = 0;
                var totalRequestCharge = 0.0;
                var batchCount = 0;
                var queryMetricsPerPartition = new List<QueryMetricsPerPartitionRecord>();

                // バッチ処理によるデータ取得
                var queryDefinition = new QueryDefinition(query);
                var queryResultSetIterator = _cosmosDBService.CosmosContainer.GetItemQueryIterator<dynamic>(
                    queryDefinition, requestOptions: new QueryRequestOptions { MaxItemCount = batchSize });

                while (queryResultSetIterator.HasMoreResults)
                {
                    var currentResultSet = await queryResultSetIterator.ReadNextAsync(cancellationToken);
                    batchCount++;
                    totalRequestCharge += currentResultSet.RequestCharge;
                    totalItems += currentResultSet.Count;
                    queryMetricsPerPartition.AddRange(_cosmosDBService.GetQueryMetricsPerPartitionRecords(currentResultSet.Diagnostics));

                    // 進捗状況の更新
                    UpdateProgressUI($"Loading batch {batchCount}, items: {totalItems}...");

                    // バッチごとのデータをDataTableに追加
                    foreach (var item in currentResultSet)
                    {
                        var token = JToken.Parse(item.ToString());
                        var jsonObject = token as JObject
                            ?? new JObject(new JProperty("$1", token));
                        AddRowToDataTable(jsonObject, newDataTable);
                    }

                    // 一定間隔でUIスレッドに制御を返し応答性を維持
                    if (batchCount % 5 == 0)
                    {
                        await Task.Delay(1);
                    }
                }

                // カラムの並び替えを実施する（システムカラムを末尾に移動）
                var pkPaths = await _cosmosDBService.GetPartitionKeyPathsAsync();
                _cosmosDBService.MoveSystemColumnsToEnd(newDataTable, pkPaths);
                newDataTable = _cosmosDBService.ConvertNumericColumns(newDataTable);

                // 読み込み完了したデータで更新
                _originalDataTable = newDataTable;
                _virtualDataTable = newDataTable;

                ClearModificationMarks();

                // レイアウト計算を一時停止して描画を高速化
                dataGridViewResults.SuspendLayout();
                try
                {
                    // カラム情報の設定
                    dataGridViewResults.Columns.Clear();
                    _columnNames = new List<string>();

                    foreach (DataColumn column in _virtualDataTable.Columns)
                    {
                        _columnNames.Add(column.ColumnName);
                        var col = new DataGridViewTextBoxColumn
                        {
                            Name = column.ColumnName,
                            HeaderText = column.ColumnName,
                            DataPropertyName = column.ColumnName
                        };
                        dataGridViewResults.Columns.Add(col);
                    }

                    // 読み取り専用列の設定
                    await SetReadOnlyColumnsForVirtualMode();

                    // 行数を設定
                    dataGridViewResults.RowCount = _virtualDataTable.Rows.Count;
                }
                finally
                {
                    dataGridViewResults.ResumeLayout(true);
                }

                // ステータス更新
                stopwatch.Stop();
                _currentQueryMetrics = queryMetricsPerPartition;
                UpdateStatusStrip(totalRequestCharge, totalItems, batchCount, stopwatch.ElapsedMilliseconds);
                UpdateDetailsPane();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // キャンセルはエラー表示せず、呼び出し元へ伝える
                stopwatch.Stop();
                throw;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
                stopwatch.Stop();
            }
        }

        /// <summary>
        /// JSONオブジェクトからデータテーブルに行を追加する
        /// </summary>
        /// <param name="jsonObject">JSONオブジェクト</param>
        /// <param name="dataTable">データテーブル</param>
        private void AddRowToDataTable(JObject jsonObject, DataTable dataTable)
        {
            var row = dataTable.NewRow();
            var jstTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time");

            foreach (var property in jsonObject.Properties())
            {
                // カラムが存在するか確認
                if (!dataTable.Columns.Contains(property.Name))
                {
                    // 存在しないカラムは動的に追加
                    dataTable.Columns.Add(property.Name, typeof(string));
                }

                // 日付項目をJSTに変換してフォーマット
                if (DateTime.TryParse(property.Value?.ToString(), out var dateValue))
                {
                    var jstDate = TimeZoneInfo.ConvertTimeFromUtc(dateValue.ToUniversalTime(), jstTimeZone);
                    row[property.Name] = jstDate.ToString("yyyy-MM-ddTHH:mm:ss"); // タイムゾーン情報なし
                }
                else
                {
                    // 新しいカラムに値を設定
                    row[property.Name] = property.Value ?? string.Empty;
                }
            }

            // 行をDataTableに追加
            dataTable.Rows.Add(row);
        }

        /// <summary>
        /// 行ヘッダーのサイズを調整
        /// </summary>
        private void ResizeRowHeader()
        {
            using (Graphics g = dataGridViewResults.CreateGraphics())
            {
                // テキストの幅を計算
                var size = g.MeasureString(dataGridViewResults.RowCount.ToString(), dataGridViewResults.Font);

                // 最大幅を保持
                var maxRowHeaderWidth = (int)size.Width + 20;

                // 計算した最大幅を RowHeadersWidth に設定
                dataGridViewResults.RowHeadersWidth = maxRowHeaderWidth;
            }
        }

        /// <summary>
        /// Cosmos DB からデータを取得し、DataGridView に表示する
        /// </summary>
        /// <param name="cancellationToken">キャンセル通知（キャンセル時は OperationCanceledException を送出する）</param>
        /// <returns>非同期の Task</returns>
        private async Task UpdateDatagridView(CancellationToken cancellationToken = default)
        {
            var query = BuildQuery(GetCurrentQueryText(), GetMaxItemCount());
            var result = await _cosmosDBService.FetchDataWithStatusAsync(query, GetMaxItemCount(), cancellationToken);
            _currentQueryMetrics = result.QueryMetricsPerPartition;

            if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
            {
                MessageBox.Show(
                    $"Query execution failed.\n\nQuery:\n{result.ExecutedQuery}\n\nError:\n{result.ErrorMessage}",
                    "Query Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            dataGridViewResults.SuspendLayout();
            try
            {
                if (_virtualModeEnabled)
                {
                    // 仮想モードの場合、DataTableを内部に保持して手動で管理
                    _originalDataTable = result.Data;
                    _virtualDataTable = result.Data;

                    ClearModificationMarks();

                    // カラム情報の設定
                    dataGridViewResults.Columns.Clear();
                    _columnNames = new List<string>();

                    foreach (DataColumn column in _virtualDataTable.Columns)
                    {
                        _columnNames.Add(column.ColumnName);
                        var col = new DataGridViewTextBoxColumn
                        {
                            Name = column.ColumnName,
                            HeaderText = column.ColumnName,
                            DataPropertyName = column.ColumnName
                        };
                        dataGridViewResults.Columns.Add(col);
                    }

                    // 行数を設定
                    dataGridViewResults.RowCount = _virtualDataTable.Rows.Count;

                    // 読み取り専用列の設定
                    await SetReadOnlyColumnsForVirtualMode();
                }
                else
                {
                    // 通常モードの場合は従来通りDataSourceを使用
                    dataGridViewResults.DataSource = null;
                    SetReadOnlyColumns(result.Data);
                    dataGridViewResults.DataSource = result.Data;

                    ClearModificationMarks();
                }
            }
            finally
            {
                dataGridViewResults.ResumeLayout(true);
            }

            UpdateStatusStrip(result.TotalRequestCharge, result.DocumentCount, result.PageCount, result.ElapsedMilliseconds, result.CosmosLatencyMilliseconds);
            UpdateDetailsPane();
        }

        /// <summary>
        /// 仮想モード時のセル値取得イベントハンドラ
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">セル値要求イベントデータ</param>
        private void dataGridViewResults_CellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            var dt = _virtualDataTable;
            if (dt == null) return;

            var rowIndex = e.RowIndex;
            var colIndex = e.ColumnIndex;

            // 範囲チェックで例外を回避（try-catch のオーバーヘッドを削減）
            if (rowIndex >= dt.Rows.Count || colIndex >= dt.Columns.Count) return;

            // 列インデックスを直接使用（列名ルックアップを回避）
            e.Value = dt.Rows[rowIndex][colIndex];
        }

        /// <summary>
        /// 仮想モード時のセル値変更イベントハンドラ
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">セル値変更イベントデータ</param>
        private void dataGridViewResults_CellValuePushed(object sender, DataGridViewCellValueEventArgs e)
        {
            if (_virtualDataTable != null && e.RowIndex < _virtualDataTable.Rows.Count && e.ColumnIndex < _columnNames.Count)
            {
                try
                {
                    string columnName = _columnNames[e.ColumnIndex];

                    object originalValue = _virtualDataTable.Rows[e.RowIndex][columnName];
                    bool valueChanged = !object.Equals(originalValue, e.Value);

                    var column = _virtualDataTable.Columns[columnName];
                    object typedValue = e.Value;

                    // DBNull対応
                    if (e.Value == null || string.IsNullOrEmpty(e.Value.ToString()))
                    {
                        typedValue = DBNull.Value;
                    }
                    else if (column.DataType == typeof(int) && int.TryParse(e.Value.ToString(), out int intValue))
                    {
                        typedValue = intValue;
                    }
                    else if (column.DataType == typeof(decimal) && decimal.TryParse(e.Value.ToString(), out decimal decimalValue))
                    {
                        typedValue = decimalValue;
                    }

                    _virtualDataTable.Rows[e.RowIndex][columnName] = typedValue;

                    if (valueChanged)
                    {
                        _modifiedCells.Add((e.RowIndex, e.ColumnIndex));
                        _modifiedRows.Add(e.RowIndex);
                    }

                    if (!_virtualDataTable.Rows[e.RowIndex].RowState.HasFlag(DataRowState.Modified))
                    {
                        _virtualDataTable.Rows[e.RowIndex].SetModified();
                    }

                    // セルのスタイル更新（InvalidateRowのみで行全体を再描画）
                    dataGridViewResults.InvalidateRow(e.RowIndex);

                    // 重要な列（id, パーティションキーなど）が変更された場合の処理
                    if (columnName == "id" || IsPartitionKeyColumn(columnName))
                    {
                        // 重要な値の変更を通知する場合はここで実装
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"CellValuePushed error: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 指定された列名がパーティションキーの列かどうかをチェック
        /// </summary>
        /// <param name="columnName">判定対象の列名</param>
        /// <returns>パーティションキー列の場合は true</returns>
        private bool IsPartitionKeyColumn(string columnName)
        {
            return _partitionKeyColumnNames.Contains(columnName);
        }

        /// <summary>
        /// セルと行の変更マークをクリアする
        /// </summary>
        private void ClearModificationMarks()
        {
            _modifiedCells.Clear();
            _modifiedRows.Clear();
        }

        /// <summary>
        /// 通常モード時のセル値変更イベントハンドラ
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">セル値変更イベントデータ</param>
        private void dataGridViewResults_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && !_virtualModeEnabled)
            {
                _modifiedCells.Add((e.RowIndex, e.ColumnIndex));
                _modifiedRows.Add(e.RowIndex);

                // InvalidateRowのみで行全体を再描画（InvalidateCellとの重複呼び出しを回避）
                dataGridViewResults.InvalidateRow(e.RowIndex);
            }
        }

        /// <summary>
        /// 仮想モード時の読み取り専用列設定
        /// </summary>
        /// <returns>読み取り専用列設定処理の完了を表す Task</returns>
        private async Task SetReadOnlyColumnsForVirtualMode()
        {
            try
            {
                var containerProperties = await _cosmosDBService.GetContainerPropertiesAsync();
                var partitionKeyPaths = containerProperties.PartitionKeyPaths.Select(p => p.Trim('/')).ToArray();
                _partitionKeyColumnNames = new HashSet<string>(partitionKeyPaths, StringComparer.Ordinal);
                var readOnlyColumns = _cosmosDBService.systemColumns.Concat(partitionKeyPaths).ToArray();

                // 読み取り専用セルの書式用のスタイルを一度だけ作成
                var readOnlyStyle = new DataGridViewCellStyle
                {
                    BackColor = System.Drawing.Color.DarkGray,
                    ForeColor = System.Drawing.Color.White
                };

                // ReadOnlyColumnsハッシュセットを作成（Contains検索を高速化）
                var readOnlyColumnSet = new HashSet<string>(readOnlyColumns);

                foreach (DataGridViewColumn column in dataGridViewResults.Columns)
                {
                    if (readOnlyColumnSet.Contains(column.Name))
                    {
                        column.ReadOnly = true;
                        column.DefaultCellStyle = readOnlyStyle;
                        column.HeaderCell.Style.BackColor = System.Drawing.Color.DarkGray;
                        column.HeaderCell.Style.ForeColor = System.Drawing.Color.White;
                    }
                }

                // ReadOnly列のインデックスをキャッシュ（CellFormatting高速化用）
                _readOnlyColumnIndices.Clear();
                foreach (DataGridViewColumn column in dataGridViewResults.Columns)
                {
                    if (column.ReadOnly)
                    {
                        _readOnlyColumnIndices.Add(column.Index);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
        }

        /// <summary>
        /// 仮想モード時のDataGridViewのセルがクリックされた際の処理
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">セルクリックイベントデータ</param>
        private void dataGridViewResults_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }

            UpdateFocusedCellDetails(e.RowIndex, e.ColumnIndex);
        }

        /// <summary>
        /// 列ヘッダーをダブルクリックした列だけ、ヘッダーまたはセル値に合わせて自動調整する
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">列ヘッダーのマウスイベントデータ</param>
        private void dataGridViewResults_ColumnHeaderMouseDoubleClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.ColumnIndex >= 0 && e.ColumnIndex < dataGridViewResults.ColumnCount)
            {
                dataGridViewResults.AutoResizeColumn(e.ColumnIndex, DataGridViewAutoSizeColumnMode.AllCells);
            }
        }

        /// <summary>
        /// DataGridView のフォーカスセル変更時に、選択行のJSONとフッターのセル値を更新する
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private void dataGridViewResults_CurrentCellChanged(object sender, EventArgs e)
        {
            var currentCell = dataGridViewResults.CurrentCell;
            if (currentCell == null)
            {
                ClearFocusedCellDetails();
                return;
            }

            UpdateFocusedCellDetails(currentCell.RowIndex, currentCell.ColumnIndex);
        }

        /// <summary>
        /// フォーカス中のセルに対応するJSONとセル値を表示する
        /// </summary>
        /// <param name="rowIndex">フォーカス中の行インデックス</param>
        /// <param name="columnIndex">フォーカス中の列インデックス</param>
        private void UpdateFocusedCellDetails(int rowIndex, int columnIndex)
        {
            if (_jsonData == null || rowIndex < 0 || rowIndex >= dataGridViewResults.RowCount)
            {
                return;
            }

            if (_virtualModeEnabled && (_virtualDataTable == null || _columnNames == null ||
                rowIndex >= _virtualDataTable.Rows.Count))
            {
                ClearFocusedCellDetails();
                return;
            }

            UpdateDetailsPane(BuildJsonObjectFromRow(rowIndex));

            if (columnIndex > -1 && columnIndex < dataGridViewResults.ColumnCount)
            {
                var cellValue = dataGridViewResults.Rows[rowIndex].Cells[columnIndex].Value?.ToString() ?? string.Empty;
                richTextBoxSelectedCell.Text = cellValue;

                if (_useHyperlinkHandler && (
                    dataGridViewResults.Columns[columnIndex].HeaderText == "folderName" ||
                    dataGridViewResults.Columns[columnIndex].HeaderText == "fullPath"
                    ))
                {
                    _hyperlinkHandler.MarkLinkTextFromText(richTextBoxSelectedCell);
                }
            }
            else
            {
                richTextBoxSelectedCell.Text = string.Empty;
            }
        }

        /// <summary>
        /// フォーカスセルに対応する表示をクリアする
        /// </summary>
        private void ClearFocusedCellDetails()
        {
            if (_jsonData != null)
            {
                UpdateDetailsPane();
            }

            richTextBoxSelectedCell.Text = string.Empty;
        }

        /// <summary>
        /// 選択された行のデータからJSONオブジェクトを構築
        /// </summary>
        /// <param name="rowIndex">行インデックス</param>
        /// <returns>構築されたJSONオブジェクト</returns>
        private JObject BuildJsonObjectFromRow(int rowIndex)
        {
            var jsonObject = new JObject();

            if (_virtualModeEnabled && _virtualDataTable != null && rowIndex < _virtualDataTable.Rows.Count)
            {
                // 仮想モードの場合はDataTableから直接データを取得（効率的）
                return BuildJsonObjectFromDataRow(_virtualDataTable.Rows[rowIndex], _columnNames);
            }
            else
            {
                // 通常モードの場合はDataGridViewのセルから取得
                foreach (DataGridViewColumn column in dataGridViewResults.Columns)
                {
                    var item = dataGridViewResults.Rows[rowIndex].Cells[column.Index].Value?.ToString() ?? string.Empty;
                    jsonObject[column.HeaderText] = TryParseJson(item);
                }
            }

            return jsonObject;
        }

        /// <summary>
        /// DataTable の行からJSONオブジェクトを構築
        /// </summary>
        /// <param name="dataRow">対象行</param>
        /// <param name="columnNames">出力する列名</param>
        /// <returns>構築されたJSONオブジェクト</returns>
        private JObject BuildJsonObjectFromDataRow(DataRow dataRow, IReadOnlyList<string> columnNames)
        {
            var jsonObject = new JObject();

            foreach (var columnName in columnNames)
            {
                var value = dataRow[columnName];
                if (value is DBNull)
                {
                    jsonObject[columnName] = null;
                }
                else
                {
                    jsonObject[columnName] = TryParseJson(value.ToString());
                }
            }

            return jsonObject;
        }

        /// <summary>
        /// セルのマウスクリックイベントハンドラ
        /// 右クリック時にコンテキストメニューを表示
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">セルのマウスイベントデータ</param>
        private void dataGridViewResults_CellMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            // 右クリックかつ有効なセル位置の場合のみ処理
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.ColumnIndex >= 0)
            {
                // データがロードされているか確認
                if (_virtualDataTable == null || _columnNames == null ||
                    e.RowIndex >= _virtualDataTable.Rows.Count ||
                    e.ColumnIndex >= _columnNames.Count)
                {
                    return;
                }

                // セルを選択状態にする
                dataGridViewResults.CurrentCell = dataGridViewResults[e.ColumnIndex, e.RowIndex];

                // 右クリックされたセルの位置を記憶
                _rightClickedRowIndex = e.RowIndex;
                _rightClickedColumnIndex = e.ColumnIndex;

                // セルの実際の位置を計算してコンテキストメニューを表示
                var cellBounds = dataGridViewResults.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                var menuPosition = new Point(cellBounds.Right, cellBounds.Bottom);

                // DataGridView内での位置をスクリーン座標に変換
                menuPosition = dataGridViewResults.PointToScreen(menuPosition);

                // コンテキストメニューを表示
                _cellContextMenu.Show(menuPosition);
            }
        }

        /// <summary>
        /// WHERE句に条件を追加する
        /// </summary>
        /// <param name="columnName">列名</param>
        /// <param name="value">値</param>
        /// <param name="operator">演算子 (=, !=, LIKE, または NOT LIKE)</param>
        /// <param name="isNumeric">数値型かどうか（省略時はfalse）</param>
        private void AddWhereCondition(string columnName, string value, string @operator, bool isNumeric = false)
        {
            try
            {
                // 現在のクエリテキストを取得し、改行コードを \n に統一
                var currentQuery = GetCurrentQueryText().Replace("\r\n", "\n").Replace("\r", "\n");
                if (string.IsNullOrWhiteSpace(currentQuery))
                {
                    MessageBox.Show("Query is empty.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // FROM句からエイリアスを抽出
                var alias = ExtractAliasFromQuery(currentQuery);

                // WHERE句の条件文を作成（エイリアスがあれば付加）
                var condition = string.Empty;
                if (string.Equals(@operator, "LIKE", StringComparison.OrdinalIgnoreCase))
                {
                    // LIKE演算子の場合、ワイルドカードで囲む（値をエスケープ）
                    var escapedValue = value.Replace("'", "''");
                    condition = string.IsNullOrEmpty(alias)
                        ? $"{columnName} LIKE '%{escapedValue}%'"
                        : $"{alias}.{columnName} LIKE '%{escapedValue}%'";
                }
                else if (string.Equals(@operator, "NOT LIKE", StringComparison.OrdinalIgnoreCase))
                {
                    // NOT LIKE演算子の場合、ワイルドカードで囲む（値をエスケープ）
                    var escapedValue = value.Replace("'", "''");
                    condition = string.IsNullOrEmpty(alias)
                        ? $"{columnName} NOT LIKE '%{escapedValue}%'"
                        : $"{alias}.{columnName} NOT LIKE '%{escapedValue}%'";
                }
                else
                {
                    if (isNumeric)
                    {
                        // 数値型の場合はクォートで囲まない
                        condition = string.IsNullOrEmpty(alias)
                            ? $"{columnName} {@operator} {value}"
                            : $"{alias}.{columnName} {@operator} {value}";
                    }
                    else
                    {
                        // 文字列型の場合はクォートで囲む（値をエスケープ）
                        var escapedValue = value.Replace("'", "''");
                        condition = string.IsNullOrEmpty(alias)
                            ? $"{columnName} {@operator} '{escapedValue}'"
                            : $"{alias}.{columnName} {@operator} '{escapedValue}'";
                    }
                }

                // WHERE句の検出と追加
                var updatedQuery = string.Empty;
                var whereMatch = System.Text.RegularExpressions.Regex.Match(
                    currentQuery,
                    @"\bWHERE\b",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                if (whereMatch.Success)
                {
                    // 既存のWHERE句がある場合、ANDで条件を追加
                    // WHERE句の終わりを見つける（ORDER BY、GROUP BY、またはクエリの終わりまで）
                    var endMatch = System.Text.RegularExpressions.Regex.Match(
                        currentQuery.Substring(whereMatch.Index),
                        @"\b(ORDER\s+BY|GROUP\s+BY)\b",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);

                    var insertPosition = 0;
                    if (endMatch.Success)
                    {
                        // ORDER BYやGROUP BYがある場合、その前に挿入
                        insertPosition = whereMatch.Index + endMatch.Index;
                        // 前の空白を確認して適切にインデント
                        var precedingText = currentQuery.Substring(0, insertPosition).TrimEnd();
                        var trailingWhitespace = currentQuery.Substring(precedingText.Length, insertPosition - precedingText.Length);
                        updatedQuery = precedingText + $"\n    AND {condition}" + trailingWhitespace + currentQuery.Substring(insertPosition);
                    }
                    else
                    {
                        // クエリの最後に追加
                        updatedQuery = currentQuery.TrimEnd() + $"\n    AND {condition}";
                    }
                }
                else
                {
                    // WHERE句がない場合、FROM句の後に追加
                    // FROM句をマッチ（コレクション名のみ、JOIN/ORDER/GROUPを誤捕捉しないよう簡略化）
                    var fromMatch = System.Text.RegularExpressions.Regex.Match(
                        currentQuery,
                        @"\bFROM[ \t\n\r]+[\w.]+",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                    if (fromMatch.Success)
                    {
                        var insertPosition = fromMatch.Index + fromMatch.Length;

                        // FROM句直後の空白・改行を除去して改行を正規化してWHERE句を挿入
                        var beforeInsert = currentQuery.Substring(0, insertPosition).TrimEnd();
                        var afterInsert = currentQuery.Substring(insertPosition).TrimStart();

                        // 適切な改行とインデントでWHERE句を挿入
                        updatedQuery = string.IsNullOrEmpty(afterInsert)
                            ? beforeInsert + $"\nWHERE\n    {condition}"
                            : beforeInsert + $"\nWHERE\n    {condition}\n" + afterInsert;
                    }
                    else
                    {
                        // FROMが見つからない場合はクエリの最後に追加
                        updatedQuery = currentQuery.TrimEnd() + $"\nWHERE\n    {condition}";
                    }
                }

                // 現在のタブのテキストボックスを更新
                var selectedTab = _queryTabControl.SelectedTab;
                if (selectedTab?.Controls[0] is FastColoredTextBox textBox)
                {
                    textBox.Text = updatedQuery;
                    textBox.SelectionStart = textBox.Text.Length;
                    textBox.DoSelectionVisible();
                    textBox.Focus();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error adding WHERE condition: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// クエリからFROM句のエイリアスを抽出
        /// </summary>
        /// <param name="query">SQLクエリ文字列</param>
        /// <returns>エイリアス（存在しない場合は空文字列）</returns>
        private string ExtractAliasFromQuery(string query)
        {
            // パターン1: FROM table_name [AS] alias (2つの識別子、かつエイリアスがSQLキーワードでない)
            var matchWithAlias = System.Text.RegularExpressions.Regex.Match(
                query,
                @"\bFROM\s+([\w.]+)\s+(?:AS\s+)?(?!(?:WHERE|ORDER|GROUP|HAVING|LIMIT|OFFSET|UNION|INTERSECT|EXCEPT)\b)(\w+)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                System.Text.RegularExpressions.RegexOptions.Singleline);

            if (matchWithAlias.Success && matchWithAlias.Groups.Count > 2)
            {
                // 2番目のグループがエイリアス
                return matchWithAlias.Groups[2].Value;
            }

            // パターン2: FROM identifier のみ (1つの識別子のみの場合)
            var matchSingle = System.Text.RegularExpressions.Regex.Match(
                query,
                @"\bFROM\s+(\w+)\s*(?:\r|\n|$)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                System.Text.RegularExpressions.RegexOptions.Singleline);

            if (matchSingle.Success && matchSingle.Groups.Count > 1)
            {
                return matchSingle.Groups[1].Value;
            }

            return string.Empty;
        }

        /// <summary>
        /// クエリ文字列を構築
        /// 指定された最大件数に基づいて、必要な場合のみTOP句を挿入
        /// </summary>
        /// <param name="queryText">クエリ文字列</param>
        /// <param name="maxCount">取得する最大アイテム数</param>
        /// <returns>構築されたクエリ文字列</returns>
        private string BuildQuery(string queryText, int maxCount)
        {
            if (string.IsNullOrWhiteSpace(queryText))
            {
                return $"SELECT TOP {maxCount} * FROM c";
            }

            var normalizedQuery = NormalizeQueryForComparison(queryText);

            if (HasTopClause(normalizedQuery) || ContainsTopClauseExclusion(normalizedQuery))
            {
                return queryText;
            }

            var selectIndex = FindSelectClauseIndex(queryText);
            if (selectIndex == -1)
            {
                return queryText;
            }

            // SELECT の直後にだけ差し込むことで、列指定や VALUE 句はそのまま維持する。
            return queryText.Insert(selectIndex + SelectClause.Length, $" TOP {maxCount}");
        }

        /// <summary>
        /// 既にTOP句を含むクエリかどうかを判定する
        /// </summary>
        /// <param name="normalizedQuery">比較用に正規化済みのクエリ文字列</param>
        /// <returns>TOP 句を含む場合は true</returns>
        private bool HasTopClause(string normalizedQuery)
        {
            return normalizedQuery.Contains(SelectTopClause);
        }

        /// <summary>
        /// TOP句を自動挿入してはいけない句を含むかどうかを判定する
        /// </summary>
        /// <param name="normalizedQuery">比較用に正規化済みのクエリ文字列</param>
        /// <returns>自動挿入除外句を含む場合は true</returns>
        private bool ContainsTopClauseExclusion(string normalizedQuery)
        {
            foreach (var clause in TopClauseInsertionExclusionClauses)
            {
                if (normalizedQuery.Contains(clause))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 元のクエリ文字列からSELECT句の開始位置を取得する
        /// </summary>
        /// <param name="query">検索対象のクエリ文字列</param>
        /// <returns>SELECT 句の開始位置。見つからない場合は -1</returns>
        private int FindSelectClauseIndex(string query)
        {
            return query.ToUpperInvariant().IndexOf(SelectClause);
        }

        /// <summary>
        /// クエリ比較用に空白を揃え、キーワード比較を大文字へ統一する
        /// </summary>
        /// <param name="query">正規化対象のクエリ文字列</param>
        /// <returns>比較用に正規化したクエリ文字列</returns>
        private string NormalizeQueryForComparison(string query)
        {
            var builder = new System.Text.StringBuilder(query.Length);
            var previousWasWhitespace = false;

            foreach (var character in query)
            {
                if (char.IsWhiteSpace(character))
                {
                    if (!previousWasWhitespace)
                    {
                        builder.Append(' ');
                        previousWasWhitespace = true;
                    }

                    continue;
                }

                builder.Append(char.ToUpperInvariant(character));
                previousWasWhitespace = false;
            }

            return builder.ToString().Trim();
        }

        /// <summary>
        /// 最大アイテム数を取得する
        /// </summary>
        /// <returns>最大アイテム数</returns>
        private int GetMaxItemCount()
        {
            return (int)numericUpDownMaxCount.Value;
        }

        /// <summary>
        /// 読み取り専用の列を設定
        /// パーティションキーの列も読み取り専用に設定
        /// </summary>
        /// <param name="dataTable">表示するデータを格納したDataTable</param>
        private async void SetReadOnlyColumns(DataTable dataTable)
        {
            try
            {
                var containerProperties = await _cosmosDBService.GetContainerPropertiesAsync();
                var partitionKeyPaths = containerProperties.PartitionKeyPaths.Select(p => p.Trim('/')).ToArray();
                _partitionKeyColumnNames = new HashSet<string>(partitionKeyPaths, StringComparer.Ordinal);
                var readOnlyColumns = _cosmosDBService.systemColumns.Concat(partitionKeyPaths).ToArray();

                foreach (DataColumn column in dataTable.Columns)
                {
                    if (readOnlyColumns.Contains(column.ColumnName))
                    {
                        dataGridViewResults.Columns[column.ColumnName].ReadOnly = true;
                        dataGridViewResults.Columns[column.ColumnName].HeaderCell.Style.BackColor = System.Drawing.Color.DarkGray;
                        dataGridViewResults.Columns[column.ColumnName].HeaderCell.Style.ForeColor = System.Drawing.Color.White;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
        }

        /// <summary>
        /// Database 一覧を ComboBox に読み込む
        /// </summary>
        /// <param name="preferredDatabaseName">優先して選択する Database 名</param>
        /// <param name="preferredContainerName">優先して選択する Container 名</param>
        private async Task LoadDatabasesIntoComboBoxAsync(string preferredDatabaseName = null, string preferredContainerName = null)
        {
            var selectionVersion = ++_metadataSelectionVersion;
            var connectionString = textBoxConnectionString.Text;
            var initialContainerName = cmbBoxContainerName.Text;
            _pendingDatabaseName = preferredDatabaseName ?? cmbBoxDatabaseName.Text;
            try
            {
                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    cmbBoxDatabaseName.Items.Clear();
                    cmbBoxDatabaseName.Text = string.Empty;
                    ClearContainerSelectionAndSettings();
                    return;
                }

                var metadataService = new CosmosDBService(connectionString);
                var databaseNames = await metadataService.GetDatabaseNamesAsync();
                if (!IsCurrentMetadataSelection(selectionVersion, connectionString))
                {
                    return;
                }
                var selectedDatabaseName = ResolvePreferredSelection(databaseNames, preferredDatabaseName);

                _suppressMetadataSelectionEvents = true;
                try
                {
                    cmbBoxDatabaseName.Items.Clear();
                    cmbBoxDatabaseName.Items.AddRange(databaseNames.ToArray());

                    if (!string.IsNullOrWhiteSpace(selectedDatabaseName))
                    {
                        cmbBoxDatabaseName.SelectedItem = selectedDatabaseName;
                    }
                    else if (databaseNames.Count > 0)
                    {
                        cmbBoxDatabaseName.SelectedIndex = 0;
                    }
                    else
                    {
                        cmbBoxDatabaseName.Text = string.Empty;
                    }
                }
                finally
                {
                    _suppressMetadataSelectionEvents = false;
                }

                var targetContainerName = string.Equals(initialContainerName, cmbBoxContainerName.Text, StringComparison.Ordinal)
                    ? preferredContainerName : cmbBoxContainerName.Text;
                await LoadContainersIntoComboBoxAsync(cmbBoxDatabaseName.Text, targetContainerName);
            }
            catch (Exception ex)
            {
                if (!IsCurrentMetadataSelection(selectionVersion, connectionString))
                {
                    return;
                }
                ClearContainerSelectionAndSettings();
                MessageBox.Show(ex.Message, "Error");
            }
            finally
            {
                if (IsCurrentMetadataSelection(selectionVersion, connectionString))
                {
                    buttonLoadData.Enabled = !string.IsNullOrWhiteSpace(connectionString);
                }
            }
        }

        /// <summary>
        /// コンボボックスにデータベースのコンテナ一覧を読み込む
        /// </summary>
        /// <param name="databaseId">対象のデータベースID</param>
        /// <param name="preferredContainerName">優先して選択する Container 名</param>
        private async Task LoadContainersIntoComboBoxAsync(string databaseId, string preferredContainerName = null)
        {
            var selectionVersion = ++_metadataSelectionVersion;
            var connectionString = textBoxConnectionString.Text;
            var initialContainerName = cmbBoxContainerName.Text;
            _pendingDatabaseName = databaseId;
            if (_cosmosDBService != null &&
                !string.Equals(_cosmosDBService.CosmosDatabase?.Id, databaseId, StringComparison.Ordinal))
            {
                _cosmosDBService = null;
                ClearConnectionResults();
            }
            try
            {
                if (string.IsNullOrWhiteSpace(databaseId))
                {
                    _cosmosDBService = null;
                    ClearContainerSelectionAndSettings();
                    return;
                }

                var targetDatabaseId = databaseId;
                var cosmosDBService = await Task.Run(() => new CosmosDBService(connectionString, targetDatabaseId, null));

                if (!IsCurrentMetadataSelection(selectionVersion, connectionString) ||
                    !string.Equals(targetDatabaseId, cmbBoxDatabaseName.Text, StringComparison.Ordinal))
                {
                    return;
                }

                var containerNames = await cosmosDBService.GetContainerNamesAsync();
                if (!IsCurrentMetadataSelection(selectionVersion, connectionString) ||
                    !string.Equals(targetDatabaseId, cmbBoxDatabaseName.Text, StringComparison.Ordinal))
                {
                    return;
                }

                _cosmosDBService = cosmosDBService;
                var targetContainerName = string.Equals(initialContainerName, cmbBoxContainerName.Text, StringComparison.Ordinal)
                    ? preferredContainerName : cmbBoxContainerName.Text;
                var selectedContainerName = ResolvePreferredSelection(containerNames, targetContainerName);

                _suppressMetadataSelectionEvents = true;
                try
                {
                    cmbBoxContainerName.Items.Clear();
                    cmbBoxContainerName.Items.AddRange(containerNames.ToArray());

                    if (!string.IsNullOrWhiteSpace(selectedContainerName))
                    {
                        cmbBoxContainerName.SelectedItem = selectedContainerName;
                    }
                    else if (containerNames.Count > 0)
                    {
                        cmbBoxContainerName.SelectedIndex = 0;
                    }
                    else
                    {
                        cmbBoxContainerName.Text = string.Empty;
                    }
                }
                finally
                {
                    _suppressMetadataSelectionEvents = false;
                }

                await ApplySelectedContainerAsync();
            }
            catch (Exception ex)
            {
                if (!IsCurrentMetadataSelection(selectionVersion, connectionString) ||
                    !string.Equals(databaseId, cmbBoxDatabaseName.Text, StringComparison.Ordinal))
                {
                    return;
                }
                ClearContainerSelectionAndSettings();
                MessageBox.Show(ex.Message, "Error");
            }
            finally
            {
                if (IsCurrentMetadataSelection(selectionVersion, connectionString))
                {
                    buttonLoadData.Enabled = !string.IsNullOrWhiteSpace(connectionString);
                }
            }
        }

        /// <summary>
        /// 一覧取得を開始した時点の接続先と選択状態が現在も有効か判定する
        /// </summary>
        /// <param name="selectionVersion">取得開始時の選択状態の世代</param>
        /// <param name="connectionString">取得開始時の接続文字列</param>
        /// <returns>現在の選択状態に対する取得の場合は true</returns>
        private bool IsCurrentMetadataSelection(int selectionVersion, string connectionString)
        {
            return !IsDisposed && !Disposing && selectionVersion == _metadataSelectionVersion &&
                string.Equals(connectionString, textBoxConnectionString.Text, StringComparison.Ordinal);
        }

        /// <summary>
        /// 候補一覧の中から優先選択値を解決する
        /// </summary>
        /// <param name="candidates">候補一覧</param>
        /// <param name="preferredValue">優先選択値</param>
        /// <returns>選択する値。該当しない場合は null</returns>
        private string ResolvePreferredSelection(IReadOnlyCollection<string> candidates, string preferredValue)
        {
            if (!string.IsNullOrWhiteSpace(preferredValue) && candidates.Contains(preferredValue))
            {
                return preferredValue;
            }

            return null;
        }

        /// <summary>
        /// 現在選択されている Container をサービスへ反映し、設定表示を更新する
        /// </summary>
        private async Task ApplySelectedContainerAsync()
        {
            var cosmosDBService = _cosmosDBService;
            var selectedContainerName = cmbBoxContainerName.Text;
            _pendingContainerName = selectedContainerName;

            if (cosmosDBService == null || string.IsNullOrWhiteSpace(selectedContainerName))
            {
                ClearContainerSettings();
                return;
            }

            var selectionVersion = ++_metadataSelectionVersion;
            var connectionString = textBoxConnectionString.Text;
            if (!string.Equals(cosmosDBService.CosmosContainer?.Id, selectedContainerName, StringComparison.Ordinal))
            {
                ClearConnectionResults();
            }

            try
            {
                await _containerSelectionLock.WaitAsync();
                try
                {
                    if (!IsCurrentMetadataSelection(selectionVersion, connectionString) ||
                        !ReferenceEquals(cosmosDBService, _cosmosDBService))
                    {
                        return;
                    }
                    await Task.Run(() => cosmosDBService.SetContainerByName(selectedContainerName));
                }
                finally
                {
                    _containerSelectionLock.Release();
                }

                if (!IsCurrentMetadataSelection(selectionVersion, connectionString) ||
                    !ReferenceEquals(cosmosDBService, _cosmosDBService) ||
                    !string.Equals(selectedContainerName, cmbBoxContainerName.Text, StringComparison.Ordinal))
                {
                    return;
                }

                await DisplayContainerSettingsAsync();
            }
            catch (Exception ex)
            {
                if (!IsCurrentMetadataSelection(selectionVersion, connectionString) ||
                    !ReferenceEquals(cosmosDBService, _cosmosDBService) ||
                    !string.Equals(selectedContainerName, cmbBoxContainerName.Text, StringComparison.Ordinal))
                {
                    return;
                }

                ClearContainerSettings();
                MessageBox.Show(ex.Message, "Error");
            }
            finally
            {
                if (IsCurrentMetadataSelection(selectionVersion, connectionString))
                {
                    buttonLoadData.Enabled = !string.IsNullOrWhiteSpace(connectionString);
                }
            }
        }

        /// <summary>
        /// Container 選択と関連表示をクリアする
        /// </summary>
        private void ClearContainerSelectionAndSettings()
        {
            _suppressMetadataSelectionEvents = true;
            try
            {
                cmbBoxContainerName.Items.Clear();
                cmbBoxContainerName.Text = string.Empty;
            }
            finally
            {
                _suppressMetadataSelectionEvents = false;
            }

            ClearContainerSettings();
        }

        /// <summary>
        /// 表示中のコンテナ設定をクリアする
        /// </summary>
        private void ClearContainerSettings()
        {
            _partitionKeyColumnNames.Clear();

            foreach (TabPage tab in tabControl1.TabPages)
            {
                foreach (Control control in tab.Controls)
                {
                    switch (control.Name)
                    {
                        case "txtPartitionKey":
                        case "txtUniqueKey":
                        case "txtIndexingPolicy":
                            control.Text = string.Empty;
                            break;

                        case "radioTimeToLiveOff":
                        case "radioTimeToLiveOn":
                            ((RadioButton)control).Checked = false;
                            break;

                        case "nupTimeToLiveSeconds":
                            control.Text = string.Empty;
                            control.Visible = false;
                            break;
                    }
                }
            }
        }

        /// <summary>
        /// コンテナの設定を表示する
        /// </summary>
        private async Task DisplayContainerSettingsAsync()
        {
            var selectionVersion = _metadataSelectionVersion;
            var connectionString = textBoxConnectionString.Text;
            var cosmosDBService = _cosmosDBService;
            var container = cosmosDBService?.CosmosContainer;
            if (container == null)
            {
                ClearContainerSettings();
                return;
            }

            try
            {
                var containerProperties = await cosmosDBService.GetContainerPropertiesAsync();
                if (!IsCurrentMetadataSelection(selectionVersion, connectionString) ||
                    !ReferenceEquals(cosmosDBService, _cosmosDBService) ||
                    !ReferenceEquals(container, cosmosDBService.CosmosContainer))
                {
                    return;
                }
                _partitionKeyColumnNames = new HashSet<string>(containerProperties.PartitionKeyPaths.Select(p => p.Trim('/')), StringComparer.Ordinal);

                foreach (TabPage tab in tabControl1.TabPages)
                {
                    foreach (Control control in tab.Controls)
                    {
                        switch (control.Name)
                        {
                            case "txtPartitionKey":
                                control.Text = string.Join(",", containerProperties.PartitionKeyPaths);
                                break;

                            case "txtUniqueKey":
                                control.Text = string.Join(",", containerProperties.UniqueKeyPolicy.UniqueKeys.FirstOrDefault()?.Paths ?? new Collection<string>());
                                break;

                            case "radioTimeToLiveOff":
                                {
                                    if (containerProperties.DefaultTimeToLive == null)
                                    {
                                        var radio = (RadioButton)control;
                                        radio.Checked = true;
                                    }
                                }

                                break;

                            case "radioTimeToLiveOn":
                                {
                                    if (containerProperties.DefaultTimeToLive != null)
                                    {
                                        var radio = (RadioButton)control;
                                        radio.Checked = true;
                                    }
                                }

                                break;

                            case "nupTimeToLiveSeconds":
                                {
                                    if (containerProperties.DefaultTimeToLive != null)
                                    {
                                        control.Text = containerProperties.DefaultTimeToLive.ToString();
                                        control.Visible = true;
                                    }
                                    else
                                    {
                                        control.Visible = false;
                                    }
                                }

                                break;

                            case "txtIndexingPolicy":
                                control.Text = JsonConvert.SerializeObject(containerProperties.IndexingPolicy, Formatting.Indented);
                                break;

                            default:
                                break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!IsCurrentMetadataSelection(selectionVersion, connectionString) ||
                    !ReferenceEquals(cosmosDBService, _cosmosDBService) ||
                    !ReferenceEquals(container, cosmosDBService.CosmosContainer))
                {
                    return;
                }
                MessageBox.Show(ex.Message, "Error");
            }
        }

        /// <summary>
        /// ステータスバーを更新する
        /// リクエストチャージ、ドキュメント数、ページ数、経過時間が表示される
        /// </summary>
        /// <param name="totalRequestCharge">総リクエストチャージ (RU)</param>
        /// <param name="documentCount">取得したドキュメント数</param>
        /// <param name="pageCount">ページ数</param>
        /// <param name="elapsedMilliseconds">アプリケーション全体の経過時間（ミリ秒）</param>
        /// <param name="cosmosLatencyMilliseconds">Cosmos DB 応答遅延（ミリ秒）</param>
        private void UpdateStatusStrip(double totalRequestCharge, int documentCount, int pageCount, long elapsedMilliseconds, long cosmosLatencyMilliseconds = 0)
        {
            toolStripStatusLabel1.Text = $"Total RU: {totalRequestCharge:F2}";
            toolStripStatusLabel2.Text = $"Documents: {documentCount}";
            toolStripStatusLabel3.Text = $"Pages: {pageCount}";
            toolStripStatusLabel4.Text = cosmosLatencyMilliseconds > 0
                ? $"Elapsed/Cosmos: {elapsedMilliseconds} / {cosmosLatencyMilliseconds} ms"
                : $"Elapsed Time: {elapsedMilliseconds} ms";
        }

        /// <summary>
        /// レコードを更新する
        /// 変更された行のみを対象として、Cosmos DB へアップサート（更新または挿入）される
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private async void buttonUpdate_Click(object sender, EventArgs e)
        {
            var cosmosDBService = _cosmosDBService;
            if (cosmosDBService == null)
            {
                return;
            }

            if (_modifiedRows.Count == 0)
            {
                var selectedRows = dataGridViewResults.SelectedRows;

                if (selectedRows.Count == 0)
                {
                    MessageBox.Show(
                        "No modified records found. Please modify data before updating.",
                        "Info",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );
                    return;
                }

                var confirmResult = MessageBox.Show(
                    "No changes detected. Do you want to update the selected record anyway?",
                    "Confirm Update",
                    MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question
                );

                if (confirmResult != DialogResult.OK)
                {
                    return;
                }

                if (!ReferenceEquals(cosmosDBService, _cosmosDBService))
                {
                    return;
                }

                ShowProgressUI(true, "Updating data...");
                var noChangeCancellationToken = OperationCancellationToken;
                var noChangeCanceled = false;

                var noChangeSuccessCount = 0;
                var noChangeErrorCount = 0;
                var noChangeTotalRequestCharge = 0.0;
                var noChangeErrorMessages = new List<string>();

                try
                {
                    foreach (DataGridViewRow row in selectedRows)
                    {
                        if (noChangeCancellationToken.IsCancellationRequested)
                        {
                            noChangeCanceled = true;
                            break;
                        }

                        try
                        {
                            var jsonObject = BuildJsonObjectFromRow(row.Index);
                            var response = await UpsertRowAsync(cosmosDBService, jsonObject, noChangeCancellationToken);
                            noChangeTotalRequestCharge += response.RequestCharge;
                            noChangeSuccessCount++;
                        }
                        catch (OperationCanceledException) when (noChangeCancellationToken.IsCancellationRequested)
                        {
                            noChangeCanceled = true;
                            break;
                        }
                        catch (Exception ex)
                        {
                            noChangeErrorCount++;
                            noChangeErrorMessages.Add($"Row {row.Index + 1}: {ex.Message}");
                        }
                    }

                    var noChangeMessage = (noChangeCanceled ? "Update canceled.\n\n" : "Update completed!\n\n") + $"Success: {noChangeSuccessCount} records\nFailed: {noChangeErrorCount} records\nTotal request charge: {noChangeTotalRequestCharge:F2}";

                    if (noChangeErrorMessages.Count > 0)
                    {
                        noChangeMessage += "\n\nError details:\n" + string.Join("\n", noChangeErrorMessages.Take(5));
                        if (noChangeErrorMessages.Count > 5)
                        {
                            noChangeMessage += $"\n... {noChangeErrorMessages.Count - 5} more errors";
                        }
                    }

                    MessageBox.Show(noChangeMessage, "Update Result");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error occurred during update process: {ex.Message}", "Error");
                }
                finally
                {
                    ShowProgressUI(false);
                }

                return;
            }

            DialogResult result = MessageBox.Show(
                $"Do you want to update {_modifiedRows.Count} modified records?",
                "Info",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result != DialogResult.Yes)
            {
                return;
            }

            if (!ReferenceEquals(cosmosDBService, _cosmosDBService))
            {
                return;
            }

            ShowProgressUI(true, "Updating data...");
            var cancellationToken = OperationCancellationToken;
            var canceled = false;
            var refreshing = false;
            var updatedRowIndexes = new List<int>();

            var successCount = 0;
            var errorCount = 0;
            var totalRequestCharge = 0.0;
            var errorMessages = new List<string>();

            try
            {
                foreach (var rowIndex in _modifiedRows.ToList())
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        canceled = true;
                        break;
                    }

                    try
                    {
                        // JSONオブジェクトを行データから構築
                        var jsonObject = BuildJsonObjectFromRow(rowIndex);

                        // JSONオブジェクトからidを取得
                        var id = jsonObject["id"]?.ToString();

                        // PartitionKeyを自動的に解決して取得
                        // Cosmos DBにUpsert処理を実行
                        var response = await UpsertRowAsync(cosmosDBService, jsonObject, cancellationToken);
                        totalRequestCharge += response.RequestCharge;
                        successCount++;
                        updatedRowIndexes.Add(rowIndex);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        canceled = true;
                        break;
                    }
                    catch (Exception ex)
                    {
                        errorCount++;
                        errorMessages.Add($"行 {rowIndex + 1}: {ex.Message}");
                    }
                }

                var message = (canceled ? "Update canceled.\n\n" : "Update completed!\n\n") + $"Success: {successCount} records\nFailed: {errorCount} records\nTotal request charge: {totalRequestCharge:F2}";

                if (errorMessages.Count > 0)
                {
                    message += "\n\nError details:\n" + string.Join("\n", errorMessages.Take(5));
                    if (errorMessages.Count > 5)
                    {
                        message += $"\n... {errorMessages.Count - 5} more errors";
                    }
                }

                MessageBox.Show(message, "Update Result");

                if (canceled)
                {
                    // 未処理の行の編集内容を失わないよう再取得はせず、更新済みの行だけ変更マークを外す
                    foreach (var rowIndex in updatedRowIndexes)
                    {
                        _modifiedRows.Remove(rowIndex);
                        _modifiedCells.RemoveWhere(cell => cell.Row == rowIndex);
                    }
                    dataGridViewResults.Invalidate();
                }
                else if (successCount > 0)
                {
                    ClearModificationMarks();
                    refreshing = true;
                    await UpdateDatagridView(cancellationToken);
                }
            }
            catch (OperationCanceledException) when (refreshing && cancellationToken.IsCancellationRequested)
            {
                ShowCanceledEmptyResults();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error occurred during update process: {ex.Message}", "Error");
            }
            finally
            {
                ShowProgressUI(false);
            }
        }

        /// <summary>
        /// 操作開始時の接続先でパーティションキーを解決して更新する
        /// </summary>
        /// <param name="cosmosDBService">操作開始時の接続先</param>
        /// <param name="jsonObject">更新するレコード</param>
        /// <param name="cancellationToken">キャンセル通知</param>
        /// <returns>更新の結果</returns>
        private static async Task<ItemResponse<JObject>> UpsertRowAsync(CosmosDBService cosmosDBService, JObject jsonObject, CancellationToken cancellationToken)
        {
            var partitionKey = await cosmosDBService.ResolvePartitionKeyAsync(jsonObject);
            return await cosmosDBService.UpsertItemAsync(jsonObject, partitionKey, cancellationToken);
        }

        /// <summary>
        /// レコードを削除する
        /// ユーザー確認後、Cosmos DB から該当レコードが削除される
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private async void buttonDelete_Click(object sender, EventArgs e)
        {
            await Delete();
        }

        /// <summary>
        /// 現在選択中の JSON データに対応するレコードを削除する
        /// </summary>
        /// <returns>削除処理の完了を表す Task</returns>
        private async Task Delete()
        {
            var cosmosDBService = _cosmosDBService;
            if (cosmosDBService == null)
            {
                return;
            }

            DialogResult result = MessageBox.Show(
                "Do you want to delete your records?",
                "Info",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result != DialogResult.Yes)
            {
                return;
            }

            var jsonObject = default(JObject);

            try
            {
                // JSONデータをパース
                jsonObject = JObject.Parse(_jsonData.Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
                return;
            }

            if (!ReferenceEquals(cosmosDBService, _cosmosDBService))
            {
                return;
            }

            ShowProgressUI(true, "Deleting data...");
            var cancellationToken = OperationCancellationToken;
            var refreshing = false;

            try
            {
                // JSONオブジェクトからidを取得
                var id = jsonObject["id"].ToString();

                // PartitionKeyを自動的に解決して取得
                var partitionKey = await cosmosDBService.ResolvePartitionKeyAsync(jsonObject);

                // PartitionKeyに対応するキー項目を取得
                string partitionKeyInfo = await cosmosDBService.GetPartitionKeyValuesAsync(jsonObject);

                var response = await cosmosDBService.DeleteItemAsync<object>(id, partitionKey, cancellationToken);

                var message = $"Delete successful!\n\nId:{id}\nPartitionKey:\n{partitionKeyInfo}\n\nRequest charge:{response.RequestCharge}";
                MessageBox.Show(message, "Info");
                refreshing = true;
                await UpdateDatagridView(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                if (refreshing)
                {
                    // 削除済みの行が残らないよう、再取得の途中で止めた場合はグリッドを空にする
                    ShowCanceledEmptyResults();
                }
                else
                {
                    toolStripStatusLabel1.Text = "Canceled.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
            finally
            {
                ShowProgressUI(false);
            }
        }

        /// <summary>
        /// レコードを挿入するユーザーがデータを入力し、新しいレコードが Cosmos DB に追加される
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private async void buttonInsert_Click(object sender, EventArgs e)
        {
            var cosmosDBService = _cosmosDBService;
            if (cosmosDBService == null)
            {
                return;
            }

            var formInsert = new FormInsert(cosmosDBService, _jsonData.Text);
            formInsert.FormClosed += async (s, args) =>
            {
                if (ReferenceEquals(cosmosDBService, _cosmosDBService))
                {
                    await UpdateDatagridView();
                }
            };
            formInsert.Show(this);
        }

        /// <summary>
        /// DataGridView の行描画後に行番号を表示するための処理
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">行描画イベントデータ</param>
        private void dataGridViewResults_RowPostPaint(object sender, DataGridViewRowPostPaintEventArgs e)
        {
            var brush = new System.Drawing.SolidBrush(dataGridViewResults.RowHeadersDefaultCellStyle.ForeColor);
            var backgroundColor = dataGridViewResults.RowHeadersDefaultCellStyle.BackColor;

            if (_modifiedRows.Contains(e.RowIndex))
            {
                backgroundColor = System.Drawing.Color.IndianRed;
                brush = new System.Drawing.SolidBrush(System.Drawing.Color.White);

                using (var backgroundBrush = new System.Drawing.SolidBrush(backgroundColor))
                {
                    var headerRect = new Rectangle(e.RowBounds.X, e.RowBounds.Y,
                                                 dataGridViewResults.RowHeadersWidth, e.RowBounds.Height);
                    e.Graphics.FillRectangle(backgroundBrush, headerRect);
                }

                e.Graphics.DrawString("*" + (e.RowIndex + 1).ToString(),
                                      new Font(dataGridViewResults.DefaultCellStyle.Font, FontStyle.Bold),
                                      brush,
                                      e.RowBounds.Location.X + 5,
                                      e.RowBounds.Location.Y + 4);
            }
            else
            {
                e.Graphics.DrawString((e.RowIndex + 1).ToString(),
                                      dataGridViewResults.DefaultCellStyle.Font,
                                      brush,
                                      e.RowBounds.Location.X + 15,
                                      e.RowBounds.Location.Y + 4);
            }

            brush.Dispose();
        }

        /// <summary>
        /// JSON文字列を再帰的にパースし、JTokenオブジェクトに変換する
        /// Cosmos DB で扱える型を考慮しつつ、先頭ゼロを持つ識別子風文字列は文字列のまま保持する
        /// </summary>
        /// <param name="item">Json項目</param>
        /// <returns>変換後の JToken</returns>
        private JToken TryParseJson(string item)
        {
            // Null値の判定
            if (string.IsNullOrEmpty(item) || item.Equals("null", StringComparison.OrdinalIgnoreCase))
            {
                return JValue.CreateNull();
            }

            if (HasSignificantLeadingZeros(item))
            {
                return JToken.FromObject(item);
            }

            // 真偽値の判定
            if (bool.TryParse(item, out var boolValue))
            {
                return JToken.FromObject(boolValue);
            }

            // 整数の判定
            if (int.TryParse(item, out var intValue))
            {
                return JToken.FromObject(intValue);
            }

            // 浮動小数点数の判定
            if (double.TryParse(item, out var doubleValue))
            {
                return JToken.FromObject(doubleValue);
            }

            // JSONオブジェクトまたは配列の判定
            try
            {
                var parsedToken = JToken.Parse(item);
                if (parsedToken.Type == JTokenType.Object || parsedToken.Type == JTokenType.Array)
                {
                    // 再帰的に子要素を処理
                    foreach (var child in parsedToken.Children())
                    {
                        if (child is JProperty property)
                        {
                            property.Value = TryParseJson(property.Value.ToString());
                        }
                        else if (child is JArray array)
                        {
                            for (int i = 0; i < array.Count; i++)
                            {
                                array[i] = TryParseJson(array[i].ToString());
                            }
                        }
                    }
                }
                return parsedToken;
            }
            catch (JsonReaderException)
            {
                // JSONとしてパースできない場合はそのまま文字列として扱う
            }

            // 文字列として扱う
            return JToken.FromObject(item);
        }

        /// <summary>
        /// RichTextBox でのマウスアップイベントを処理するリンクが含まれている場合、リンクを処理する
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">マウスイベントデータ</param>
        private void richTextBoxSelectedCell_MouseUp(object sender, MouseEventArgs e)
        {
            if (_useHyperlinkHandler)
            {
                _hyperlinkHandler.HandleMouseUpText(e, richTextBoxSelectedCell);
            }
        }

        /// <summary>
        /// DataGridView のセルフォーマット時に、読み取り専用のカラムに背景色と文字色を設定する処理
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">セルフォーマットイベントデータ</param>
        private void dataGridViewResults_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }

            // 変更されたセルの強調表示
            if (_modifiedCells.Contains((e.RowIndex, e.ColumnIndex)))
            {
                e.CellStyle.BackColor = System.Drawing.Color.LightCoral;
                e.CellStyle.ForeColor = System.Drawing.Color.Black;
                return;
            }

            // 変更された行の強調表示
            if (_modifiedRows.Contains(e.RowIndex))
            {
                e.CellStyle.BackColor = System.Drawing.Color.MistyRose;
                e.CellStyle.ForeColor = System.Drawing.Color.Black;
                return;
            }

            // ReadOnly列のスタイル設定（キャッシュされたインデックスを使用して高速化）
            if (_readOnlyColumnIndices.Contains(e.ColumnIndex))
            {
                e.CellStyle.BackColor = System.Drawing.Color.DarkGray;
                e.CellStyle.ForeColor = System.Drawing.Color.White;
            }
        }

        /// <summary>
        /// DataGridViewでのキー押下イベント
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private async void dataGridViewResults_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
            {
                // 検索や削除などの処理中は一括削除を開始しない
                if (_activeOperations > 0)
                {
                    return;
                }

                var selectedRows = dataGridViewResults.SelectedRows;

                if (selectedRows.Count > 0)
                {
                    await DeleteSelectedRows(selectedRows);
                }
            }
        }

        /// <summary>
        /// 実行中の処理（検索、ページ移動、更新、削除）のキャンセルボタンクリックイベント
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private void toolStripButtonCancel_Click(object sender, EventArgs e)
        {
            if (_operationCancellation == null || _operationCancellation.IsCancellationRequested)
            {
                return;
            }

            _operationCancellation.Cancel();
            toolStripButtonCancel.Enabled = false;
            toolStripStatusLabel1.Text = "Canceling...";
        }

        /// <summary>
        /// 選択された行に対応するレコードを並列に削除する
        /// 429 (Too Many Requests) を受けても待機して継続し、キャンセルボタンで中断できる
        /// </summary>
        /// <param name="selectedRows">選択行</param>
        /// <returns>削除処理の完了を表す Task</returns>
        private async Task DeleteSelectedRows(DataGridViewSelectedRowCollection selectedRows)
        {
            var cosmosDBService = _cosmosDBService;
            if (cosmosDBService == null)
            {
                return;
            }

            // 削除確認ダイアログを表示
            DialogResult result = MessageBox.Show(
                $"Do you want to delete the selected records? Count:{selectedRows.Count}",
                "Info",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result != DialogResult.Yes)
            {
                return;
            }

            if (!ReferenceEquals(cosmosDBService, _cosmosDBService) || _activeOperations > 0)
            {
                return;
            }

            // 削除対象を開始時点で確定する（削除中の並べ替えやフィルタで対象がずれないようにする）
            var targetRows = new List<DataRow>(selectedRows.Count);
            var targetJsonObjects = new List<JObject>();
            var useDataRows = _virtualModeEnabled && _virtualDataTable != null && _columnNames != null;
            var columnNames = useDataRows ? _columnNames.ToList() : null;
            foreach (DataGridViewRow row in selectedRows)
            {
                if (useDataRows)
                {
                    if (row.Index < _virtualDataTable.Rows.Count)
                    {
                        targetRows.Add(_virtualDataTable.Rows[row.Index]);
                    }
                }
                else
                {
                    targetJsonObjects.Add(BuildJsonObjectFromRow(row.Index));
                }
            }
            var totalCount = useDataRows ? targetRows.Count : targetJsonObjects.Count;

            ShowProgressUI(true, "Deleting data...");
            var cancellationToken = OperationCancellationToken;

            // タイマーを開始
            var stopwatch = new Stopwatch();
            stopwatch.Start();

            var deletedIds = new List<string>();
            int deletedCount = 0;
            int failedCount = 0;
            int throttledCount = 0;
            string firstErrorMessage = null;

            // 進捗をリアルタイムに表示する
            using var progressTimer = new System.Windows.Forms.Timer { Interval = 200 };
            progressTimer.Tick += (s, args) =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                toolStripStatusLabel1.Text =
                    $"Deleting data... {Volatile.Read(ref deletedCount) + Volatile.Read(ref failedCount)}/{totalCount}" +
                    $" (Deleted: {Volatile.Read(ref deletedCount)}, Failed: {Volatile.Read(ref failedCount)}, 429 retries: {Volatile.Read(ref throttledCount)})";
            };
            progressTimer.Start();

            try
            {
                dataGridViewResults.ReadOnly = true;

                // パーティションキーのパスは一度だけ取得する（行ごとのコンテナ情報取得による 429 を防ぐ）
                var partitionKeyPaths = await cosmosDBService.GetPartitionKeyPathsAsync();

                var tasks = new List<Task>();
                var maxDegreeOfParallelism = Environment.ProcessorCount;
                using var semaphore = new SemaphoreSlim(maxDegreeOfParallelism);

                try
                {
                    for (var i = 0; i < totalCount; i++)
                    {
                        await semaphore.WaitAsync(cancellationToken);

                        var targetRow = useDataRows ? targetRows[i] : null;
                        var targetJsonObject = useDataRows ? null : targetJsonObjects[i];
                        tasks.Add(Task.Run(async () =>
                        {
                            try
                            {
                                cancellationToken.ThrowIfCancellationRequested();

                                var jsonObject = targetJsonObject ?? BuildJsonObjectFromDataRow(targetRow, columnNames);
                                var id = jsonObject["id"]?.ToString();
                                if (string.IsNullOrEmpty(id))
                                {
                                    throw new InvalidOperationException("The id of the record could not be found.");
                                }

                                var partitionKey = cosmosDBService.BuildPartitionKey(jsonObject, partitionKeyPaths);
                                await cosmosDBService.DeleteItemWithThrottlingRetryAsync(
                                    id,
                                    partitionKey,
                                    () => Interlocked.Increment(ref throttledCount),
                                    cancellationToken);

                                lock (deletedIds)
                                {
                                    deletedIds.Add($"id:{id}");
                                }

                                // 削除件数をカウント
                                Interlocked.Increment(ref deletedCount);
                            }
                            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                            {
                                // キャンセル時は未完了の削除を数えない
                            }
                            catch (Exception ex)
                            {
                                Interlocked.Increment(ref failedCount);
                                Interlocked.CompareExchange(ref firstErrorMessage, ex.Message, null);
                            }
                            finally
                            {
                                semaphore.Release();
                            }
                        }));
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    // キャンセル後は新しい削除を開始しない
                }

                // 開始済みの削除の完了（またはキャンセル）を待つ
                await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // パーティションキー取得中のキャンセル
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref failedCount);
                Interlocked.CompareExchange(ref firstErrorMessage, ex.Message, null);
            }
            finally
            {
                progressTimer.Stop();
                stopwatch.Stop();
                // 読み取り専用のまま再取得すると全列が読み取り専用列として扱われ、グレー表示になるため先に解除する
                dataGridViewResults.ReadOnly = false;
            }

            // 再取得のキャンセルを削除のキャンセルと区別するため、削除を止めたかどうかを先に確定する
            var deleteCanceled = cancellationToken.IsCancellationRequested;

            try
            {
                // 途中で中断・失敗した場合も削除済みのレコードが残らないよう、メッセージ表示前にグリッドを更新する
                if (ReferenceEquals(cosmosDBService, _cosmosDBService))
                {
                    // 削除を止めた場合も、再取得は改めてキャンセルできるようにする
                    RenewOperationCancellationIfCanceled();

                    // 検索時と同じ方法（ページングモードなら 1 ページ目）で読み直し、最大行数分の一括取得を避ける
                    await LoadDataAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
            finally
            {
                // 再取得が終わるまでは次の一括削除を受け付けない（処理中の判定は ShowProgressUI で管理する）
                ShowProgressUI(false);
            }

            var message = deleteCanceled
                ? $"Canceled. Elapsed: {stopwatch.ElapsedMilliseconds / 1000.0:F2}s - Deleted: {deletedCount} / {totalCount} records\n"
                : $"Finish! Elapsed: {stopwatch.ElapsedMilliseconds / 1000.0:F2}s - Deleted: {deletedCount} records\n";
            if (failedCount > 0)
            {
                message += $"Failed: {failedCount} records\nError: {firstErrorMessage}\n";
            }
            if (throttledCount > 0)
            {
                message += $"429 retries: {throttledCount}\n";
            }
            // 削除したIDをメッセージボックスで表示
            if (deletedIds.Count > 10)
            {
                message += $"Deleted ID Count: {deletedIds.Count}";
            }
            else if (deletedIds.Count > 0)
            {
                message += $"Deleted IDs:\n{string.Join("\n", deletedIds)}";
            }

            MessageBox.Show(message, failedCount > 0 ? "Warning" : "Info");
        }

        /// <summary>
        /// ページングモードチェックボックス変更イベント
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private void checkBoxPagingMode_CheckedChanged(object sender, EventArgs e)
        {
            _isPagingMode = checkBoxPagingMode.Checked && GetMaxItemCount() > GetPageSize();
            ResetPagingState();
        }

        /// <summary>
        /// ページングのキャッシュと表示状態を初期化する
        /// </summary>
        private void ResetPagingState()
        {
            _pageCache.Clear();
            _pageContinuationTokens.Clear();
            _pageRequestCharges.Clear();
            _pageElapsedTimes.Clear();
            _pageCosmosLatencies.Clear();
            _pageQueryMetrics.Clear();
            _currentPageIndex = 0;
            _totalFetchedDocuments = 0;
            _currentQueryMetrics = Array.Empty<QueryMetricsPerPartitionRecord>();
            buttonPrevPage.Enabled = false;
            buttonNextPage.Enabled = false;
            labelPageInfo.Text = "0 / 0";
            UpdateDetailsPane();
        }

        /// <summary>
        /// 前のページを表示
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private async void buttonPrevPage_Click(object sender, EventArgs e)
        {
            if (_currentPageIndex <= 0)
                return;

            try
            {
                ShowProgressUI(true, "Loading previous page...");

                // ページインデックスを戻す
                _currentPageIndex--;

                // キャッシュからデータを取得（再クエリなし）
                var cachedData = _pageCache[_currentPageIndex];

                // 累計ドキュメント数を再計算
                _totalFetchedDocuments = 0;
                for (int i = 0; i <= _currentPageIndex; i++)
                {
                    _totalFetchedDocuments += _pageCache[i].Rows.Count;
                }

                _currentQueryMetrics = _pageQueryMetrics[_currentPageIndex];

                // データを表示
                await UpdateGridWithCachedPageData(cachedData);

                // ボタンの状態を更新
                UpdatePagingButtons();

                // ステータスバーを更新（取得時のRU情報を表示）
                UpdateStatusStrip(
                    _pageRequestCharges[_currentPageIndex],
                    cachedData.Rows.Count,
                    _currentPageIndex + 1,
                    _pageElapsedTimes[_currentPageIndex],
                    _pageCosmosLatencies[_currentPageIndex]);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
            finally
            {
                ShowProgressUI(false);
            }
        }

        /// <summary>
        /// 次のページを表示
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private async void buttonNextPage_Click(object sender, EventArgs e)
        {
            try
            {
                ShowProgressUI(true, "Loading next page...");
                var cancellationToken = OperationCancellationToken;

                // 既にキャッシュがあるか確認
                if (_currentPageIndex + 1 < _pageCache.Count)
                {
                    // キャッシュから取得（再クエリなし）
                    _currentPageIndex++;
                    var cachedData = _pageCache[_currentPageIndex];

                    // 累計ドキュメント数を再計算
                    _totalFetchedDocuments = 0;
                    for (int i = 0; i <= _currentPageIndex; i++)
                    {
                        _totalFetchedDocuments += _pageCache[i].Rows.Count;
                    }

                    _currentQueryMetrics = _pageQueryMetrics[_currentPageIndex];

                    await UpdateGridWithCachedPageData(cachedData);
                    UpdateStatusStrip(
                        _pageRequestCharges[_currentPageIndex],
                        cachedData.Rows.Count,
                        _currentPageIndex + 1,
                        _pageElapsedTimes[_currentPageIndex],
                        _pageCosmosLatencies[_currentPageIndex]);
                }
                else
                {
                    // 新しいページをCosmos DBから取得
                    if (_currentPageIndex >= _pageContinuationTokens.Count)
                    {
                        MessageBox.Show("No more pages available.", "Info");
                        return;
                    }

                    var continuationToken = _pageContinuationTokens[_currentPageIndex];
                    if (string.IsNullOrEmpty(continuationToken))
                    {
                        MessageBox.Show("No more pages available.", "Info");
                        return;
                    }

                    var query = BuildQuery(GetCurrentQueryText(), GetMaxItemCount());
                    var result = await _cosmosDBService.FetchDataPageAsync(query, GetPageSize(), continuationToken, _currentPageIndex + 2, cancellationToken);

                    // ページをキャッシュに追加（サイズ制限付き）
                    AddToPageCache(result.Data.Copy());
                    _pageContinuationTokens.Add(result.ContinuationToken);
                    _pageRequestCharges.Add(result.TotalRequestCharge);
                    _pageElapsedTimes.Add(result.ElapsedMilliseconds);
                    _pageCosmosLatencies.Add(result.CosmosLatencyMilliseconds);
                    _pageQueryMetrics.Add(result.QueryMetricsPerPartition);
                    _currentPageIndex++;

                    // 累計ドキュメント数を更新
                    _totalFetchedDocuments += result.DocumentCount;

                    // データを表示
                    await UpdateGridWithPageData(result);

                    UpdateStatusStrip(result.TotalRequestCharge, result.DocumentCount, result.PageCount, result.ElapsedMilliseconds, result.CosmosLatencyMilliseconds);
                }

                // ボタンの状態を更新
                UpdatePagingButtons();
            }
            catch (OperationCanceledException) when (OperationCancellationToken.IsCancellationRequested)
            {
                // 取得前の状態は変更していないため、現在のページの表示をそのまま残す
                toolStripStatusLabel1.Text = "Canceled.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
            finally
            {
                ShowProgressUI(false);
            }
        }

        /// <summary>
        /// ページングボタンの有効/無効を更新
        /// </summary>
        private void UpdatePagingButtons()
        {
            if (!_isPagingMode)
            {
                buttonPrevPage.Enabled = false;
                buttonNextPage.Enabled = false;
                labelPageInfo.Text = "0 / 0";
                return;
            }

            buttonPrevPage.Enabled = _activeOperations == 0 && _currentPageIndex > 0;

            // 次へボタンの有効化条件
            bool currentPageCanHaveNextPage = _pageCache.Count <= _currentPageIndex ||
                _pageCache[_currentPageIndex].Rows.Count >= GetPageSize();
            bool hasMorePages = currentPageCanHaveNextPage &&
                                _currentPageIndex < _pageContinuationTokens.Count &&
                                !string.IsNullOrEmpty(_pageContinuationTokens[_currentPageIndex]);
            bool withinMaxLimit = _totalFetchedDocuments < GetMaxItemCount();
            buttonNextPage.Enabled = _activeOperations == 0 && hasMorePages && withinMaxLimit;

            labelPageInfo.Text = $"{_totalFetchedDocuments} / {GetMaxItemCount()}";
        }

        /// <summary>
        /// ページデータでDataGridViewを更新
        /// </summary>
        /// <param name="result">表示対象のページデータと実行結果情報</param>
        /// <returns>グリッド更新処理の完了を表す Task</returns>
        private async Task UpdateGridWithPageData(FetchDataResult result)
        {
            _currentQueryMetrics = result.QueryMetricsPerPartition;

            if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
            {
                MessageBox.Show(
                    $"Query execution failed.\n\nQuery:\n{result.ExecutedQuery}\n\nError:\n{result.ErrorMessage}",
                    "Query Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            dataGridViewResults.SuspendLayout();
            try
            {
                if (_virtualModeEnabled)
                {
                    // 仮想モードの場合
                    _originalDataTable = result.Data;
                    _virtualDataTable = result.Data;

                    ClearModificationMarks();

                    // カラム情報の設定
                    dataGridViewResults.Columns.Clear();
                    _columnNames = new List<string>();

                    foreach (DataColumn column in _virtualDataTable.Columns)
                    {
                        _columnNames.Add(column.ColumnName);
                        var col = new DataGridViewTextBoxColumn
                        {
                            Name = column.ColumnName,
                            HeaderText = column.ColumnName,
                            DataPropertyName = column.ColumnName
                        };
                        dataGridViewResults.Columns.Add(col);
                    }

                    // 行数を設定
                    dataGridViewResults.RowCount = _virtualDataTable.Rows.Count;

                    // 読み取り専用列の設定
                    await SetReadOnlyColumnsForVirtualMode();
                }
                else
                {
                    // 通常モードの場合
                    dataGridViewResults.DataSource = null;
                    SetReadOnlyColumns(result.Data);
                    dataGridViewResults.DataSource = result.Data;

                    ClearModificationMarks();
                }
            }
            finally
            {
                dataGridViewResults.ResumeLayout(true);
            }

            UpdateDetailsPane();
        }

        /// <summary>
        /// キャッシュされたページデータでDataGridViewを更新
        /// </summary>
        /// <param name="cachedData">表示対象のキャッシュ済みデータ</param>
        /// <returns>グリッド更新処理の完了を表す Task</returns>
        private async Task UpdateGridWithCachedPageData(DataTable cachedData)
        {
            dataGridViewResults.SuspendLayout();
            try
            {
                if (_virtualModeEnabled)
                {
                    _originalDataTable = cachedData;
                    _virtualDataTable = cachedData;

                    ClearModificationMarks();

                    // カラム情報の設定
                    dataGridViewResults.Columns.Clear();
                    _columnNames = new List<string>();

                    foreach (DataColumn column in _virtualDataTable.Columns)
                    {
                        _columnNames.Add(column.ColumnName);
                        var col = new DataGridViewTextBoxColumn
                        {
                            Name = column.ColumnName,
                            HeaderText = column.ColumnName,
                            DataPropertyName = column.ColumnName
                        };
                        dataGridViewResults.Columns.Add(col);
                    }

                    // 行数を設定
                    dataGridViewResults.RowCount = _virtualDataTable.Rows.Count;

                    // 読み取り専用列の設定
                    await SetReadOnlyColumnsForVirtualMode();
                }
                else
                {
                    dataGridViewResults.DataSource = null;
                    SetReadOnlyColumns(cachedData);
                    dataGridViewResults.DataSource = cachedData;

                    ClearModificationMarks();
                }
            }
            finally
            {
                dataGridViewResults.ResumeLayout(true);
            }

            UpdateDetailsPane();
        }

        /// <summary>
        /// Query Metrics をステータスバーに反映し、右ペインには選択行の JSON のみを表示する
        /// </summary>
        /// <param name="jsonObject">選択中行の JSON オブジェクト</param>
        private void UpdateDetailsPane(JObject jsonObject = null)
        {
            UpdateQueryMetricsStatusBar(_currentQueryMetrics);

            if (jsonObject == null)
            {
                _jsonData.Text = string.Empty;
                return;
            }

            _jsonData.Text = JsonConvert.SerializeObject(jsonObject, Formatting.Indented);
        }

        /// <summary>
        /// Query Metrics の集計値をステータスバーに表示する
        /// </summary>
        /// <param name="metrics">パーティション単位の Query Metrics</param>
        private void UpdateQueryMetricsStatusBar(IReadOnlyList<QueryMetricsPerPartitionRecord> metrics)
        {
            if (metrics == null || metrics.Count == 0)
            {
                toolStripStatusLabel5.Text = string.Empty;
                toolStripStatusLabel6.Text = string.Empty;
                toolStripStatusLabel7.Text = string.Empty;
                toolStripStatusLabel8.Text = string.Empty;
                toolStripStatusLabel9.Text = string.Empty;
                toolStripStatusLabel10.Text = string.Empty;
                toolStripStatusLabel11.Text = string.Empty;
                toolStripStatusLabel12.Text = string.Empty;
                return;
            }

            long retrievedDocs = 0;
            long retrievedBytes = 0;
            long outputDocs = 0;
            long outputBytes = 0;
            long indexHits = 0;
            double indexLookup = 0;
            double docLoad = 0;
            double queryExec = 0;
            foreach (var m in metrics)
            {
                retrievedDocs += m.RetrievedDocumentCount;
                retrievedBytes += m.RetrievedDocumentSizeInBytes;
                outputDocs += m.OutputDocumentCount;
                outputBytes += m.OutputDocumentSizeInBytes;
                indexHits += m.IndexHitDocumentCount;
                indexLookup += m.IndexLookupTimeMilliseconds;
                docLoad += m.DocumentLoadTimeMilliseconds;
                queryExec += m.QueryEngineExecutionTimeMilliseconds;
            }

            toolStripStatusLabel5.Text = $"Retrieved: {retrievedDocs}";
            toolStripStatusLabel6.Text = $"Output: {outputDocs}";
            toolStripStatusLabel7.Text = $"Index hits: {indexHits}";
            toolStripStatusLabel8.Text = $"Index lookup: {indexLookup:F2} ms";
            toolStripStatusLabel9.Text = $"Doc load: {docLoad:F2} ms";
            toolStripStatusLabel10.Text = $"Query exec: {queryExec:F2} ms";
            toolStripStatusLabel11.Text = $"Retrieved size: {FormatBytes(retrievedBytes)}";
            toolStripStatusLabel12.Text = $"Output size: {FormatBytes(outputBytes)}";
        }

        /// <summary>
        /// バイト数を表示用のサイズ文字列に変換する
        /// </summary>
        /// <param name="bytes">変換対象のバイト数</param>
        /// <returns>KB または MB を含む表示用文字列</returns>
        private string FormatBytes(long bytes)
        {
            if (bytes >= 1024 * 1024)
                return $"{bytes / (1024.0 * 1024):F2} MB";
            if (bytes >= 1024)
                return $"{bytes / 1024.0:F1} KB";
            return $"{bytes} B";
        }

        /// <summary>
        /// ステータスバー上の全メトリクス文字列をタブ区切りでクリップボードへコピーする
        /// </summary>
        /// <param name="sender">イベントの送信元オブジェクト</param>
        /// <param name="e">イベントデータ</param>
        private void StatusLabel_Click(object sender, EventArgs e)
        {
            var texts = statusStrip1.Items
                .OfType<ToolStripStatusLabel>()
                .Select(l => l.Text)
                .Where(t => !string.IsNullOrEmpty(t));
            var all = string.Join("\t", texts);
            if (!string.IsNullOrEmpty(all))
            {
                Clipboard.SetText(all);
            }
        }

        /// <summary>
        /// Query Metrics を CSV 形式の文字列に整形する
        /// </summary>
        /// <param name="metrics">パーティション単位の Query Metrics</param>
        /// <returns>CSV 形式の文字列</returns>
        private string BuildQueryMetricsCsv(IReadOnlyList<QueryMetricsPerPartitionRecord> metrics)
        {
            if (metrics == null || metrics.Count == 0)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            builder.AppendLine("Partition key range id,Retrieved document count,Retrieved document size (in bytes),Output document count,Output document size (in bytes),Index hit document count,Index lookup time (ms),Document load time (ms),Query engine execution time (ms),System function execution time (ms),User defined function execution time (ms),Document write time (ms)");

            foreach (var metric in metrics)
            {
                builder.Append(metric.PartitionKeyRangeId);
                builder.Append(',');
                builder.Append(metric.RetrievedDocumentCount.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(metric.RetrievedDocumentSizeInBytes.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(metric.OutputDocumentCount.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(metric.OutputDocumentSizeInBytes.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(metric.IndexHitDocumentCount.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(metric.IndexLookupTimeMilliseconds.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(metric.DocumentLoadTimeMilliseconds.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(metric.QueryEngineExecutionTimeMilliseconds.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(metric.SystemFunctionExecutionTimeMilliseconds.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(metric.UserDefinedFunctionExecutionTimeMilliseconds.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.AppendLine(metric.DocumentWriteTimeMilliseconds.ToString(CultureInfo.InvariantCulture));
            }

            return builder.ToString().TrimEnd();
        }

        /// <summary>
        /// ページキャッシュにデータを追加する（サイズ制限付き）
        /// </summary>
        /// <param name="data">キャッシュするDataTable</param>
        private void AddToPageCache(DataTable data)
        {
            _pageCache.Add(data);

            // キャッシュサイズが上限を超えた場合、古いページを削除
            while (_pageCache.Count > MaxPageCacheSize)
            {
                _pageCache[0].Dispose();
                _pageCache.RemoveAt(0);
            }
        }
    }
}
