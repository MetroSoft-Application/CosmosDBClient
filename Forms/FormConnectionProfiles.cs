using System.Drawing;

namespace CosmosDBClient
{
    /// <summary>
    /// Cosmos DB の接続先プロファイルを管理するフォーム
    /// </summary>
    public class FormConnectionProfiles : Form
    {
        /// <summary>
        /// このフォームで編集するプロファイルの作業用コピー
        /// </summary>
        private readonly List<ConnectionProfile> _profiles;

        /// <summary>
        /// プロファイル一覧を表示するリストコントロール
        /// </summary>
        private readonly ListBox _listProfiles;

        /// <summary>
        /// プロファイル名を編集するテキストボックス
        /// </summary>
        private readonly TextBox _textBoxName;

        /// <summary>
        /// 接続文字列を編集するテキストボックス
        /// </summary>
        private readonly TextBox _textBoxConnectionString;

        /// <summary>
        /// 既定のデータベース名を編集するテキストボックス
        /// </summary>
        private readonly TextBox _textBoxDatabaseName;

        /// <summary>
        /// 既定のコンテナ名を編集するテキストボックス
        /// </summary>
        private readonly TextBox _textBoxContainerName;

        /// <summary>
        /// 新しいプロファイルを作成するボタン
        /// </summary>
        private readonly Button _buttonNew;

        /// <summary>
        /// 現在の編集内容を保存するボタン
        /// </summary>
        private readonly Button _buttonSave;

        /// <summary>
        /// 選択中のプロファイルを削除するボタン
        /// </summary>
        private readonly Button _buttonDelete;

        /// <summary>
        /// フォームの変更を確定するボタン
        /// </summary>
        private readonly Button _buttonOk;

        /// <summary>
        /// フォームの変更を取り消すボタン
        /// </summary>
        private readonly Button _buttonCancel;

        /// <summary>
        /// 編集欄へ値を設定している間の選択イベントを抑制するフラグ
        /// </summary>
        private bool _isLoadingProfile;

        /// <summary>
        /// フォーム確定後の編集済みプロファイル一覧を取得する
        /// </summary>
        public IReadOnlyList<ConnectionProfile> Profiles => _profiles;

        /// <summary>
        /// フォーム確定時に選択されていたプロファイル名を取得する
        /// </summary>
        public string SelectedProfileName { get; private set; }

        /// <summary>
        /// 接続先プロファイル管理フォームを初期化する
        /// </summary>
        /// <param name="profiles">編集対象のプロファイル一覧</param>
        /// <param name="selectedProfileName">初期選択するプロファイル名</param>
        public FormConnectionProfiles(IEnumerable<ConnectionProfile> profiles, string selectedProfileName)
        {
            _profiles = (profiles ?? Enumerable.Empty<ConnectionProfile>())
                .Select(profile => profile.Clone())
                .ToList();

            Text = "Connection Profiles";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Yu Gothic UI", 9F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(720, 360);
            Padding = new Padding(8);

            var rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = SystemColors.Control,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220F));
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 10F));
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            Controls.Add(rootLayout);

            var profilesGroupBox = CreateGroupBox("Profiles");
            rootLayout.Controls.Add(profilesGroupBox, 0, 0);

            var profilesLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = SystemColors.Control,
                Margin = Padding.Empty,
                Padding = new Padding(4)
            };
            profilesLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 4F));
            profilesLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            profilesLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            profilesLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 4F));
            profilesGroupBox.Controls.Add(profilesLayout);

            _listProfiles = new ListBox
            {
                Dock = DockStyle.Fill,
                DisplayMember = nameof(ConnectionProfile.Name),
                IntegralHeight = false,
                Margin = new Padding(0, 0, 0, 6)
            };
            _listProfiles.SelectedIndexChanged += listProfiles_SelectedIndexChanged;
            profilesLayout.Controls.Add(_listProfiles, 0, 1);

            var profileButtonPanel = new FlowLayoutPanel
            {
                AutoSize = false,
                BackColor = SystemColors.Control,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = Padding.Empty,
                Padding = new Padding(0, 0, 0, 0),
                WrapContents = false
            };
            profilesLayout.Controls.Add(profileButtonPanel, 0, 2);

            _buttonNew = CreateButton("New", 58);
            _buttonNew.Click += buttonNew_Click;
            _buttonSave = CreateButton("Save", 58);
            _buttonSave.Click += buttonSave_Click;
            _buttonDelete = CreateButton("Delete", 62);
            _buttonDelete.Click += buttonDelete_Click;
            profileButtonPanel.Controls.Add(_buttonNew);
            profileButtonPanel.Controls.Add(_buttonSave);
            profileButtonPanel.Controls.Add(_buttonDelete);

            var settingsGroupBox = CreateGroupBox("Profile Settings");
            rootLayout.Controls.Add(settingsGroupBox, 2, 0);

            var settingsLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = SystemColors.Control,
                Margin = Padding.Empty,
                Padding = new Padding(8, 4, 8, 4)
            };
            settingsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            settingsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            settingsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 4F));
            settingsGroupBox.Controls.Add(settingsLayout);

            var fieldsLayout = new TableLayoutPanel
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                ColumnCount = 2,
                Dock = DockStyle.Top,
                Height = 140,
                RowCount = 4,
                BackColor = SystemColors.Control,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            fieldsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 124F));
            fieldsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (var row = 0; row < 4; row++)
            {
                fieldsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35F));
            }
            settingsLayout.Controls.Add(fieldsLayout, 0, 0);

            _textBoxName = CreateEditorTextBox();
            _textBoxConnectionString = CreateEditorTextBox();
            _textBoxConnectionString.UseSystemPasswordChar = true;
            _textBoxDatabaseName = CreateEditorTextBox();
            _textBoxContainerName = CreateEditorTextBox();
            AddFieldRow(fieldsLayout, 0, "Name", _textBoxName);
            AddFieldRow(fieldsLayout, 1, "Connection String", _textBoxConnectionString);
            AddFieldRow(fieldsLayout, 2, "Database", _textBoxDatabaseName);
            AddFieldRow(fieldsLayout, 3, "Container", _textBoxContainerName);

            var dialogButtonPanel = new FlowLayoutPanel
            {
                AutoSize = false,
                BackColor = SystemColors.Control,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                Margin = Padding.Empty,
                Padding = new Padding(0, 4, 0, 0),
                WrapContents = false
            };
            settingsLayout.Controls.Add(dialogButtonPanel, 0, 1);

            _buttonOk = CreateButton("OK", 76);
            _buttonOk.DialogResult = DialogResult.OK;
            _buttonOk.Click += buttonOk_Click;
            _buttonCancel = CreateButton("Cancel", 76);
            _buttonCancel.DialogResult = DialogResult.Cancel;
            dialogButtonPanel.Controls.Add(_buttonOk);
            dialogButtonPanel.Controls.Add(_buttonCancel);

            AcceptButton = _buttonOk;
            CancelButton = _buttonCancel;

            foreach (var profile in _profiles)
            {
                _listProfiles.Items.Add(profile);
            }

            if (_profiles.Count > 0)
            {
                var selectedIndex = _profiles.FindIndex(profile =>
                    string.Equals(profile.Name, selectedProfileName, StringComparison.Ordinal));
                _listProfiles.SelectedIndex = selectedIndex >= 0 ? selectedIndex : 0;
            }
            else
            {
                PrepareNewProfile();
            }
        }

        /// <summary>
        /// 標準配色のグループボックスを作成する
        /// </summary>
        /// <param name="text">グループボックスの見出し</param>
        /// <returns>作成したグループボックス</returns>
        private static GroupBox CreateGroupBox(string text)
        {
            return new GroupBox
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                TabStop = false,
                Text = text
            };
        }

        /// <summary>
        /// 標準配色のボタンを作成する
        /// </summary>
        /// <param name="text">ボタンに表示する文字列</param>
        /// <param name="width">ボタンの幅</param>
        /// <returns>作成したボタン</returns>
        private static Button CreateButton(string text, int width)
        {
            return new Button
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Top,
                AutoSize = false,
                Height = 23,
                Margin = new Padding(0, 0, 6, 0),
                Size = new Size(width, 23),
                Text = text,
                UseVisualStyleBackColor = true
            };
        }

        /// <summary>
        /// 編集欄を作成する
        /// </summary>
        /// <returns>作成したテキストボックス</returns>
        private static TextBox CreateEditorTextBox()
        {
            return new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 5, 0, 5)
            };
        }

        /// <summary>
        /// フィールド名と入力欄をテーブルへ追加する
        /// </summary>
        /// <param name="table">追加先のテーブル</param>
        /// <param name="row">追加する行番号</param>
        /// <param name="labelText">フィールド名</param>
        /// <param name="editor">入力欄</param>
        private static void AddFieldRow(TableLayoutPanel table, int row, string labelText, Control editor)
        {
            var label = new Label
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 5, 8, 5),
                Text = labelText,
                TextAlign = ContentAlignment.MiddleLeft
            };
            table.Controls.Add(label, 0, row);
            table.Controls.Add(editor, 1, row);
        }

        /// <summary>
        /// 選択したプロファイルを編集欄へ読み込む
        /// </summary>
        /// <param name="sender">イベントの送信元</param>
        /// <param name="e">イベントデータ</param>
        private void listProfiles_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_isLoadingProfile)
            {
                return;
            }

            var profile = _listProfiles.SelectedItem as ConnectionProfile;
            if (profile == null)
            {
                ClearEditor();
                return;
            }

            _isLoadingProfile = true;
            try
            {
                _textBoxName.Text = profile.Name;
                _textBoxConnectionString.Text = profile.ConnectionString;
                _textBoxDatabaseName.Text = profile.DatabaseName;
                _textBoxContainerName.Text = profile.ContainerName;
            }
            finally
            {
                _isLoadingProfile = false;
            }
        }

        /// <summary>
        /// 新しいプロファイルを一覧へ追加して編集状態にする
        /// </summary>
        /// <param name="sender">イベントの送信元</param>
        /// <param name="e">イベントデータ</param>
        private void buttonNew_Click(object sender, EventArgs e)
        {
            var profile = new ConnectionProfile
            {
                Name = CreateUniqueProfileName()
            };

            _profiles.Add(profile);
            _listProfiles.Items.Add(profile);
            _listProfiles.SelectedItem = profile;
            _textBoxName.Focus();
            _textBoxName.SelectAll();
        }

        /// <summary>
        /// 新規作成時に使用する重複しないプロファイル名を作成する
        /// </summary>
        /// <returns>新規プロファイル名</returns>
        private string CreateUniqueProfileName()
        {
            const string baseName = "New Profile";
            var candidate = baseName;
            var suffix = 2;

            while (_profiles.Any(profile => string.Equals(profile.Name, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                candidate = $"{baseName} {suffix}";
                suffix++;
            }

            return candidate;
        }

        /// <summary>
        /// 編集欄の内容でプロファイルを追加または更新する
        /// </summary>
        /// <param name="sender">イベントの送信元</param>
        /// <param name="e">イベントデータ</param>
        private void buttonSave_Click(object sender, EventArgs e)
        {
            var name = _textBoxName.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Name is required.", "Connection Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _textBoxName.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(_textBoxConnectionString.Text))
            {
                MessageBox.Show("Connection String is required.", "Connection Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _textBoxConnectionString.Focus();
                return;
            }

            var existingProfile = _listProfiles.SelectedItem as ConnectionProfile;
            var duplicateProfile = _profiles.FirstOrDefault(profile =>
                !ReferenceEquals(profile, existingProfile) &&
                string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase));
            if (duplicateProfile != null)
            {
                MessageBox.Show("The profile name already exists.", "Connection Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _textBoxName.Focus();
                return;
            }

            if (existingProfile == null)
            {
                existingProfile = new ConnectionProfile();
                _profiles.Add(existingProfile);
                _listProfiles.Items.Add(existingProfile);
            }

            existingProfile.Name = name;
            existingProfile.ConnectionString = _textBoxConnectionString.Text;
            existingProfile.DatabaseName = _textBoxDatabaseName.Text.Trim();
            existingProfile.ContainerName = _textBoxContainerName.Text.Trim();

            var selectedIndex = _profiles.IndexOf(existingProfile);
            _listProfiles.Items[selectedIndex] = existingProfile;
            _listProfiles.SelectedIndex = selectedIndex;
        }

        /// <summary>
        /// 確認後に選択中のプロファイルを削除する
        /// </summary>
        /// <param name="sender">イベントの送信元</param>
        /// <param name="e">イベントデータ</param>
        private void buttonDelete_Click(object sender, EventArgs e)
        {
            var profile = _listProfiles.SelectedItem as ConnectionProfile;
            if (profile == null)
            {
                return;
            }

            var result = MessageBox.Show(
                $"Delete profile '{profile.Name}'?",
                "Connection Profiles",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (result != DialogResult.Yes)
            {
                return;
            }

            var selectedIndex = _listProfiles.SelectedIndex;
            _profiles.Remove(profile);
            _listProfiles.Items.Remove(profile);

            if (_listProfiles.Items.Count == 0)
            {
                PrepareNewProfile();
            }
            else
            {
                _listProfiles.SelectedIndex = Math.Min(selectedIndex, _listProfiles.Items.Count - 1);
            }
        }

        /// <summary>
        /// OKで閉じる前に選択中のプロファイル名を保持する
        /// </summary>
        /// <param name="sender">イベントの送信元</param>
        /// <param name="e">イベントデータ</param>
        private void buttonOk_Click(object sender, EventArgs e)
        {
            if (_listProfiles.SelectedItem is ConnectionProfile selectedProfile)
            {
                SelectedProfileName = selectedProfile.Name;
            }
        }

        /// <summary>
        /// 新しいプロファイルを入力する状態にする
        /// </summary>
        private void PrepareNewProfile()
        {
            _isLoadingProfile = true;
            try
            {
                _listProfiles.ClearSelected();
                ClearEditor();
            }
            finally
            {
                _isLoadingProfile = false;
            }
        }

        /// <summary>
        /// プロファイル編集欄をすべてクリアする
        /// </summary>
        private void ClearEditor()
        {
            _textBoxName.Text = string.Empty;
            _textBoxConnectionString.Text = string.Empty;
            _textBoxDatabaseName.Text = string.Empty;
            _textBoxContainerName.Text = string.Empty;
        }
    }
}
