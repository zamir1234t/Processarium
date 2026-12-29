namespace Processarium
{
    partial class Processarium
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null)) components.Dispose();
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            DataGridViewCellStyle dataGridViewCellStyle10 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle11 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle12 = new DataGridViewCellStyle();
            processGrid = new DataGridView();
            processContextMenu = new ContextMenuStrip(components);
            miOpenLocation = new ToolStripMenuItem();
            miKillProcess = new ToolStripMenuItem();
            miProperties = new ToolStripMenuItem();
            копироватьToolStripMenuItem = new ToolStripMenuItem();
            подцветкаДеревоToolStripMenuItem = new ToolStripMenuItem();
            поискВИнтернетеToolStripMenuItem = new ToolStripMenuItem();
            topPanel = new Panel();
            button1 = new Button();
            statusStrip = new StatusStrip();
            lblStatus = new ToolStripStatusLabel();
            button2 = new Button();
            ((System.ComponentModel.ISupportInitialize)processGrid).BeginInit();
            processContextMenu.SuspendLayout();
            topPanel.SuspendLayout();
            statusStrip.SuspendLayout();
            SuspendLayout();
            // 
            // processGrid
            // 
            processGrid.AllowUserToOrderColumns = true;
            processGrid.AllowUserToResizeRows = false;
            dataGridViewCellStyle10.BackColor = Color.FromArgb(248, 250, 252);
            processGrid.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle10;
            processGrid.BackgroundColor = Color.White;
            processGrid.BorderStyle = BorderStyle.None;
            processGrid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            processGrid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle11.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle11.BackColor = Color.FromArgb(238, 242, 255);
            dataGridViewCellStyle11.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            dataGridViewCellStyle11.ForeColor = Color.FromArgb(17, 24, 39);
            dataGridViewCellStyle11.Padding = new Padding(6, 0, 0, 0);
            dataGridViewCellStyle11.SelectionBackColor = Color.FromArgb(238, 242, 255);
            dataGridViewCellStyle11.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle11.WrapMode = DataGridViewTriState.True;
            processGrid.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle11;
            processGrid.ColumnHeadersHeight = 36;
            processGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dataGridViewCellStyle12.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle12.BackColor = Color.White;
            dataGridViewCellStyle12.Font = new Font("Segoe UI", 9F);
            dataGridViewCellStyle12.ForeColor = Color.FromArgb(31, 41, 55);
            dataGridViewCellStyle12.Padding = new Padding(6, 0, 0, 0);
            dataGridViewCellStyle12.SelectionBackColor = SystemColors.Highlight;
            dataGridViewCellStyle12.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle12.WrapMode = DataGridViewTriState.False;
            processGrid.DefaultCellStyle = dataGridViewCellStyle12;
            processGrid.Dock = DockStyle.Fill;
            processGrid.EnableHeadersVisualStyles = false;
            processGrid.GridColor = Color.FromArgb(229, 231, 235);
            processGrid.Location = new Point(0, 42);
            processGrid.MultiSelect = false;
            processGrid.Name = "processGrid";
            processGrid.RowHeadersVisible = false;
            processGrid.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
            processGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            processGrid.Size = new Size(773, 377);
            processGrid.TabIndex = 0;
            // 
            // processContextMenu
            // 
            processContextMenu.BackColor = Color.White;
            processContextMenu.Font = new Font("Segoe UI", 9F);
            processContextMenu.Items.AddRange(new ToolStripItem[] { miOpenLocation, miKillProcess, miProperties, копироватьToolStripMenuItem, подцветкаДеревоToolStripMenuItem, поискВИнтернетеToolStripMenuItem });
            processContextMenu.Name = "processContextMenu";
            processContextMenu.ShowImageMargin = false;
            processContextMenu.Size = new Size(220, 136);
            processContextMenu.Opening += processContextMenu_Opening;
            // 
            // miOpenLocation
            // 
            miOpenLocation.Name = "miOpenLocation";
            miOpenLocation.Size = new Size(219, 22);
            miOpenLocation.Text = "Открыть расположение файла";
            miOpenLocation.Click += miOpenLocation_Click;
            // 
            // miKillProcess
            // 
            miKillProcess.ForeColor = Color.FromArgb(185, 28, 28);
            miKillProcess.Name = "miKillProcess";
            miKillProcess.Size = new Size(219, 22);
            miKillProcess.Text = "Завершить процесс";
            miKillProcess.Click += miKillProcess_Click;
            // 
            // miProperties
            // 
            miProperties.Name = "miProperties";
            miProperties.Size = new Size(219, 22);
            miProperties.Text = "Свойства";
            miProperties.Click += miProperties_Click;
            // 
            // копироватьToolStripMenuItem
            // 
            копироватьToolStripMenuItem.Name = "копироватьToolStripMenuItem";
            копироватьToolStripMenuItem.Size = new Size(219, 22);
            копироватьToolStripMenuItem.Text = "копировать ";
            // 
            // подцветкаДеревоToolStripMenuItem
            // 
            подцветкаДеревоToolStripMenuItem.Name = "подцветкаДеревоToolStripMenuItem";
            подцветкаДеревоToolStripMenuItem.Size = new Size(219, 22);
            подцветкаДеревоToolStripMenuItem.Text = "подцветка дерево";
            // 
            // поискВИнтернетеToolStripMenuItem
            // 
            поискВИнтернетеToolStripMenuItem.Name = "поискВИнтернетеToolStripMenuItem";
            поискВИнтернетеToolStripMenuItem.Size = new Size(219, 22);
            поискВИнтернетеToolStripMenuItem.Text = "поиск в интернете ";
            // 
            // topPanel
            // 
            topPanel.BackColor = Color.White;
            topPanel.Controls.Add(button2);
            topPanel.Controls.Add(button1);
            topPanel.Dock = DockStyle.Top;
            topPanel.Location = new Point(0, 0);
            topPanel.Name = "topPanel";
            topPanel.Padding = new Padding(12, 0, 12, 0);
            topPanel.Size = new Size(773, 42);
            topPanel.TabIndex = 2;
            // 
            // button1
            // 
            button1.Location = new Point(12, 10);
            button1.Name = "button1";
            button1.Size = new Size(84, 26);
            button1.TabIndex = 1;
            button1.Text = "perfomans";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click_1;
            // 
            // statusStrip
            // 
            statusStrip.BackColor = Color.FromArgb(243, 244, 246);
            statusStrip.Items.AddRange(new ToolStripItem[] { lblStatus });
            statusStrip.Location = new Point(0, 419);
            statusStrip.Name = "statusStrip";
            statusStrip.Size = new Size(773, 22);
            statusStrip.SizingGrip = false;
            statusStrip.TabIndex = 3;
            // 
            // lblStatus
            // 
            lblStatus.ForeColor = Color.FromArgb(107, 114, 128);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new Size(226, 17);
            lblStatus.Text = "Processarium — мониторинг процессов";
            // 
            // button2
            // 
            button2.Location = new Point(102, 10);
            button2.Name = "button2";
            button2.Size = new Size(90, 26);
            button2.TabIndex = 2;
            button2.Text = "Scaner";
            button2.UseVisualStyleBackColor = true;
            button2.Click += button2_Click;
            // 
            // Processarium
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(245, 246, 250);
            ClientSize = new Size(773, 441);
            Controls.Add(processGrid);
            Controls.Add(statusStrip);
            Controls.Add(topPanel);
            Font = new Font("Segoe UI", 9F);
            MinimumSize = new Size(600, 400);
            Name = "Processarium";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Processarium";
            Load += Form1_Load;
            ((System.ComponentModel.ISupportInitialize)processGrid).EndInit();
            processContextMenu.ResumeLayout(false);
            topPanel.ResumeLayout(false);
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion
        private DataGridView processGrid;
        private ContextMenuStrip processContextMenu;
        private ToolStripMenuItem miOpenLocation;
        private ToolStripMenuItem miKillProcess;
        private ToolStripMenuItem miProperties;
        private Panel topPanel;
        private StatusStrip statusStrip;
        private ToolStripStatusLabel lblStatus;
        private Button button1;
        private ToolStripMenuItem копироватьToolStripMenuItem;
        private ToolStripMenuItem подцветкаДеревоToolStripMenuItem;
        private ToolStripMenuItem поискВИнтернетеToolStripMenuItem;
        private Button button2;
    }
}