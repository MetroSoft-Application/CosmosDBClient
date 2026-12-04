namespace CosmosDBClient
{
    partial class FormMain
    {
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// フォームで使用しているリソースを解放する
        /// </summary>
        /// <param name="disposing">マネージドリソースを破棄する場合は true</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// デザイナーで定義されたコントロールを初期化する
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormMain));
            buttonLoadData = new Button();
            numericUpDownMaxCount = new NumericUpDown();
            textBoxConnectionString = new TextBox();
            cmbBoxConnectionProfile = new ComboBox();
            buttonManageProfiles = new Button();
            label1 = new Label();
            label2 = new Label();
            cmbBoxDatabaseName = new ComboBox();
            label3 = new Label();
            label4 = new Label();
            checkBoxPagingMode = new CheckBox();
            buttonPrevPage = new Button();
            buttonNextPage = new Button();
            labelPageInfo = new Label();
            groupBoxPagingSettings = new GroupBox();
            numericUpDownPageSize = new NumericUpDown();
            labelPageSize = new Label();
            statusStrip1 = new StatusStrip();
            toolStripStatusLabel1 = new ToolStripStatusLabel();
            toolStripStatusLabel2 = new ToolStripStatusLabel();
            toolStripStatusLabel3 = new ToolStripStatusLabel();
            toolStripStatusLabel4 = new ToolStripStatusLabel();
            toolStripStatusLabel5 = new ToolStripStatusLabel();
            toolStripStatusLabel6 = new ToolStripStatusLabel();
            toolStripStatusLabel7 = new ToolStripStatusLabel();
            toolStripStatusLabel8 = new ToolStripStatusLabel();
            toolStripStatusLabel9 = new ToolStripStatusLabel();
            toolStripStatusLabel10 = new ToolStripStatusLabel();
            toolStripStatusLabel11 = new ToolStripStatusLabel();
            toolStripStatusLabel12 = new ToolStripStatusLabel();
            toolStripStatusLabel13 = new ToolStripStatusLabel();
            toolStripButtonCancel = new ToolStripButton();
            cmbBoxContainerName = new ComboBox();
            buttonInsert = new Button();
            groupBox1 = new GroupBox();
            tabControl1 = new TabControl();
            tabPage1 = new TabPage();
            txtUniqueKey = new TextBox();
            label8 = new Label();
            txtPartitionKey = new TextBox();
            label7 = new Label();
            label6 = new Label();
            nupTimeToLiveSeconds = new NumericUpDown();
            radioTimeToLiveOn = new RadioButton();
            radioTimeToLiveOff = new RadioButton();
            label5 = new Label();
            tabPage2 = new TabPage();
            txtIndexingPolicy = new RichTextBox();
            groupBox2 = new GroupBox();
            panel1 = new Panel();
            splitContainer1 = new SplitContainer();
            splitContainer2 = new SplitContainer();
            richTextBoxSelectedCell = new RichTextBox();
            splitContainer3 = new SplitContainer();
            splitContainer4 = new SplitContainer();
            buttonUpdate = new Button();
            buttonDelete = new Button();
            ((System.ComponentModel.ISupportInitialize)numericUpDownMaxCount).BeginInit();
            groupBoxPagingSettings.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numericUpDownPageSize).BeginInit();
            statusStrip1.SuspendLayout();
            groupBox1.SuspendLayout();
            tabControl1.SuspendLayout();
            tabPage1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)nupTimeToLiveSeconds).BeginInit();
            tabPage2.SuspendLayout();
            groupBox2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer2).BeginInit();
            splitContainer2.Panel2.SuspendLayout();
            splitContainer2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer3).BeginInit();
            splitContainer3.Panel2.SuspendLayout();
            splitContainer3.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer4).BeginInit();
            splitContainer4.Panel1.SuspendLayout();
            splitContainer4.Panel2.SuspendLayout();
            splitContainer4.SuspendLayout();
            SuspendLayout();
            // 
            // buttonLoadData
            // 
            buttonLoadData.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            buttonLoadData.Location = new Point(331, 17);
            buttonLoadData.Name = "buttonLoadData";
            buttonLoadData.Size = new Size(61, 23);
            buttonLoadData.TabIndex = 0;
            buttonLoadData.Text = "Exec";
            buttonLoadData.UseVisualStyleBackColor = true;
            buttonLoadData.Click += buttonLoadData_Click;
            // 
            // numericUpDownMaxCount
            // 
            numericUpDownMaxCount.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            numericUpDownMaxCount.Location = new Point(113, 108);
            numericUpDownMaxCount.Maximum = new decimal(new int[] { 1569325056, 23283064, 0, 0 });
            numericUpDownMaxCount.Name = "numericUpDownMaxCount";
            numericUpDownMaxCount.Size = new Size(213, 23);
            numericUpDownMaxCount.TabIndex = 5;
            numericUpDownMaxCount.Value = new decimal(new int[] { 100, 0, 0, 0 });
            // 
            // textBoxConnectionString
            // 
            textBoxConnectionString.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            textBoxConnectionString.Location = new Point(113, 18);
            textBoxConnectionString.Name = "textBoxConnectionString";
            textBoxConnectionString.Size = new Size(213, 23);
            textBoxConnectionString.TabIndex = 6;
            textBoxConnectionString.UseSystemPasswordChar = true;
            textBoxConnectionString.Visible = false;
            // 
            // cmbBoxConnectionProfile
            // 
            cmbBoxConnectionProfile.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            cmbBoxConnectionProfile.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbBoxConnectionProfile.FormattingEnabled = true;
            cmbBoxConnectionProfile.Location = new Point(113, 18);
            cmbBoxConnectionProfile.Name = "cmbBoxConnectionProfile";
            cmbBoxConnectionProfile.Size = new Size(213, 23);
            cmbBoxConnectionProfile.TabIndex = 24;
            // 
            // buttonManageProfiles
            // 
            buttonManageProfiles.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            buttonManageProfiles.Location = new Point(331, 77);
            buttonManageProfiles.Name = "buttonManageProfiles";
            buttonManageProfiles.Size = new Size(61, 23);
            buttonManageProfiles.TabIndex = 25;
            buttonManageProfiles.Text = "Manage";
            buttonManageProfiles.UseVisualStyleBackColor = true;
            buttonManageProfiles.Click += buttonManageProfiles_Click;
            // 
            // label1
            // 
            label1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            label1.AutoSize = true;
            label1.Location = new Point(8, 21);
            label1.Name = "label1";
            label1.Size = new Size(40, 15);
            label1.TabIndex = 7;
            label1.Text = "Profile";
            // 
            // label2
            // 
            label2.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            label2.AutoSize = true;
            label2.Location = new Point(8, 51);
            label2.Name = "label2";
            label2.Size = new Size(55, 15);
            label2.TabIndex = 8;
            label2.Text = "Database";
            // 
            // cmbBoxDatabaseName
            // 
            cmbBoxDatabaseName.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            cmbBoxDatabaseName.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbBoxDatabaseName.FormattingEnabled = true;
            cmbBoxDatabaseName.Location = new Point(113, 48);
            cmbBoxDatabaseName.Name = "cmbBoxDatabaseName";
            cmbBoxDatabaseName.Size = new Size(213, 23);
            cmbBoxDatabaseName.TabIndex = 9;
            // 
            // label3
            // 
            label3.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            label3.AutoSize = true;
            label3.Location = new Point(8, 81);
            label3.Name = "label3";
            label3.Size = new Size(58, 15);
            label3.TabIndex = 10;
            label3.Text = "Container";
            // 
            // label4
            // 
            label4.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            label4.AutoSize = true;
            label4.Location = new Point(8, 110);
            label4.Name = "label4";
            label4.Size = new Size(56, 15);
            label4.TabIndex = 12;
            label4.Text = "Max Row";
            label4.TextAlign = ContentAlignment.MiddleRight;
            // 
            // checkBoxPagingMode
            // 
            checkBoxPagingMode.AutoSize = true;
            checkBoxPagingMode.Checked = true;
            checkBoxPagingMode.CheckState = CheckState.Checked;
            checkBoxPagingMode.Location = new Point(6, 52);
            checkBoxPagingMode.Name = "checkBoxPagingMode";
            checkBoxPagingMode.Size = new Size(97, 19);
            checkBoxPagingMode.TabIndex = 16;
            checkBoxPagingMode.Text = "Paging Mode";
            checkBoxPagingMode.UseVisualStyleBackColor = true;
            checkBoxPagingMode.CheckedChanged += checkBoxPagingMode_CheckedChanged;
            // 
            // buttonPrevPage
            // 
            buttonPrevPage.Enabled = false;
            buttonPrevPage.Location = new Point(2, 108);
            buttonPrevPage.Name = "buttonPrevPage";
            buttonPrevPage.Size = new Size(60, 23);
            buttonPrevPage.TabIndex = 17;
            buttonPrevPage.Text = "Prev";
            buttonPrevPage.UseVisualStyleBackColor = true;
            buttonPrevPage.Click += buttonPrevPage_Click;
            // 
            // buttonNextPage
            // 
            buttonNextPage.Enabled = false;
            buttonNextPage.Location = new Point(68, 108);
            buttonNextPage.Name = "buttonNextPage";
            buttonNextPage.Size = new Size(60, 23);
            buttonNextPage.TabIndex = 18;
            buttonNextPage.Text = "Next";
            buttonNextPage.UseVisualStyleBackColor = true;
            buttonNextPage.Click += buttonNextPage_Click;
            // 
            // labelPageInfo
            // 
            labelPageInfo.AutoSize = true;
            labelPageInfo.Location = new Point(6, 86);
            labelPageInfo.Name = "labelPageInfo";
            labelPageInfo.Size = new Size(30, 15);
            labelPageInfo.TabIndex = 19;
            labelPageInfo.Text = "0 / 0";
            // 
            // groupBoxPagingSettings
            // 
            groupBoxPagingSettings.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            groupBoxPagingSettings.Controls.Add(labelPageInfo);
            groupBoxPagingSettings.Controls.Add(buttonNextPage);
            groupBoxPagingSettings.Controls.Add(buttonPrevPage);
            groupBoxPagingSettings.Controls.Add(checkBoxPagingMode);
            groupBoxPagingSettings.Controls.Add(numericUpDownPageSize);
            groupBoxPagingSettings.Controls.Add(labelPageSize);
            groupBoxPagingSettings.Location = new Point(795, 3);
            groupBoxPagingSettings.Name = "groupBoxPagingSettings";
            groupBoxPagingSettings.Size = new Size(188, 137);
            groupBoxPagingSettings.TabIndex = 23;
            groupBoxPagingSettings.TabStop = false;
            groupBoxPagingSettings.Text = "Paging Settings";
            // 
            // numericUpDownPageSize
            // 
            numericUpDownPageSize.Location = new Point(82, 22);
            numericUpDownPageSize.Maximum = new decimal(new int[] { 1000000000, 0, 0, 0 });
            numericUpDownPageSize.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            numericUpDownPageSize.Name = "numericUpDownPageSize";
            numericUpDownPageSize.Size = new Size(100, 23);
            numericUpDownPageSize.TabIndex = 20;
            numericUpDownPageSize.Value = new decimal(new int[] { 100, 0, 0, 0 });
            // 
            // labelPageSize
            // 
            labelPageSize.AutoSize = true;
            labelPageSize.Location = new Point(6, 25);
            labelPageSize.Name = "labelPageSize";
            labelPageSize.Size = new Size(59, 15);
            labelPageSize.TabIndex = 21;
            labelPageSize.Text = "Page Row";
            // 
            // statusStrip1
            // 
            statusStrip1.ImageScalingSize = new Size(20, 20);
            statusStrip1.Items.AddRange(new ToolStripItem[] { toolStripButtonCancel, toolStripStatusLabel1, toolStripStatusLabel2, toolStripStatusLabel3, toolStripStatusLabel4, toolStripStatusLabel5, toolStripStatusLabel6, toolStripStatusLabel7, toolStripStatusLabel8, toolStripStatusLabel9, toolStripStatusLabel10, toolStripStatusLabel11, toolStripStatusLabel12 });
            statusStrip1.Location = new Point(0, 659);
            statusStrip1.Name = "statusStrip1";
            statusStrip1.ShowItemToolTips = true;
            statusStrip1.Size = new Size(1394, 22);
            statusStrip1.TabIndex = 13;
            statusStrip1.Text = "statusStrip1";
            // 
            // toolStripStatusLabel1
            // 
            toolStripStatusLabel1.Name = "toolStripStatusLabel1";
            toolStripStatusLabel1.Size = new Size(0, 17);
            toolStripStatusLabel1.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel1.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel2
            // 
            toolStripStatusLabel2.Name = "toolStripStatusLabel2";
            toolStripStatusLabel2.Size = new Size(0, 17);
            toolStripStatusLabel2.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel2.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel3
            // 
            toolStripStatusLabel3.Name = "toolStripStatusLabel3";
            toolStripStatusLabel3.Size = new Size(0, 17);
            toolStripStatusLabel3.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel3.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel4
            // 
            toolStripStatusLabel4.Name = "toolStripStatusLabel4";
            toolStripStatusLabel4.Size = new Size(0, 17);
            toolStripStatusLabel4.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel4.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel5
            // 
            toolStripStatusLabel5.Name = "toolStripStatusLabel5";
            toolStripStatusLabel5.Size = new Size(0, 17);
            toolStripStatusLabel5.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel5.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel6
            // 
            toolStripStatusLabel6.Name = "toolStripStatusLabel6";
            toolStripStatusLabel6.Size = new Size(0, 17);
            toolStripStatusLabel6.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel6.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel7
            // 
            toolStripStatusLabel7.Name = "toolStripStatusLabel7";
            toolStripStatusLabel7.Size = new Size(0, 17);
            toolStripStatusLabel7.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel7.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel8
            // 
            toolStripStatusLabel8.Name = "toolStripStatusLabel8";
            toolStripStatusLabel8.Size = new Size(0, 17);
            toolStripStatusLabel8.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel8.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel9
            // 
            toolStripStatusLabel9.Name = "toolStripStatusLabel9";
            toolStripStatusLabel9.Size = new Size(0, 17);
            toolStripStatusLabel9.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel9.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel10
            // 
            toolStripStatusLabel10.Name = "toolStripStatusLabel10";
            toolStripStatusLabel10.Size = new Size(0, 17);
            toolStripStatusLabel10.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel10.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel11
            // 
            toolStripStatusLabel11.Name = "toolStripStatusLabel11";
            toolStripStatusLabel11.Size = new Size(0, 17);
            toolStripStatusLabel11.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel11.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel12
            // 
            toolStripStatusLabel12.Name = "toolStripStatusLabel12";
            toolStripStatusLabel12.Size = new Size(0, 17);
            toolStripStatusLabel12.ToolTipText = "Click to copy all metrics";
            toolStripStatusLabel12.Click += StatusLabel_Click;
            // 
            // toolStripStatusLabel13
            // 
            toolStripStatusLabel13.Name = "toolStripStatusLabel13";
            toolStripStatusLabel13.Size = new Size(23, 23);
            // 
            // toolStripButtonCancel
            // 
            toolStripButtonCancel.DisplayStyle = ToolStripItemDisplayStyle.Text;
            toolStripButtonCancel.Name = "toolStripButtonCancel";
            toolStripButtonCancel.Size = new Size(47, 20);
            toolStripButtonCancel.Text = "Cancel";
            toolStripButtonCancel.ToolTipText = "Cancel the running operation";
            toolStripButtonCancel.Visible = false;
            toolStripButtonCancel.Click += toolStripButtonCancel_Click;
            // 
            // cmbBoxContainerName
            // 
            cmbBoxContainerName.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            cmbBoxContainerName.FormattingEnabled = true;
            cmbBoxContainerName.Location = new Point(113, 78);
            cmbBoxContainerName.Name = "cmbBoxContainerName";
            cmbBoxContainerName.Size = new Size(213, 23);
            cmbBoxContainerName.TabIndex = 14;
            // 
            // buttonInsert
            // 
            buttonInsert.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            buttonInsert.Enabled = false;
            buttonInsert.Location = new Point(331, 47);
            buttonInsert.Name = "buttonInsert";
            buttonInsert.Size = new Size(61, 23);
            buttonInsert.TabIndex = 15;
            buttonInsert.Text = "Insert";
            buttonInsert.UseVisualStyleBackColor = true;
            buttonInsert.Click += buttonInsert_Click;
            // 
            // groupBox1
            // 
            groupBox1.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            groupBox1.Controls.Add(label2);
            groupBox1.Controls.Add(buttonManageProfiles);
            groupBox1.Controls.Add(buttonInsert);
            groupBox1.Controls.Add(buttonLoadData);
            groupBox1.Controls.Add(cmbBoxContainerName);
            groupBox1.Controls.Add(numericUpDownMaxCount);
            groupBox1.Controls.Add(textBoxConnectionString);
            groupBox1.Controls.Add(cmbBoxConnectionProfile);
            groupBox1.Controls.Add(label4);
            groupBox1.Controls.Add(label1);
            groupBox1.Controls.Add(label3);
            groupBox1.Controls.Add(cmbBoxDatabaseName);
            groupBox1.Location = new Point(988, 3);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(398, 137);
            groupBox1.TabIndex = 16;
            groupBox1.TabStop = false;
            groupBox1.Text = "Search Condition";
            // 
            // tabControl1
            // 
            tabControl1.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            tabControl1.Controls.Add(tabPage1);
            tabControl1.Controls.Add(tabPage2);
            tabControl1.Location = new Point(3, 19);
            tabControl1.Name = "tabControl1";
            tabControl1.SelectedIndex = 0;
            tabControl1.Size = new Size(386, 115);
            tabControl1.TabIndex = 17;
            // 
            // tabPage1
            // 
            tabPage1.Controls.Add(txtUniqueKey);
            tabPage1.Controls.Add(label8);
            tabPage1.Controls.Add(txtPartitionKey);
            tabPage1.Controls.Add(label7);
            tabPage1.Controls.Add(label6);
            tabPage1.Controls.Add(nupTimeToLiveSeconds);
            tabPage1.Controls.Add(radioTimeToLiveOn);
            tabPage1.Controls.Add(radioTimeToLiveOff);
            tabPage1.Controls.Add(label5);
            tabPage1.Location = new Point(4, 24);
            tabPage1.Name = "tabPage1";
            tabPage1.Padding = new Padding(3);
            tabPage1.Size = new Size(378, 87);
            tabPage1.TabIndex = 0;
            tabPage1.Text = "Settings";
            tabPage1.UseVisualStyleBackColor = true;
            // 
            // txtUniqueKey
            // 
            txtUniqueKey.Location = new Point(100, 58);
            txtUniqueKey.Name = "txtUniqueKey";
            txtUniqueKey.ReadOnly = true;
            txtUniqueKey.Size = new Size(270, 23);
            txtUniqueKey.TabIndex = 13;
            // 
            // label8
            // 
            label8.AutoSize = true;
            label8.Location = new Point(7, 63);
            label8.Name = "label8";
            label8.Size = new Size(67, 15);
            label8.TabIndex = 12;
            label8.Text = "Unique Key";
            // 
            // txtPartitionKey
            // 
            txtPartitionKey.Location = new Point(100, 33);
            txtPartitionKey.Name = "txtPartitionKey";
            txtPartitionKey.ReadOnly = true;
            txtPartitionKey.Size = new Size(270, 23);
            txtPartitionKey.TabIndex = 11;
            // 
            // label7
            // 
            label7.AutoSize = true;
            label7.Location = new Point(7, 37);
            label7.Name = "label7";
            label7.Size = new Size(74, 15);
            label7.TabIndex = 10;
            label7.Text = "Partition Key";
            // 
            // label6
            // 
            label6.AutoSize = true;
            label6.Location = new Point(319, 11);
            label6.Name = "label6";
            label6.Size = new Size(51, 15);
            label6.TabIndex = 5;
            label6.Text = "Seconds";
            label6.Visible = false;
            // 
            // nupTimeToLiveSeconds
            // 
            nupTimeToLiveSeconds.Enabled = false;
            nupTimeToLiveSeconds.Location = new Point(193, 6);
            nupTimeToLiveSeconds.Maximum = new decimal(new int[] { -559939585, 902409669, 54, 0 });
            nupTimeToLiveSeconds.Minimum = new decimal(new int[] { 1, 0, 0, int.MinValue });
            nupTimeToLiveSeconds.Name = "nupTimeToLiveSeconds";
            nupTimeToLiveSeconds.ReadOnly = true;
            nupTimeToLiveSeconds.Size = new Size(120, 23);
            nupTimeToLiveSeconds.TabIndex = 4;
            nupTimeToLiveSeconds.Visible = false;
            // 
            // radioTimeToLiveOn
            // 
            radioTimeToLiveOn.AutoSize = true;
            radioTimeToLiveOn.Enabled = false;
            radioTimeToLiveOn.Location = new Point(146, 9);
            radioTimeToLiveOn.Name = "radioTimeToLiveOn";
            radioTimeToLiveOn.Size = new Size(41, 19);
            radioTimeToLiveOn.TabIndex = 3;
            radioTimeToLiveOn.TabStop = true;
            radioTimeToLiveOn.Text = "On";
            radioTimeToLiveOn.UseVisualStyleBackColor = true;
            // 
            // radioTimeToLiveOff
            // 
            radioTimeToLiveOff.AutoSize = true;
            radioTimeToLiveOff.Enabled = false;
            radioTimeToLiveOff.Location = new Point(103, 9);
            radioTimeToLiveOff.Name = "radioTimeToLiveOff";
            radioTimeToLiveOff.Size = new Size(41, 19);
            radioTimeToLiveOff.TabIndex = 1;
            radioTimeToLiveOff.TabStop = true;
            radioTimeToLiveOff.Text = "Off";
            radioTimeToLiveOff.UseVisualStyleBackColor = true;
            // 
            // label5
            // 
            label5.AutoSize = true;
            label5.Location = new Point(7, 11);
            label5.Name = "label5";
            label5.Size = new Size(70, 15);
            label5.TabIndex = 0;
            label5.Text = "Time to Live";
            // 
            // tabPage2
            // 
            tabPage2.Controls.Add(txtIndexingPolicy);
            tabPage2.Location = new Point(4, 24);
            tabPage2.Name = "tabPage2";
            tabPage2.Padding = new Padding(3);
            tabPage2.Size = new Size(378, 87);
            tabPage2.TabIndex = 1;
            tabPage2.Text = "Indexing Policy";
            tabPage2.UseVisualStyleBackColor = true;
            // 
            // txtIndexingPolicy
            // 
            txtIndexingPolicy.Dock = DockStyle.Fill;
            txtIndexingPolicy.Location = new Point(3, 3);
            txtIndexingPolicy.Name = "txtIndexingPolicy";
            txtIndexingPolicy.ReadOnly = true;
            txtIndexingPolicy.Size = new Size(372, 81);
            txtIndexingPolicy.TabIndex = 0;
            txtIndexingPolicy.Text = "";
            // 
            // groupBox2
            // 
            groupBox2.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            groupBox2.Controls.Add(tabControl1);
            groupBox2.Location = new Point(398, 3);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(392, 137);
            groupBox2.TabIndex = 18;
            groupBox2.TabStop = false;
            groupBox2.Text = "Container Settings";
            // 
            // panel1
            // 
            panel1.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            panel1.Location = new Point(12, 12);
            panel1.Name = "panel1";
            panel1.Size = new Size(383, 128);
            panel1.TabIndex = 19;
            // 
            // splitContainer1
            // 
            splitContainer1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            splitContainer1.Location = new Point(12, 146);
            splitContainer1.Name = "splitContainer1";
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.Controls.Add(splitContainer2);
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(splitContainer3);
            splitContainer1.Size = new Size(1374, 510);
            splitContainer1.SplitterDistance = 1031;
            splitContainer1.TabIndex = 20;
            // 
            // splitContainer2
            // 
            splitContainer2.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            splitContainer2.Location = new Point(0, 0);
            splitContainer2.Name = "splitContainer2";
            splitContainer2.Orientation = Orientation.Horizontal;
            // 
            // splitContainer2.Panel2
            // 
            splitContainer2.Panel2.Controls.Add(richTextBoxSelectedCell);
            splitContainer2.Size = new Size(1026, 510);
            splitContainer2.SplitterDistance = 478;
            splitContainer2.TabIndex = 0;
            // 
            // richTextBoxSelectedCell
            // 
            richTextBoxSelectedCell.BackColor = SystemColors.ButtonFace;
            richTextBoxSelectedCell.Dock = DockStyle.Fill;
            richTextBoxSelectedCell.Location = new Point(0, 0);
            richTextBoxSelectedCell.Name = "richTextBoxSelectedCell";
            richTextBoxSelectedCell.ReadOnly = true;
            richTextBoxSelectedCell.Size = new Size(1026, 28);
            richTextBoxSelectedCell.TabIndex = 18;
            richTextBoxSelectedCell.Text = "";
            richTextBoxSelectedCell.MouseUp += richTextBoxSelectedCell_MouseUp;
            // 
            // splitContainer3
            // 
            splitContainer3.Dock = DockStyle.Fill;
            splitContainer3.FixedPanel = FixedPanel.Panel2;
            splitContainer3.IsSplitterFixed = true;
            splitContainer3.Location = new Point(0, 0);
            splitContainer3.Name = "splitContainer3";
            splitContainer3.Orientation = Orientation.Horizontal;
            // 
            // splitContainer3.Panel2
            // 
            splitContainer3.Panel2.Controls.Add(splitContainer4);
            splitContainer3.Size = new Size(339, 510);
            splitContainer3.SplitterDistance = 477;
            splitContainer3.TabIndex = 0;
            // 
            // splitContainer4
            // 
            splitContainer4.Dock = DockStyle.Fill;
            splitContainer4.IsSplitterFixed = true;
            splitContainer4.Location = new Point(0, 0);
            splitContainer4.Name = "splitContainer4";
            // 
            // splitContainer4.Panel1
            // 
            splitContainer4.Panel1.Controls.Add(buttonUpdate);
            // 
            // splitContainer4.Panel2
            // 
            splitContainer4.Panel2.Controls.Add(buttonDelete);
            splitContainer4.Size = new Size(339, 29);
            splitContainer4.SplitterDistance = 167;
            splitContainer4.SplitterWidth = 5;
            splitContainer4.TabIndex = 0;
            // 
            // buttonUpdate
            // 
            buttonUpdate.Dock = DockStyle.Fill;
            buttonUpdate.Enabled = false;
            buttonUpdate.Location = new Point(0, 0);
            buttonUpdate.Name = "buttonUpdate";
            buttonUpdate.Size = new Size(167, 29);
            buttonUpdate.TabIndex = 21;
            buttonUpdate.Text = "Update";
            buttonUpdate.UseVisualStyleBackColor = true;
            buttonUpdate.Click += buttonUpdate_Click;
            // 
            // buttonDelete
            // 
            buttonDelete.Dock = DockStyle.Fill;
            buttonDelete.Enabled = false;
            buttonDelete.Location = new Point(0, 0);
            buttonDelete.Name = "buttonDelete";
            buttonDelete.Size = new Size(167, 29);
            buttonDelete.TabIndex = 22;
            buttonDelete.Text = "Delete";
            buttonDelete.UseVisualStyleBackColor = true;
            buttonDelete.Click += buttonDelete_Click;
            // 
            // FormMain
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1394, 681);
            Controls.Add(splitContainer1);
            Controls.Add(panel1);
            Controls.Add(groupBox2);
            Controls.Add(groupBox1);
            Controls.Add(groupBoxPagingSettings);
            Controls.Add(statusStrip1);
            Icon = (Icon)resources.GetObject("$this.Icon");
            Name = "FormMain";
            Text = "CosmosDB Client Tool";
            ((System.ComponentModel.ISupportInitialize)numericUpDownMaxCount).EndInit();
            groupBoxPagingSettings.ResumeLayout(false);
            groupBoxPagingSettings.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numericUpDownPageSize).EndInit();
            statusStrip1.ResumeLayout(false);
            statusStrip1.PerformLayout();
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
            tabControl1.ResumeLayout(false);
            tabPage1.ResumeLayout(false);
            tabPage1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)nupTimeToLiveSeconds).EndInit();
            tabPage2.ResumeLayout(false);
            groupBox2.ResumeLayout(false);
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            splitContainer2.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer2).EndInit();
            splitContainer2.ResumeLayout(false);
            splitContainer3.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer3).EndInit();
            splitContainer3.ResumeLayout(false);
            splitContainer4.Panel1.ResumeLayout(false);
            splitContainer4.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer4).EndInit();
            splitContainer4.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Button buttonLoadData;
        private NumericUpDown numericUpDownMaxCount;
        private TextBox textBoxConnectionString;
        private ComboBox cmbBoxConnectionProfile;
        private Button buttonManageProfiles;
        private Label label1;
        private Label label2;
        private ComboBox cmbBoxDatabaseName;
        private Label label3;
        private Label label4;
        private CheckBox checkBoxPagingMode;
        private Button buttonPrevPage;
        private Button buttonNextPage;
        private Label labelPageInfo;
        private StatusStrip statusStrip1;
        private ToolStripStatusLabel toolStripStatusLabel1;
        private ToolStripStatusLabel toolStripStatusLabel2;
        private ToolStripStatusLabel toolStripStatusLabel3;
        private ToolStripStatusLabel toolStripStatusLabel4;
        private ToolStripStatusLabel toolStripStatusLabel5;
        private ToolStripStatusLabel toolStripStatusLabel6;
        private ToolStripStatusLabel toolStripStatusLabel7;
        private ToolStripStatusLabel toolStripStatusLabel8;
        private ToolStripStatusLabel toolStripStatusLabel9;
        private ToolStripStatusLabel toolStripStatusLabel10;
        private ToolStripStatusLabel toolStripStatusLabel11;
        private ToolStripStatusLabel toolStripStatusLabel12;
        private ToolStripStatusLabel toolStripStatusLabel13;
        private ToolStripButton toolStripButtonCancel;
        private ComboBox cmbBoxContainerName;
        private Button buttonInsert;
        private GroupBox groupBox1;
        private TabControl tabControl1;
        private TabPage tabPage1;
        private TabPage tabPage2;
        private GroupBox groupBox2;
        private RadioButton radioTimeToLiveOff;
        private Label label5;
        private Label label6;
        private NumericUpDown nupTimeToLiveSeconds;
        private RadioButton radioTimeToLiveOn;
        private TextBox txtUniqueKey;
        private Label label8;
        private TextBox txtPartitionKey;
        private Label label7;
        private RichTextBox txtIndexingPolicy;
        private Panel panel1;
        private SplitContainer splitContainer1;
        private SplitContainer splitContainer2;
        private RichTextBox richTextBoxSelectedCell;
        private SplitContainer splitContainer3;
        private SplitContainer splitContainer4;
        private Button buttonUpdate;
        private Button buttonDelete;
        private GroupBox groupBoxPagingSettings;
        private NumericUpDown numericUpDownPageSize;
        private Label labelPageSize;
    }
}
