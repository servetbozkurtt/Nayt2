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
            this.connect = new System.Windows.Forms.Button();
            this.stop = new System.Windows.Forms.Button();
            this.status = new System.Windows.Forms.Label();
            this.tabs = new Nayt1.FlatTabs();
            this.vipPage = new System.Windows.Forms.TabPage();
            this.grid = new System.Windows.Forms.DataGridView();
            this.iconColumn = new System.Windows.Forms.DataGridViewImageColumn();
            this.labelColumn = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.choiceColumn = new System.Windows.Forms.DataGridViewComboBoxColumn();
            this.scan = new System.Windows.Forms.Button();
            this.transfer = new System.Windows.Forms.Button();
            this.auto = new System.Windows.Forms.CheckBox();
            this.dryRun = new System.Windows.Forms.CheckBox();
            this.logList = new System.Windows.Forms.ListBox();
            this.deathPage = new System.Windows.Forms.TabPage();
            this.currentLevel = new System.Windows.Forms.NumericUpDown();
            this.targetLevel = new System.Windows.Forms.NumericUpDown();
            this.targetExp = new System.Windows.Forms.NumericUpDown();
            this.premium = new System.Windows.Forms.ComboBox();
            this.calculate = new System.Windows.Forms.Button();
            this.startDeath = new System.Windows.Forms.Button();
            this.deathPlan = new System.Windows.Forms.Label();
            this.hammer = new System.Windows.Forms.CheckBox();
            this.hammerKey = new System.Windows.Forms.ComboBox();
            this.hammerPage = new System.Windows.Forms.ComboBox();
            this.tabs.SuspendLayout();
            this.vipPage.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.grid)).BeginInit();
            this.SuspendLayout();
            // 
            // 
            // 
            // connect
            // 
            this.connect.AutoSize = true;
            this.connect.Name = "connect";
            this.connect.Text = "Oyunu bağla";
            // 
            // stop
            // 
            this.stop.AutoSize = true;
            this.stop.Name = "stop";
            this.stop.Text = "Her şeyi durdur (Ctrl+Shift+Q)";
            //
            // hammer
            //
            this.hammer.AutoSize = true;
            this.hammer.Name = "hammer";
            this.hammer.Text = "Sağ ya da sol el silahı kırılınca hammer:";
            //
            // hammerPage
            // 
            this.hammerPage.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.hammerPage.Items.AddRange(new object[] {
            "-", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8"});
            this.hammerPage.Name = "hammerPage";
            this.hammerPage.Size = new System.Drawing.Size(48, 21);
            // 
            // hammerKey
            //
            this.hammerKey.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.hammerKey.Items.AddRange(new object[] {
            "1", "2", "3", "4", "5", "6", "7", "8", "9", "0"});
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
            this.vipPage.Name = "vipPage";
            this.vipPage.Text = "VIP KEY";
            this.vipPage.UseVisualStyleBackColor = true;
            //
            // deathPage
            //
            this.deathPage.Name = "deathPage";
            this.deathPage.Text = "Ölüm";
            this.deathPage.UseVisualStyleBackColor = true;
            //
            //
            // 
            // 
            // 
            // currentLevel
            // 
            this.currentLevel.Maximum = new decimal(new int[] { 83, 0, 0, 0 });
            this.currentLevel.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.currentLevel.Name = "currentLevel";
            this.currentLevel.Size = new System.Drawing.Size(55, 20);
            this.currentLevel.Value = new decimal(new int[] { 1, 0, 0, 0 });
            // 
            //
            //
            // targetLevel
            //
            this.targetLevel.Maximum = new decimal(new int[] { 83, 0, 0, 0 });
            this.targetLevel.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.targetLevel.Name = "targetLevel";
            this.targetLevel.Size = new System.Drawing.Size(55, 20);
            this.targetLevel.Value = new decimal(new int[] { 83, 0, 0, 0 });
            //
            //
            //
            // targetExp
            //
            this.targetExp.DecimalPlaces = 2;
            this.targetExp.Maximum = new decimal(new int[] { 9999, 0, 0, 131072 });
            this.targetExp.Name = "targetExp";
            this.targetExp.Size = new System.Drawing.Size(65, 20);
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
            //
            // deathPlan
            //
            this.deathPlan.AutoSize = true;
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
            "VIP'e Aktar"});
            this.choiceColumn.Name = "choiceColumn";
            // 
            // 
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
            this.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(720, 780);
            this.Name = "Form1";
            this.Text = "Nayt1";
            this.tabs.ResumeLayout(false);
            this.vipPage.ResumeLayout(false);
            this.vipPage.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.grid)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Button connect;
        private System.Windows.Forms.Button stop;
        private System.Windows.Forms.Label status;
        private Nayt1.FlatTabs tabs;
        private System.Windows.Forms.TabPage vipPage;
        private System.Windows.Forms.DataGridView grid;
        private System.Windows.Forms.DataGridViewImageColumn iconColumn;
        private System.Windows.Forms.DataGridViewTextBoxColumn labelColumn;
        private System.Windows.Forms.DataGridViewComboBoxColumn choiceColumn;
        private System.Windows.Forms.Button scan;
        private System.Windows.Forms.Button transfer;
        private System.Windows.Forms.CheckBox auto;
        private System.Windows.Forms.CheckBox dryRun;
        private System.Windows.Forms.ListBox logList;
        private System.Windows.Forms.TabPage deathPage;
        private System.Windows.Forms.NumericUpDown currentLevel;
        private System.Windows.Forms.NumericUpDown targetLevel;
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