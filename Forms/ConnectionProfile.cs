namespace CosmosDBClient
{
    /// <summary>
    /// Cosmos DB の接続先プロファイルを表す
    /// </summary>
    public class ConnectionProfile
    {
        /// <summary>
        /// プロファイル名を取得または設定する
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Cosmos DB の接続文字列を取得または設定する
        /// </summary>
        public string ConnectionString { get; set; }

        /// <summary>
        /// 既定のデータベース名を取得または設定する
        /// </summary>
        public string DatabaseName { get; set; }

        /// <summary>
        /// 既定のコンテナ名を取得または設定する
        /// </summary>
        public string ContainerName { get; set; }

        /// <summary>
        /// コンボボックスに表示するプロファイル名を返す
        /// </summary>
        /// <returns>プロファイル名</returns>
        public override string ToString()
        {
            return Name ?? string.Empty;
        }

        /// <summary>
        /// このプロファイルの複製を作成する
        /// </summary>
        /// <returns>同じ値を持つ新しいプロファイル</returns>
        public ConnectionProfile Clone()
        {
            return new ConnectionProfile
            {
                Name = Name,
                ConnectionString = ConnectionString,
                DatabaseName = DatabaseName,
                ContainerName = ContainerName
            };
        }
    }
}
