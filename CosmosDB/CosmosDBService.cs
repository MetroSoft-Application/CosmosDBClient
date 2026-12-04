using System.Data;
using System.Net.Http;
using System.Reflection;
using Microsoft.Azure.Cosmos;
using Newtonsoft.Json.Linq;

namespace CosmosDBClient.CosmosDB
{
    /// <summary>
    /// CosmosDBに対する操作を行うサービスクラス
    /// </summary>
    public class CosmosDBService
    {
        /// <summary>
        /// ドキュメントのシステム項目一覧
        /// </summary>
        public readonly string[] systemColumns = { "id", "_etag", "_rid", "_self", "_attachments", "_ts" };

        private static readonly object _cosmosClientsLock = new object();
        private static readonly Dictionary<(string ConnectionString, bool BypassProxy), CosmosClient> _cosmosClients = new();
        private CosmosClient _cosmosClient;
        private readonly string _currentConnectionString;
        private bool _bypassProxy;
        private Database _cosmosDatabase;
        private Container _cosmosContainer;
        private RequestOptions _requestOptions;

        /// <summary>
        /// CosmosDBのクライアントオブジェクト
        /// </summary>
        public CosmosClient CosmosClient
        {
            get => _cosmosClient;
        }

        /// <summary>
        /// CosmosDBのデータベースオブジェクト
        /// </summary>
        public Database CosmosDatabase
        {
            get => _cosmosDatabase;
        }

        /// <summary>
        /// CosmosDBのコンテナオブジェクト
        /// </summary>
        public Container CosmosContainer
        {
            get => _cosmosContainer;
        }

        /// <summary>
        /// リクエストオプション
        /// </summary>
        public RequestOptions RequestOptions
        {
            get => _requestOptions;
            set => _requestOptions = value;
        }

        /// <summary>
        /// PriorityLevelを設定したQueryRequestOptionsを生成する
        /// </summary>
        /// <returns>QueryRequestOptionsオブジェクト</returns>
        private QueryRequestOptions CreateQueryRequestOptions()
        {
            return new QueryRequestOptions { PriorityLevel = _requestOptions.PriorityLevel };
        }

        /// <summary>
        /// PriorityLevelを設定したItemRequestOptionsを生成する
        /// </summary>
        /// <returns>ItemRequestOptionsオブジェクト</returns>
        private ItemRequestOptions CreateItemRequestOptions()
        {
            return new ItemRequestOptions { PriorityLevel = _requestOptions.PriorityLevel };
        }

        /// <summary>
        /// PriorityLevelを設定したContainerRequestOptionsを生成する
        /// </summary>
        /// <returns>ContainerRequestOptionsオブジェクト</returns>
        private ContainerRequestOptions CreateContainerRequestOptions()
        {
            return new ContainerRequestOptions { PriorityLevel = _requestOptions.PriorityLevel };
        }

        /// <summary>
        /// CosmosDBService クラスのコンストラクタ
        /// 接続のみを初期化し、Database や Container は選択しない
        /// </summary>
        /// <param name="connectionString">CosmosDBへの接続文字列</param>
        public CosmosDBService(string connectionString)
        {
            _currentConnectionString = connectionString;
            _cosmosClient = CreateCosmosClient(connectionString);

            // デフォルトのリクエストオプションを初期化
            _requestOptions = new RequestOptions();
            _requestOptions.PriorityLevel = PriorityLevel.Low;
        }

        /// <summary>
        /// CosmosDBService クラスのコンストラクタ
        /// </summary>
        /// <param name="connectionString">CosmosDBへの接続文字列</param>
        /// <param name="databaseName">データベース名</param>
        /// <param name="containerName">コンテナ名</param>
        public CosmosDBService(string connectionString, string databaseName, string containerName)
            : this(connectionString)
        {
            if (string.IsNullOrWhiteSpace(databaseName))
            {
                return;
            }

            // データベースの作成または取得（プロキシ認証エラー時はプロキシなしでリトライ）
            DatabaseResponse databaseResponse;
            try
            {
                databaseResponse = _cosmosClient.CreateDatabaseIfNotExistsAsync(databaseName).Result;
            }
            catch (Exception ex) when (!_bypassProxy && IsProxyAuthenticationError(ex))
            {
                _bypassProxy = true;
                _cosmosClient = CreateCosmosClient(connectionString);
                databaseResponse = _cosmosClient.CreateDatabaseIfNotExistsAsync(databaseName).Result;
            }

            _cosmosDatabase = databaseResponse.Database;

            if (!string.IsNullOrWhiteSpace(containerName))
            {
                SetContainerByName(containerName);
            }
        }

        /// <summary>
        /// アプリケーション終了時に共有クライアントを破棄する
        /// </summary>
        internal static void DisposeClients()
        {
            lock (_cosmosClientsLock)
            {
                foreach (var client in _cosmosClients.Values)
                {
                    client.Dispose();
                }
                _cosmosClients.Clear();
            }
        }

        /// <summary>
        /// 接続文字列とプロキシ設定が一致する CosmosClient を再利用する
        /// </summary>
        /// <param name="connectionString">CosmosDBへの接続文字列</param>
        /// <returns>CosmosClientオブジェクト</returns>
        private CosmosClient CreateCosmosClient(string connectionString)
        {
            lock (_cosmosClientsLock)
            {
                var cacheKey = (connectionString, _bypassProxy);
                if (_cosmosClients.TryGetValue(cacheKey, out var cachedClient))
                {
                    return cachedClient;
                }

                var cosmosClientOptions = new CosmosClientOptions
                {
                    ConnectionMode = ConnectionMode.Gateway
                };
                if (_bypassProxy)
                {
                    cosmosClientOptions.HttpClientFactory = () => new HttpClient(new HttpClientHandler { UseProxy = false });
                }

                var client = new CosmosClient(connectionString, cosmosClientOptions);
                _cosmosClients.Add(cacheKey, client);
                return client;
            }
        }

        /// <summary>
        /// プロキシ認証エラー（HTTP 407）かどうかを判定する
        /// </summary>
        /// <param name="ex">検査する例外</param>
        /// <returns>プロキシ認証エラーの場合はtrue</returns>
        private bool IsProxyAuthenticationError(Exception ex)
        {
            if (ex is AggregateException aggregate)
            {
                return aggregate.InnerExceptions.Any(IsProxyAuthenticationError);
            }
            if (ex.InnerException != null && IsProxyAuthenticationError(ex.InnerException))
            {
                return true;
            }
            if (ex is HttpRequestException httpEx &&
                (httpEx.StatusCode == System.Net.HttpStatusCode.ProxyAuthenticationRequired ||
                 httpEx.StatusCode == System.Net.HttpStatusCode.Forbidden))
            {
                return true;
            }
            var message = ex.Message ?? string.Empty;
            return message.Contains("407") || message.Contains("Proxy Authentication Required") ||
                   message.Contains("403") || message.Contains("Forbidden");
        }

        /// <summary>
        /// コンテナ名を指定してコンテナを設定する
        /// </summary>
        /// <param name="containerName">コンテナ名</param>
        public void SetContainerByName(string containerName)
        {
            if (string.IsNullOrWhiteSpace(containerName))
            {
                throw new ArgumentException("Container name cannot be null or empty.", nameof(containerName));
            }

            if (_cosmosDatabase == null)
            {
                throw new InvalidOperationException("Database is not selected.");
            }

            // コンテナの存在を確認
            var containerExists = DoesContainerExistAsync(containerName).GetAwaiter().GetResult();
            if (!containerExists)
            {
                throw new InvalidOperationException($"The container '{containerName}' does not exist in the database '{_cosmosDatabase.Id}'.");
            }

            // 指定されたコンテナ名でコンテナ参照を取得する
            _cosmosContainer = _cosmosDatabase.GetContainer(containerName);
        }

        /// <summary>
        /// 指定されたコンテナが存在するか確認する
        /// </summary>
        /// <param name="containerName">コンテナ名</param>
        /// <returns>コンテナが存在する場合はtrue、それ以外はfalse</returns>
        private async Task<bool> DoesContainerExistAsync(string containerName)
        {
            var requestOptions = CreateQueryRequestOptions();
            using (var iterator = _cosmosDatabase.GetContainerQueryIterator<ContainerProperties>(requestOptions: requestOptions))
            {
                while (iterator.HasMoreResults)
                {
                    foreach (var container in await iterator.ReadNextAsync().ConfigureAwait(false))
                    {
                        if (container.Id == containerName)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// CosmosDBからデータを取得し、ステータス情報を返す
        /// </summary>
        /// <param name="query">実行するクエリ文字列</param>
        /// <param name="maxItemCount">取得する最大アイテム数</param>
        /// <param name="cancellationToken">キャンセル通知（キャンセル時は OperationCanceledException を送出する）</param>
        /// <returns>データ取得結果を表す FetchDataResult オブジェクト</returns>
        public async Task<FetchDataResult> FetchDataWithStatusAsync(string query, int maxItemCount, CancellationToken cancellationToken = default)
        {
            var dataTable = new DataTable();
            var totalRequestCharge = 0d;
            var documentCount = 0;
            var pageCount = 0;
            var cosmosLatencyMilliseconds = 0L;
            var queryMetricsPerPartition = new List<QueryMetricsPerPartitionRecord>();
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var startTime = DateTime.UtcNow;

            string errorMessage = null;
            FeedIterator<dynamic> queryResultSetIterator = null;

            try
            {
                // クエリの定義と実行
                var queryDefinition = new QueryDefinition(query);
                var requestOptions = CreateQueryRequestOptions();
                requestOptions.MaxItemCount = maxItemCount;
                queryResultSetIterator = _cosmosContainer.GetItemQueryIterator<dynamic>(
                    queryDefinition,
                    requestOptions: requestOptions);

                // 結果の処理
                while (queryResultSetIterator.HasMoreResults)
                {
                    var currentResultSet = await queryResultSetIterator.ReadNextAsync(cancellationToken);

                    cosmosLatencyMilliseconds += GetCosmosDiagnosticsElapsedMilliseconds(currentResultSet.Diagnostics);
                    queryMetricsPerPartition.AddRange(GetQueryMetricsPerPartitionRecords(currentResultSet.Diagnostics));
                    pageCount++;
                    totalRequestCharge += currentResultSet.RequestCharge;
                    documentCount += currentResultSet.Count;

                    // データテーブルに結果を追加
                    foreach (var item in currentResultSet)
                    {
                        var token = JToken.Parse(item.ToString());
                        var jsonObject = token as JObject
                            ?? new JObject(new JProperty("$1", token));
                        AddRowToDataTable(jsonObject, dataTable);
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // キャンセルはエラーメッセージにせず、呼び出し元へ伝える
                throw;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
            }
            finally
            {
                stopwatch.Stop();
            }

            // パーティションキー情報を取得し、カラムの並び替えを実施する
            var pkPaths = await GetPartitionKeyPathsAsync();
            MoveSystemColumnsToEnd(dataTable, pkPaths);
            dataTable = ConvertNumericColumns(dataTable);

            var endTime = DateTime.UtcNow;
            var dataSizeInBytes = CalculateDataSize(dataTable);

            return new FetchDataResult(
                dataTable,
                totalRequestCharge,
                documentCount,
                pageCount,
                stopwatch.ElapsedMilliseconds,
                cosmosLatencyMilliseconds,
                errorMessage,
                query,
                dataSizeInBytes,
                startTime,
                endTime,
                queryMetricsPerPartition: queryMetricsPerPartition);
        }

        /// <summary>
        /// CosmosDBから1ページ分のデータを取得し、ステータス情報を返す
        /// </summary>
        /// <param name="query">実行するクエリ文字列</param>
        /// <param name="pageSize">1ページあたりの最大アイテム数</param>
        /// <param name="continuationToken">前のページから取得したContinuationToken</param>
        /// <param name="currentPageNumber">現在取得するページ番号</param>
        /// <param name="cancellationToken">キャンセル通知（キャンセル時は OperationCanceledException を送出する）</param>
        /// <returns>データ取得結果を表す FetchDataResult オブジェクト</returns>
        public async Task<FetchDataResult> FetchDataPageAsync(string query, int pageSize, string continuationToken = null, int currentPageNumber = 1, CancellationToken cancellationToken = default)
        {
            var dataTable = new DataTable();
            var totalRequestCharge = 0d;
            var documentCount = 0;
            var pageCount = 0;
            var cosmosLatencyMilliseconds = 0L;
            var queryMetricsPerPartition = new List<QueryMetricsPerPartitionRecord>();
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var startTime = DateTime.UtcNow;

            string errorMessage = null;
            string nextContinuationToken = null;

            try
            {
                // クエリの定義と実行
                var queryDefinition = new QueryDefinition(query);
                var requestOptions = CreateQueryRequestOptions();
                var requestedPageSize = Math.Max(1, pageSize);
                requestOptions.MaxItemCount = requestedPageSize;
                var queryResultSetIterator = _cosmosContainer.GetItemQueryIterator<dynamic>(
                    queryDefinition,
                    continuationToken,
                    requestOptions);

                // Cosmos DBは指定件数より少ない件数を1回の応答で返すことがあるため、
                // 指定されたページ件数に達するか、結果を最後まで読み終えるまで取得する。
                while (queryResultSetIterator.HasMoreResults && dataTable.Rows.Count < requestedPageSize)
                {
                    var currentResultSet = await queryResultSetIterator.ReadNextAsync(cancellationToken);

                    cosmosLatencyMilliseconds += GetCosmosDiagnosticsElapsedMilliseconds(currentResultSet.Diagnostics);
                    queryMetricsPerPartition.AddRange(GetQueryMetricsPerPartitionRecords(currentResultSet.Diagnostics));
                    pageCount = currentPageNumber;
                    totalRequestCharge += currentResultSet.RequestCharge;
                    documentCount += currentResultSet.Count;
                    nextContinuationToken = currentResultSet.ContinuationToken;

                    // データテーブルに結果を追加
                    foreach (var item in currentResultSet)
                    {
                        var token = JToken.Parse(item.ToString());
                        var jsonObject = token as JObject
                            ?? new JObject(new JProperty("$1", token));
                        AddRowToDataTable(jsonObject, dataTable);
                    }
                }

                // すべての結果を読み終えている場合は、次ページがないことを明示する。
                if (!queryResultSetIterator.HasMoreResults)
                {
                    nextContinuationToken = null;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // キャンセルはエラーメッセージにせず、呼び出し元へ伝える
                throw;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
            }
            finally
            {
                stopwatch.Stop();
            }

            // パーティションキー情報を取得し、カラムの並び替えを実施する
            var pkPaths = await GetPartitionKeyPathsAsync();
            MoveSystemColumnsToEnd(dataTable, pkPaths);
            dataTable = ConvertNumericColumns(dataTable);

            var endTime = DateTime.UtcNow;
            var dataSizeInBytes = CalculateDataSize(dataTable);

            return new FetchDataResult(
                dataTable,
                totalRequestCharge,
                documentCount,
                pageCount,
                stopwatch.ElapsedMilliseconds,
                cosmosLatencyMilliseconds,
                errorMessage,
                query,
                dataSizeInBytes,
                startTime,
                endTime,
                nextContinuationToken,
                queryMetricsPerPartition);
        }

        /// <summary>
        /// Cosmos SDK の Diagnostics からクライアント観測の経過時間を取得する
        /// </summary>
        /// <param name="diagnostics">Cosmos SDK の診断情報</param>
        /// <returns>経過時間（ミリ秒）</returns>
        private long GetCosmosDiagnosticsElapsedMilliseconds(CosmosDiagnostics diagnostics)
        {
            if (diagnostics == null)
            {
                return 0;
            }

            return (long)diagnostics.GetClientElapsedTime().TotalMilliseconds;
        }

        /// <summary>
        /// Cosmos SDK の Diagnostics からパーティション単位の Query Metrics 生データを取得する
        /// </summary>
        /// <param name="diagnostics">Cosmos SDK の診断情報</param>
        /// <returns>パーティション単位の Query Metrics 一覧</returns>
        public IReadOnlyList<QueryMetricsPerPartitionRecord> GetQueryMetricsPerPartitionRecords(CosmosDiagnostics diagnostics)
        {
            if (diagnostics == null)
            {
                return Array.Empty<QueryMetricsPerPartitionRecord>();
            }

            var queryMetrics = diagnostics.GetQueryMetrics();
            if (queryMetrics?.PartitionedMetrics == null || queryMetrics.PartitionedMetrics.Count == 0)
            {
                return Array.Empty<QueryMetricsPerPartitionRecord>();
            }

            var records = new List<QueryMetricsPerPartitionRecord>(queryMetrics.PartitionedMetrics.Count);
            foreach (var partitionedMetric in queryMetrics.PartitionedMetrics)
            {
                var serverSideMetrics = partitionedMetric.ServerSideMetrics;
                var runtimeExecutionTimes = GetMemberValue(serverSideMetrics, "RuntimeExecutionTimes");

                var retrievedDocumentCount = serverSideMetrics.RetrievedDocumentCount;
                records.Add(new QueryMetricsPerPartitionRecord(
                    partitionedMetric.PartitionKeyRangeId?.ToString() ?? partitionedMetric.FeedRange ?? string.Empty,
                    retrievedDocumentCount,
                    serverSideMetrics.RetrievedDocumentSize,
                    serverSideMetrics.OutputDocumentCount,
                    serverSideMetrics.OutputDocumentSize,
                    CalculateIndexHitDocumentCount(retrievedDocumentCount, serverSideMetrics.IndexHitRatio),
                    serverSideMetrics.IndexLookupTime.TotalMilliseconds,
                    serverSideMetrics.DocumentLoadTime.TotalMilliseconds,
                    GetTimeSpanMemberValue(runtimeExecutionTimes, "QueryEngineExecutionTime").TotalMilliseconds,
                    GetTimeSpanMemberValue(runtimeExecutionTimes, "SystemFunctionExecutionTime").TotalMilliseconds,
                    GetTimeSpanMemberValue(runtimeExecutionTimes, "UserDefinedFunctionExecutionTime").TotalMilliseconds,
                    serverSideMetrics.DocumentWriteTime.TotalMilliseconds));
            }

            return records;
        }

        /// <summary>
        /// 指定オブジェクトからプロパティまたはフィールドの値を取得する
        /// </summary>
        /// <param name="target">対象オブジェクト</param>
        /// <param name="memberName">メンバー名</param>
        /// <returns>取得した値</returns>
        private object GetMemberValue(object target, string memberName)
        {
            if (target == null || string.IsNullOrWhiteSpace(memberName))
            {
                return null;
            }

            var bindingFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var targetType = target.GetType();

            var property = targetType.GetProperty(memberName, bindingFlags);
            if (property != null)
            {
                return property.GetValue(target);
            }

            var field = targetType.GetField(memberName, bindingFlags);
            if (field != null)
            {
                return field.GetValue(target);
            }

            var backingField = targetType.GetField($"<{memberName}>k__BackingField", bindingFlags);
            return backingField?.GetValue(target);
        }

        /// <summary>
        /// 指定オブジェクトから TimeSpan 値を取得する
        /// </summary>
        /// <param name="target">対象オブジェクト</param>
        /// <param name="memberName">メンバー名</param>
        /// <returns>TimeSpan 値</returns>
        private TimeSpan GetTimeSpanMemberValue(object target, string memberName)
        {
            var value = GetMemberValue(target, memberName);
            return value is TimeSpan timeSpan ? timeSpan : TimeSpan.Zero;
        }

        /// <summary>
        /// IndexHitRatio から Index hit document count を算出する
        /// </summary>
        /// <param name="retrievedDocumentCount">取得ドキュメント数</param>
        /// <param name="indexHitRatio">インデックスヒット率</param>
        /// <returns>推定インデックスヒット件数</returns>
        private long CalculateIndexHitDocumentCount(long retrievedDocumentCount, double indexHitRatio)
        {
            if (retrievedDocumentCount <= 0 || indexHitRatio <= 0)
            {
                return 0;
            }

            return (long)Math.Round(retrievedDocumentCount * indexHitRatio, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// DataTableのデータサイズを計算する
        /// </summary>
        /// <param name="dataTable">データテーブル</param>
        /// <returns>データサイズ（バイト単位）</returns>
        private long CalculateDataSize(DataTable dataTable)
        {
            long size = 0;

            foreach (DataRow row in dataTable.Rows)
            {
                foreach (var item in row.ItemArray)
                {
                    if (item != null)
                    {
                        size += System.Text.Encoding.UTF8.GetByteCount(item.ToString());
                    }
                }
            }

            return size;
        }

        /// <summary>
        /// DataTableのカラムを並び替え、システムカラムを最後に移動する
        /// カラム順序: id → パーティションキー → ユーザープロパティ → システムプロパティ
        /// </summary>
        /// <param name="dataTable">並び替え対象のDataTable</param>
        /// <param name="partitionKeyPaths">パーティションキーのパス配列（省略可）</param>
        public void MoveSystemColumnsToEnd(DataTable dataTable, string[] partitionKeyPaths = null)
        {
            if (dataTable.Columns.Count == 0)
            {
                return;
            }

            // アンダースコアで始まるシステムカラムを取得（DataTableに存在するもののみ）
            var systemColumnSet = new HashSet<string>(systemColumns.Where(c => c.StartsWith("_") && dataTable.Columns.Contains(c)));

            // パーティションキーのセットを作成
            var pkSet = new HashSet<string>(partitionKeyPaths ?? Array.Empty<string>());

            // カラムを分類
            var idColumns = new List<string>();
            var pkColumns = new List<string>();
            var userColumns = new List<string>();
            var sysColumns = new List<string>();

            foreach (DataColumn col in dataTable.Columns)
            {
                if (col.ColumnName == "id")
                {
                    idColumns.Add(col.ColumnName);
                }
                else if (systemColumnSet.Contains(col.ColumnName))
                {
                    sysColumns.Add(col.ColumnName);
                }
                else if (pkSet.Contains(col.ColumnName))
                {
                    pkColumns.Add(col.ColumnName);
                }
                else
                {
                    userColumns.Add(col.ColumnName);
                }
            }

            // id → パーティションキー → ユーザープロパティ → システムプロパティ の順に並び替え
            var columnOrder = idColumns.Concat(pkColumns).Concat(userColumns).Concat(sysColumns).ToList();

            for (int i = 0; i < columnOrder.Count; i++)
            {
                dataTable.Columns[columnOrder[i]].SetOrdinal(i);
            }
        }

        /// <summary>
        /// コンテナのパーティションキーパスを取得する
        /// </summary>
        /// <returns>パーティションキーのフィールド名配列</returns>
        public async Task<string[]> GetPartitionKeyPathsAsync()
        {
            var containerProperties = await GetContainerPropertiesAsync();
            return containerProperties.PartitionKeyPaths.Select(p => p.Trim('/')).ToArray();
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

                // 日付項目をJSTに変換してフォーマット（年月日を含む文字列のみ対象）
                var strValue = property.Value?.ToString();
                if (strValue != null &&
                    System.Text.RegularExpressions.Regex.IsMatch(strValue, @"\d{4}-\d{2}-\d{2}") &&
                    DateTime.TryParse(strValue, out var dateValue))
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
        /// レコードをアップサートする
        /// </summary>
        /// <typeparam name="T">レコードの型</typeparam>
        /// <param name="jsonObject">アップサートするレコード</param>
        /// <param name="partitionKey">パーティションキー</param>
        /// <param name="cancellationToken">キャンセル通知</param>
        /// <returns>アップサートの結果</returns>
        public async Task<ItemResponse<T>> UpsertItemAsync<T>(T jsonObject, PartitionKey partitionKey, CancellationToken cancellationToken = default)
        {
            var requestOptions = CreateItemRequestOptions();
            return await _cosmosContainer.UpsertItemAsync(jsonObject, partitionKey, requestOptions, cancellationToken);
        }

        /// <summary>
        /// レコードを削除する
        /// </summary>
        /// <typeparam name="T">レコードの型</typeparam>
        /// <param name="id">削除するアイテムのID</param>
        /// <param name="partitionKey">パーティションキー</param>
        /// <param name="cancellationToken">キャンセル通知</param>
        /// <returns>削除の結果</returns>
        public async Task<ItemResponse<T>> DeleteItemAsync<T>(string id, PartitionKey partitionKey, CancellationToken cancellationToken = default)
        {
            var requestOptions = CreateItemRequestOptions();
            return await _cosmosContainer.DeleteItemAsync<T>(id, partitionKey, requestOptions, cancellationToken);
        }

        /// <summary>
        /// レコードを削除する。429 (Too Many Requests) の場合は待機して成功するかキャンセルされるまで再試行する
        /// </summary>
        /// <param name="id">削除するアイテムのID</param>
        /// <param name="partitionKey">パーティションキー</param>
        /// <param name="onThrottled">429 を受けて再試行するたびに呼び出される処理</param>
        /// <param name="cancellationToken">キャンセル通知</param>
        /// <returns>削除処理の完了を表す Task</returns>
        public async Task DeleteItemWithThrottlingRetryAsync(string id, PartitionKey partitionKey, Action onThrottled, CancellationToken cancellationToken)
        {
            while (true)
            {
                try
                {
                    var requestOptions = CreateItemRequestOptions();
                    await _cosmosContainer.DeleteItemAsync<object>(id, partitionKey, requestOptions, cancellationToken);
                    return;
                }
                catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    onThrottled?.Invoke();

                    // サーバーが指定した待機時間に従う。指定がない場合は 1 秒待機する
                    var delay = ex.RetryAfter is TimeSpan retryAfter && retryAfter > TimeSpan.Zero
                        ? retryAfter
                        : TimeSpan.FromSeconds(1);
                    await Task.Delay(delay, cancellationToken);
                }
            }
        }

        /// <summary>
        /// コンテナのプロパティを取得する
        /// </summary>
        /// <returns>ContainerPropertiesオブジェクト</returns>
        public async Task<ContainerProperties> GetContainerPropertiesAsync()
        {
            var requestOptions = CreateContainerRequestOptions();
            return await _cosmosContainer.ReadContainerAsync(requestOptions);
        }

        /// <summary>
        /// CosmosDBアカウント内のデータベース一覧を取得する
        /// </summary>
        /// <returns>データベース名のリスト</returns>
        public async Task<List<string>> GetDatabaseNamesAsync()
        {
            try
            {
                return await GetDatabaseNamesCoreAsync();
            }
            catch (Exception ex) when (!_bypassProxy && IsProxyAuthenticationError(ex))
            {
                _bypassProxy = true;
                _cosmosClient = CreateCosmosClient(_currentConnectionString);
                return await GetDatabaseNamesCoreAsync();
            }
        }

        /// <summary>
        /// CosmosDBアカウント内のデータベース一覧を取得する本体処理
        /// </summary>
        /// <returns>データベース名のリスト</returns>
        private async Task<List<string>> GetDatabaseNamesCoreAsync()
        {
            var databases = new List<string>();
            var requestOptions = CreateQueryRequestOptions();
            using (var iterator = _cosmosClient.GetDatabaseQueryIterator<DatabaseProperties>(requestOptions: requestOptions))
            {
                while (iterator.HasMoreResults)
                {
                    foreach (var database in await iterator.ReadNextAsync())
                    {
                        databases.Add(database.Id);
                    }
                }
            }

            return databases;
        }

        /// <summary>
        /// 指定されたデータベースのコンテナ一覧を取得する
        /// </summary>
        /// <returns>コンテナ名のリスト</returns>
        public async Task<List<string>> GetContainerNamesAsync()
        {
            var containers = new List<string>();
            var database = _cosmosDatabase;
            if (database == null)
            {
                if (_cosmosContainer != null)
                {
                    database = _cosmosClient.GetDatabase(_cosmosContainer.Database.Id);
                }
                else
                {
                    throw new InvalidOperationException("Database is not selected.");
                }
            }

            var requestOptions = CreateQueryRequestOptions();
            using (var iterator = database.GetContainerQueryIterator<ContainerProperties>(requestOptions: requestOptions))
            {
                while (iterator.HasMoreResults)
                {
                    foreach (var container in await iterator.ReadNextAsync())
                    {
                        containers.Add(container.Id);
                    }
                }
            }
            return containers;
        }

        /// <summary>
        /// パーティションキーを解決する
        /// </summary>
        /// <param name="jsonObject">JSONオブジェクト</param>
        /// <returns>パーティションキー</returns>
        public async Task<PartitionKey> ResolvePartitionKeyAsync(JObject jsonObject)
        {
            var requestOptions = CreateContainerRequestOptions();
            var containerProperties = await _cosmosContainer.ReadContainerAsync(requestOptions);
            return BuildPartitionKey(jsonObject, containerProperties.Resource.PartitionKeyPaths);
        }

        /// <summary>
        /// 取得済みのパーティションキーパスを使ってパーティションキーを構築する
        /// </summary>
        /// <param name="jsonObject">JSONオブジェクト</param>
        /// <param name="partitionKeyPaths">パーティションキーパス</param>
        /// <returns>パーティションキー</returns>
        public PartitionKey BuildPartitionKey(JObject jsonObject, IEnumerable<string> partitionKeyPaths)
        {
            var partitionKeyBuilder = new PartitionKeyBuilder();

            foreach (var path in partitionKeyPaths)
            {
                var token = jsonObject.SelectToken(path.Trim('/'));
                if (token == null)
                {
                    // フィールド自体が存在しない (undefined)
                    partitionKeyBuilder.AddNoneType();
                }
                else if (token.Type == JTokenType.Null)
                {
                    // フィールドは存在するが値が JSON null
                    partitionKeyBuilder.AddNullValue();
                }
                else
                {
                    partitionKeyBuilder.Add(token.ToString());
                }
            }

            return partitionKeyBuilder.Build();
        }

        /// <summary>
        /// PartitionKeyに対応するフィールド名と値を取得し、改行して表示するための文字列を構築する
        /// </summary>
        /// <param name="jsonObject">パースされたJSONオブジェクト</param>
        /// <returns>PartitionKeyに対応するフィールド名と値を改行で連結した文字列</returns>
        public string GetPartitionKeyValues(JObject jsonObject)
        {
            return GetPartitionKeyValuesAsync(jsonObject).GetAwaiter().GetResult();
        }

        /// <summary>
        /// PartitionKeyに対応するフィールド名と値を取得し、改行して表示するための文字列を構築する
        /// </summary>
        /// <param name="jsonObject">パースされたJSONオブジェクト</param>
        /// <returns>PartitionKeyに対応するフィールド名と値を改行で連結した文字列</returns>
        public async Task<string> GetPartitionKeyValuesAsync(JObject jsonObject)
        {
            var requestOptions = CreateContainerRequestOptions();
            var containerProperties = await _cosmosContainer.ReadContainerAsync(requestOptions);
            var partitionKeyPaths = containerProperties.Resource.PartitionKeyPaths;

            return string.Join("\n", partitionKeyPaths.Select(path =>
            {
                var key = jsonObject.SelectToken(path.Trim('/'))?.ToString();
                return $"{path.Trim('/')}: {key}";
            }));
        }

        /// <summary>
        /// 型判定でサンプリングする最大行数
        /// </summary>
        private const int TypeDetectionSampleSize = 200;

        /// <summary>
        /// 先頭ゼロを含む文字列は識別子である可能性が高いため、数値列へ変換しない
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
        /// DataTable の列値を先頭 <see cref="TypeDetectionSampleSize"/> 行のサンプリングで検査し、
        /// 数値列を long または double 型に変換した新しい DataTable を返す
        /// </summary>
        /// <param name="source">変換元の DataTable</param>
        /// <returns>数値列を適切な型に変換した DataTable</returns>
        public DataTable ConvertNumericColumns(DataTable source)
        {
            if (source.Rows.Count == 0)
            {
                return source;
            }

            // 各列の型を判定
            var columnTypes = new Type[source.Columns.Count];
            for (int i = 0; i < source.Columns.Count; i++)
            {
                columnTypes[i] = DetectColumnType(source, i);
            }

            // 変換が不要な場合はそのまま返す
            if (columnTypes.All(t => t == typeof(string)))
            {
                return source;
            }

            // 新しい DataTable を構築
            var result = new DataTable();
            for (int i = 0; i < source.Columns.Count; i++)
            {
                result.Columns.Add(source.Columns[i].ColumnName, columnTypes[i]);
            }

            foreach (DataRow row in source.Rows)
            {
                var newRow = result.NewRow();
                for (int i = 0; i < source.Columns.Count; i++)
                {
                    var val = row[i]?.ToString();
                    if (string.IsNullOrEmpty(val))
                    {
                        newRow[i] = DBNull.Value;
                    }
                    else if (columnTypes[i] == typeof(long))
                    {
                        newRow[i] = long.TryParse(val, out var l) ? (object)l : DBNull.Value;
                    }
                    else if (columnTypes[i] == typeof(double))
                    {
                        newRow[i] = double.TryParse(val, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out var d)
                            ? (object)d : DBNull.Value;
                    }
                    else
                    {
                        newRow[i] = val;
                    }
                }
                result.Rows.Add(newRow);
            }

            return result;
        }

        /// <summary>
        /// DataTable の指定列を先頭 <see cref="TypeDetectionSampleSize"/> 行のサンプリングで判定し、適切な型を返す
        /// </summary>
        /// <param name="table">判定対象の DataTable</param>
        /// <param name="columnIndex">判定対象の列インデックス</param>
        /// <returns>列に適用すべき型</returns>
        private Type DetectColumnType(DataTable table, int columnIndex)
        {
            bool allLong = true;
            bool allDouble = true;
            bool hasValue = false;
            int checked_ = 0;

            foreach (DataRow row in table.Rows)
            {
                if (checked_ >= TypeDetectionSampleSize)
                {
                    break;
                }

                var val = row[columnIndex]?.ToString();
                if (string.IsNullOrEmpty(val))
                {
                    continue;
                }

                if (HasSignificantLeadingZeros(val))
                {
                    return typeof(string);
                }

                hasValue = true;
                checked_++;

                if (allLong && !long.TryParse(val, out _))
                {
                    allLong = false;
                }

                if (!double.TryParse(val, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out _))
                {
                    allDouble = false;
                    break;
                }
            }

            if (!hasValue || !allDouble)
            {
                return typeof(string);
            }

            if (allLong)
            {
                return typeof(long);
            }

            return typeof(double);
        }
    }
}
