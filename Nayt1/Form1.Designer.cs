namespace Nayt1
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            this.buttons = new System.Windows.Forms.FlowLayoutPanel();
            this.connect = new System.Windows.Forms.Button();
            this.test = new System.Windows.Forms.Button();
            this.stop = new System.Windows.Forms.Button();
            this.status = new System.Windows.Forms.Label();
            this.tabs = new System.Windows.Forms.TabControl();
            this.vipPage = new System.Windows.Forms.TabPage();
            this.grid = new System.Windows.Forms.DataGridView();
            this.iconColumn = new System.Windows.Forms.DataGridViewImageColumn();
            this.labelColumn = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.choiceColumn = new System.Windows.Forms.DataGridViewComboBoxColumn();
            this.vipButtons = new System.Windows.Forms.FlowLayoutPanel();
            this.scan = new System.Windows.Forms.Button();
            this.transfer = new System.Windows.Forms.Button();
            this.auto = new System.Windows.Forms.CheckBox();
            this.dryRun = new System.Windows.Forms.CheckBox();
            this.logList = new System.Windows.Forms.ListBox();
            this.deathPage = new System.Windows.Forms.TabPage();
            this.deathPanel = new System.Windows.Forms.FlowLayoutPanel();
            this.currentLabel = new System.Windows.Forms.Label();
            this.currentLevel = new System.Windows.Forms.NumericUpDown();
            this.levelLabel = new System.Windows.Forms.Label();
            this.targetLevel = new System.Windows.Forms.NumericUpDown();
            this.expLabel = new System.Windows.Forms.Label();
            this.targetExp = new System.Windows.Forms.NumericUpDown();
            this.premium = new System.Windows.Forms.ComboBox();
            this.calculate = new System.Windows.Forms.Button();
            this.startDeath = new System.Windows.Forms.Button();
            this.deathPlan = new System.Windows.Forms.Label();
            this.hammer = new System.Windows.Forms.CheckBox();
            this.hammerKey = new System.Windows.Forms.ComboBox();
            this.hammerPage = new System.Windows.Forms.ComboBox();
            this.buttons.SuspendLayout();
            this.tabs.SuspendLayout();
            this.vipPage.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.grid)).BeginInit();
            this.vipButtons.SuspendLayout();
            this.SuspendLayout();
            // 
            // buttons
            // 
            this.buttons.AutoSize = true;
            this.buttons.Controls.Add(this.connect);
            this.buttons.Controls.Add(this.test);
            this.buttons.Controls.Add(this.stop);
            this.buttons.Controls.Add(this.hammer);
            this.buttons.Controls.Add(this.hammerPage);
            this.buttons.Controls.Add(this.hammerKey);
            this.buttons.Dock = System.Windows.Forms.DockStyle.Top;
            this.buttons.Name = "buttons";
            // 
            // connect
            // 
            this.connect.AutoSize = true;
            this.connect.Name = "connect";
            this.connect.Text = "Oyunu bağla (5 sn)";
            // 
            // test
            // 
            this.test.AutoSize = true;
            this.test.Name = "test";
            this.test.Text = "Tuş denemesi";
            // 
            // stop
            // 
            this.stop.AutoSize = true;
            this.stop.Name = "stop";
            this.stop.Text = "Durdur (Ctrl+Shift+Q)";
            //
            // hammer
            //
            this.hammer.AutoSize = true;
            this.hammer.Margin = new System.Windows.Forms.Padding(12, 6, 3, 3);
            this.hammer.Name = "hammer";
            this.hammer.Text = "Silah kırılınca hammer:";
            //
            // hammerPage
            // 
            this.hammerPage.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.hammerPage.Items.AddRange(new object[] {
            "-", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8"});
            this.hammerPage.Margin = new System.Windows.Forms.Padding(0, 4, 3, 3);
            this.hammerPage.Name = "hammerPage";
            this.hammerPage.Size = new System.Drawing.Size(48, 21);
            // 
            // hammerKey
            //
            this.hammerKey.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.hammerKey.Items.AddRange(new object[] {
            "1", "2", "3", "4", "5", "6", "7", "8", "9", "0"});
            this.hammerKey.Margin = new System.Windows.Forms.Padding(0, 4, 3, 3);
            this.hammerKey.Name = "hammerKey";
            this.hammerKey.Size = new System.Drawing.Size(45, 21);
            //
            // status
            // 
            this.status.Dock = System.Windows.Forms.DockStyle.Top;
            this.status.Name = "status";
            this.status.Size = new System.Drawing.Size(640, 24);
            this.status.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // tabs
            // 
            this.tabs.Controls.Add(this.vipPage);
            this.tabs.Controls.Add(this.deathPage);
            this.tabs.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tabs.Name = "tabs";
            // 
            // vipPage
            // 
            this.vipPage.Controls.Add(this.grid);
            this.vipPage.Controls.Add(this.vipButtons);
            this.vipPage.Name = "vipPage";
            this.vipPage.Text = "VIP KEY";
            this.vipPage.UseVisualStyleBackColor = true;
            //
            // deathPage
            //
            this.deathPage.Controls.Add(this.deathPanel);
            this.deathPage.Name = "deathPage";
            this.deathPage.Text = "ÖLÜM";
            this.deathPage.UseVisualStyleBackColor = true;
            //
            // deathPanel
            //
            this.deathPanel.Controls.Add(this.currentLabel);
            this.deathPanel.Controls.Add(this.currentLevel);
            this.deathPanel.Controls.Add(this.levelLabel);
            this.deathPanel.Controls.Add(this.targetLevel);
            this.deathPanel.Controls.Add(this.expLabel);
            this.deathPanel.Controls.Add(this.targetExp);
            this.deathPanel.Controls.Add(this.premium);
            this.deathPanel.Controls.Add(this.calculate);
            this.deathPanel.Controls.Add(this.startDeath);
            this.deathPanel.Controls.Add(this.deathPlan);
            this.deathPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this.deathPanel.Name = "deathPanel";
            this.deathPanel.Padding = new System.Windows.Forms.Padding(8);
            // 
            // currentLabel
            // 
            this.currentLabel.AutoSize = true;
            this.currentLabel.Margin = new System.Windows.Forms.Padding(3, 6, 3, 0);
            this.currentLabel.Name = "currentLabel";
            this.currentLabel.Text = "Şu anki seviye:";
            // 
            // currentLevel
            // 
            this.currentLevel.Maximum = new decimal(new int[] { 83, 0, 0, 0 });
            this.currentLevel.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.currentLevel.Name = "currentLevel";
            this.currentLevel.Size = new System.Drawing.Size(55, 20);
            this.currentLevel.Value = new decimal(new int[] { 1, 0, 0, 0 });
            this.deathPanel.SetFlowBreak(this.currentLevel, true);
            // 
            // levelLabel
            //
            this.levelLabel.AutoSize = true;
            this.levelLabel.Margin = new System.Windows.Forms.Padding(3, 6, 3, 0);
            this.levelLabel.Name = "levelLabel";
            this.levelLabel.Text = "Hedef seviye:";
            //
            // targetLevel
            //
            this.targetLevel.Maximum = new decimal(new int[] { 83, 0, 0, 0 });
            this.targetLevel.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.targetLevel.Name = "targetLevel";
            this.targetLevel.Size = new System.Drawing.Size(55, 20);
            this.targetLevel.Value = new decimal(new int[] { 83, 0, 0, 0 });
            //
            // expLabel
            //
            this.expLabel.AutoSize = true;
            this.expLabel.Margin = new System.Windows.Forms.Padding(12, 6, 3, 0);
            this.expLabel.Name = "expLabel";
            this.expLabel.Text = "EXP %:";
            //
            // targetExp
            //
            this.targetExp.DecimalPlaces = 2;
            this.targetExp.Maximum = new decimal(new int[] { 9999, 0, 0, 131072 });
            this.targetExp.Name = "targetExp";
            this.targetExp.Size = new System.Drawing.Size(65, 20);
            this.deathPanel.SetFlowBreak(this.targetExp, true);
            //
            // premium
            //
            this.premium.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.premium.Items.AddRange(new object[] {
            "Premium yok (ölüm %5)",
            "DC / normal premium (ölüm %2,5)",
            "Exp premium (ölüm %1)"});
            this.premium.Name = "premium";
            this.premium.Size = new System.Drawing.Size(220, 21);
            //
            // calculate
            //
            this.calculate.AutoSize = true;
            this.calculate.Name = "calculate";
            this.calculate.Text = "Hesapla";
            //
            // startDeath
            //
            this.startDeath.AutoSize = true;
            this.startDeath.Enabled = false;
            this.startDeath.Name = "startDeath";
            this.startDeath.Text = "Ölmeye başla";
            this.deathPanel.SetFlowBreak(this.startDeath, true);
            //
            // deathPlan
            //
            this.deathPlan.AutoSize = true;
            this.deathPlan.Margin = new System.Windows.Forms.Padding(3, 12, 3, 0);
            this.deathPlan.Name = "deathPlan";
            this.deathPlan.Text = "Önce hedefi girip Hesapla'ya basın.";
            //
            // grid
            // 
            this.grid.AllowUserToAddRows = false;
            this.grid.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.grid.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.grid.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
            this.iconColumn,
            this.labelColumn,
            this.choiceColumn});
            this.grid.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grid.Name = "grid";
            this.grid.RowHeadersVisible = false;
            this.grid.RowTemplate.Height = 44;
            // 
            // iconColumn
            // 
            this.iconColumn.FillWeight = 20F;
            this.iconColumn.HeaderText = "Eşya";
            this.iconColumn.Name = "iconColumn";
            this.iconColumn.ReadOnly = true;
            // 
            // labelColumn
            // 
            this.labelColumn.FillWeight = 45F;
            this.labelColumn.HeaderText = "Etiket (isteğe bağlı)";
            this.labelColumn.Name = "labelColumn";
            // 
            // choiceColumn
            // 
            this.choiceColumn.FillWeight = 35F;
            this.choiceColumn.HeaderText = "Ne olsun";
            this.choiceColumn.Items.AddRange(new object[] {
            "Üstümde kalsın",
            "Depola"});
            this.choiceColumn.Name = "choiceColumn";
            // 
            // vipButtons
            // 
            this.vipButtons.AutoSize = true;
            this.vipButtons.Controls.Add(this.scan);
            this.vipButtons.Controls.Add(this.transfer);
            this.vipButtons.Controls.Add(this.auto);
            this.vipButtons.Controls.Add(this.dryRun);
            this.vipButtons.Dock = System.Windows.Forms.DockStyle.Top;
            this.vipButtons.Name = "vipButtons";
            // 
            // scan
            // 
            this.scan.AutoSize = true;
            this.scan.Name = "scan";
            this.scan.Text = "Çantayı tara";
            // 
            // transfer
            // 
            this.transfer.AutoSize = true;
            this.transfer.Name = "transfer";
            this.transfer.Text = "Şimdi aktar";
            // 
            // auto
            // 
            this.auto.AutoSize = true;
            this.auto.Name = "auto";
            this.auto.Text = "Çanta dolunca otomatik aktar";
            // 
            // dryRun
            // 
            this.dryRun.AutoSize = true;
            this.dryRun.Name = "dryRun";
            this.dryRun.Text = "Deneme modu (eşya taşımaz)";
            // 
            // logList
            // 
            this.logList.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.logList.Name = "logList";
            this.logList.Size = new System.Drawing.Size(640, 130);
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(640, 620);
            this.Controls.Add(this.tabs);
            this.Controls.Add(this.status);
            this.Controls.Add(this.buttons);
            this.Controls.Add(this.logList);
            this.Name = "Form1";
            this.Text = "Nayt1";
            this.buttons.ResumeLayout(false);
            this.buttons.PerformLayout();
            this.tabs.ResumeLayout(false);
            this.vipPage.ResumeLayout(false);
            this.vipPage.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.grid)).EndInit();
            this.vipButtons.ResumeLayout(false);
            this.vipButtons.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.FlowLayoutPanel buttons;
        private System.Windows.Forms.Button connect;
        private System.Windows.Forms.Button test;
        private System.Windows.Forms.Button stop;
        private System.Windows.Forms.Label status;
        private System.Windows.Forms.TabControl tabs;
        private System.Windows.Forms.TabPage vipPage;
        private System.Windows.Forms.DataGridView grid;
        private System.Windows.Forms.DataGridViewImageColumn iconColumn;
        private System.Windows.Forms.DataGridViewTextBoxColumn labelColumn;
        private System.Windows.Forms.DataGridViewComboBoxColumn choiceColumn;
        private System.Windows.Forms.FlowLayoutPanel vipButtons;
        private System.Windows.Forms.Button scan;
        private System.Windows.Forms.Button transfer;
        private System.Windows.Forms.CheckBox auto;
        private System.Windows.Forms.CheckBox dryRun;
        private System.Windows.Forms.ListBox logList;
        private System.Windows.Forms.TabPage deathPage;
        private System.Windows.Forms.FlowLayoutPanel deathPanel;
        private System.Windows.Forms.Label currentLabel;
        private System.Windows.Forms.NumericUpDown currentLevel;
        private System.Windows.Forms.Label levelLabel;
        private System.Windows.Forms.NumericUpDown targetLevel;
        private System.Windows.Forms.Label expLabel;
        private System.Windows.Forms.NumericUpDown targetExp;
        private System.Windows.Forms.ComboBox premium;
        private System.Windows.Forms.Button calculate;
        private System.Windows.Forms.Button startDeath;
        private System.Windows.Forms.Label deathPlan;
        private System.Windows.Forms.CheckBox hammer;
        private System.Windows.Forms.ComboBox hammerKey;
        private System.Windows.Forms.ComboBox hammerPage;
    }
}