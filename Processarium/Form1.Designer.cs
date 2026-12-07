namespace Processarium
{
    partial class Processarium
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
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
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            processGrid = new DataGridView();
            processContextMenu = new ContextMenuStrip(components);
            miOpenLocation = new ToolStripMenuItem();
            miKillProcess = new ToolStripMenuItem();
            miProperties = new ToolStripMenuItem();
            bbbb = new Button();
            ((System.ComponentModel.ISupportInitialize)processGrid).BeginInit();
            processContextMenu.SuspendLayout();
            SuspendLayout();
            // 
            // processGrid
            // 
            processGrid.AllowUserToOrderColumns = true;
            processGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            processGrid.BackgroundColor = SystemColors.Control;
            processGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            processGrid.Location = new Point(1, 50);
            processGrid.Name = "processGrid";
            processGrid.Size = new Size(799, 398);
            processGrid.TabIndex = 0;
            processGrid.CellContentClick += dataGridView1_CellContentClick;
            // 
            // processContextMenu
            // 
            processContextMenu.Items.AddRange(new ToolStripItem[] { miOpenLocation, miKillProcess, miProperties });
            processContextMenu.Name = "processContextMenu";
            processContextMenu.Size = new Size(245, 70);
            processContextMenu.Opening += processContextMenu_Opening;
            // 
            // miOpenLocation
            // 
            miOpenLocation.Name = "miOpenLocation";
            miOpenLocation.Size = new Size(244, 22);
            miOpenLocation.Text = "Открыть расположение файла";
            miOpenLocation.Click += miOpenLocation_Click;
            // 
            // miKillProcess
            // 
            miKillProcess.Name = "miKillProcess";
            miKillProcess.Size = new Size(244, 22);
            miKillProcess.Text = "Завершить процесс";
            miKillProcess.Click += miKillProcess_Click;
            // 
            // miProperties
            // 
            miProperties.Name = "miProperties";
            miProperties.Size = new Size(244, 22);
            miProperties.Text = "Свойства";
            miProperties.Click += miProperties_Click;
            // 
            // bbbb
            // 
            bbbb.Location = new Point(1, 1);
            bbbb.Name = "bbbb";
            bbbb.Size = new Size(63, 23);
            bbbb.TabIndex = 1;
            bbbb.Text = "over";
            bbbb.UseVisualStyleBackColor = true;
            bbbb.Click += bbbb_Click;
            // 
            // Processarium
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(bbbb);
            Controls.Add(processGrid);
            Name = "Processarium";
            StartPosition = FormStartPosition.Manual;
            Text = "Form1";
            Load += Form1_Load;
            ((System.ComponentModel.ISupportInitialize)processGrid).EndInit();
            processContextMenu.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion
        private DataGridView processGrid;
        private ContextMenuStrip processContextMenu;
        private ToolStripMenuItem miOpenLocation;
        private ToolStripMenuItem miKillProcess;
        private ToolStripMenuItem miProperties;
        private Button bbbb;
    }
}
