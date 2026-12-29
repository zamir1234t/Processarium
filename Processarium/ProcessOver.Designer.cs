namespace Processarium
{
    partial class ProcessOver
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
            System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea5 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
            System.Windows.Forms.DataVisualization.Charting.Legend legend5 = new System.Windows.Forms.DataVisualization.Charting.Legend();
            System.Windows.Forms.DataVisualization.Charting.Series series5 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea6 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
            System.Windows.Forms.DataVisualization.Charting.Legend legend6 = new System.Windows.Forms.DataVisualization.Charting.Legend();
            System.Windows.Forms.DataVisualization.Charting.Series series6 = new System.Windows.Forms.DataVisualization.Charting.Series();
            chartMain = new System.Windows.Forms.DataVisualization.Charting.Chart();
            graphLayout = new TableLayoutPanel();
            chartRam = new System.Windows.Forms.DataVisualization.Charting.Chart();
            leftInfoPanel = new Panel();
            disks = new Label();
            GPUtemp = new Label();
            lblCpuTemp = new Label();
            lblCoreCount = new Label();
            topHeaderPanel = new Panel();
            lblHeaderTitle = new Label();
            bottomTimePanel = new Panel();
            lblTimeMid = new Label();
            lblTimeStart = new Label();
            lblTimeEnd = new Label();
            timerLive = new System.Windows.Forms.Timer(components);
            ((System.ComponentModel.ISupportInitialize)chartMain).BeginInit();
            graphLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)chartRam).BeginInit();
            leftInfoPanel.SuspendLayout();
            topHeaderPanel.SuspendLayout();
            bottomTimePanel.SuspendLayout();
            SuspendLayout();
            // 
            // chartMain
            // 
            chartArea5.AxisX.Interval = 10D;
            chartArea5.AxisX.IntervalType = System.Windows.Forms.DataVisualization.Charting.DateTimeIntervalType.Seconds;
            chartArea5.AxisX.LabelStyle.Format = "HH:mm:ss";
            chartArea5.AxisX.LineColor = Color.SteelBlue;
            chartArea5.AxisX.MajorGrid.LineColor = Color.FromArgb(190, 215, 240);
            chartArea5.AxisY.LineColor = Color.SteelBlue;
            chartArea5.AxisY.MajorGrid.LineColor = Color.FromArgb(190, 215, 240);
            chartArea5.AxisY.Maximum = 100D;
            chartArea5.AxisY.Minimum = 0D;
            chartArea5.AxisY.Title = "%";
            chartArea5.AxisY.TitleForeColor = Color.SteelBlue;
            chartArea5.BackColor = Color.White;
            chartArea5.Name = "chartAreaMain";
            chartMain.ChartAreas.Add(chartArea5);
            chartMain.Dock = DockStyle.Fill;
            legend5.Enabled = false;
            legend5.Name = "legendMain";
            chartMain.Legends.Add(legend5);
            chartMain.Location = new Point(3, 3);
            chartMain.Name = "chartMain";
            series5.BorderWidth = 2;
            series5.ChartArea = "chartAreaMain";
            series5.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series5.Color = Color.FromArgb(0, 99, 177);
            series5.Legend = "legendMain";
            series5.Name = "seriesTotal";
            chartMain.Series.Add(series5);
            chartMain.Size = new Size(334, 212);
            chartMain.TabIndex = 0;
            // 
            // graphLayout
            // 
            graphLayout.BackColor = Color.White;
            graphLayout.ColumnCount = 2;
            graphLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49.4623642F));
            graphLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50.5376358F));
            graphLayout.Controls.Add(chartMain, 0, 0);
            graphLayout.Controls.Add(chartRam, 0, 1);
            graphLayout.Dock = DockStyle.Fill;
            graphLayout.Location = new Point(208, 30);
            graphLayout.Name = "graphLayout";
            graphLayout.RowCount = 2;
            graphLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            graphLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            graphLayout.Size = new Size(689, 436);
            graphLayout.TabIndex = 4;
            // 
            // chartRam
            // 
            chartArea6.Name = "ChartArea1";
            chartRam.ChartAreas.Add(chartArea6);
            chartRam.Dock = DockStyle.Fill;
            legend6.Name = "Legend1";
            chartRam.Legends.Add(legend6);
            chartRam.Location = new Point(3, 221);
            chartRam.Name = "chartRam";
            series6.ChartArea = "ChartArea1";
            series6.Legend = "Legend1";
            series6.Name = "Series1";
            chartRam.Series.Add(series6);
            chartRam.Size = new Size(334, 212);
            chartRam.TabIndex = 1;
            chartRam.Text = "chart1";
            // 
            // leftInfoPanel
            // 
            leftInfoPanel.BackColor = Color.WhiteSmoke;
            leftInfoPanel.Controls.Add(disks);
            leftInfoPanel.Controls.Add(GPUtemp);
            leftInfoPanel.Controls.Add(lblCpuTemp);
            leftInfoPanel.Controls.Add(lblCoreCount);
            leftInfoPanel.Dock = DockStyle.Left;
            leftInfoPanel.Location = new Point(0, 30);
            leftInfoPanel.Name = "leftInfoPanel";
            leftInfoPanel.Padding = new Padding(10, 8, 10, 8);
            leftInfoPanel.Size = new Size(208, 436);
            leftInfoPanel.TabIndex = 1;
            // 
            // disks
            // 
            disks.AutoSize = true;
            disks.Location = new Point(12, 90);
            disks.Name = "disks";
            disks.Size = new Size(28, 15);
            disks.TabIndex = 3;
            disks.Text = "disk";
            disks.Click += label1_Click_1;
            // 
            // GPUtemp
            // 
            GPUtemp.Dock = DockStyle.Top;
            GPUtemp.Location = new Point(10, 54);
            GPUtemp.Name = "GPUtemp";
            GPUtemp.Size = new Size(188, 21);
            GPUtemp.TabIndex = 2;
            GPUtemp.Text = "GPU: —";
            GPUtemp.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblCpuTemp
            // 
            lblCpuTemp.Dock = DockStyle.Top;
            lblCpuTemp.Location = new Point(10, 32);
            lblCpuTemp.Name = "lblCpuTemp";
            lblCpuTemp.Size = new Size(188, 22);
            lblCpuTemp.TabIndex = 1;
            lblCpuTemp.Text = "CPU: —";
            lblCpuTemp.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblCoreCount
            // 
            lblCoreCount.Dock = DockStyle.Top;
            lblCoreCount.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblCoreCount.Location = new Point(10, 8);
            lblCoreCount.Name = "lblCoreCount";
            lblCoreCount.Size = new Size(188, 24);
            lblCoreCount.TabIndex = 0;
            lblCoreCount.Text = "Logical processors: —";
            lblCoreCount.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // topHeaderPanel
            // 
            topHeaderPanel.BackColor = Color.White;
            topHeaderPanel.Controls.Add(lblHeaderTitle);
            topHeaderPanel.Dock = DockStyle.Top;
            topHeaderPanel.Location = new Point(0, 0);
            topHeaderPanel.Name = "topHeaderPanel";
            topHeaderPanel.Size = new Size(897, 30);
            topHeaderPanel.TabIndex = 2;
            // 
            // lblHeaderTitle
            // 
            lblHeaderTitle.AutoSize = true;
            lblHeaderTitle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblHeaderTitle.Location = new Point(6, 6);
            lblHeaderTitle.Name = "lblHeaderTitle";
            lblHeaderTitle.Size = new Size(30, 15);
            lblHeaderTitle.TabIndex = 1;
            lblHeaderTitle.Text = "CPU";
            // 
            // bottomTimePanel
            // 
            bottomTimePanel.BackColor = Color.LightSkyBlue;
            bottomTimePanel.Controls.Add(lblTimeMid);
            bottomTimePanel.Controls.Add(lblTimeStart);
            bottomTimePanel.Controls.Add(lblTimeEnd);
            bottomTimePanel.Dock = DockStyle.Bottom;
            bottomTimePanel.Location = new Point(0, 466);
            bottomTimePanel.Name = "bottomTimePanel";
            bottomTimePanel.Size = new Size(897, 26);
            bottomTimePanel.TabIndex = 3;
            // 
            // lblTimeMid
            // 
            lblTimeMid.Dock = DockStyle.Fill;
            lblTimeMid.Location = new Point(90, 0);
            lblTimeMid.Name = "lblTimeMid";
            lblTimeMid.Size = new Size(717, 26);
            lblTimeMid.TabIndex = 0;
            lblTimeMid.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblTimeStart
            // 
            lblTimeStart.Dock = DockStyle.Left;
            lblTimeStart.Location = new Point(0, 0);
            lblTimeStart.Name = "lblTimeStart";
            lblTimeStart.Padding = new Padding(6, 0, 0, 0);
            lblTimeStart.Size = new Size(90, 26);
            lblTimeStart.TabIndex = 1;
            lblTimeStart.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblTimeEnd
            // 
            lblTimeEnd.Dock = DockStyle.Right;
            lblTimeEnd.Location = new Point(807, 0);
            lblTimeEnd.Name = "lblTimeEnd";
            lblTimeEnd.Padding = new Padding(0, 0, 6, 0);
            lblTimeEnd.Size = new Size(90, 26);
            lblTimeEnd.TabIndex = 2;
            lblTimeEnd.TextAlign = ContentAlignment.MiddleRight;
            // 
            // timerLive
            // 
            timerLive.Interval = 1000;
            // 
            // ProcessOver
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.White;
            ClientSize = new Size(897, 492);
            Controls.Add(graphLayout);
            Controls.Add(leftInfoPanel);
            Controls.Add(topHeaderPanel);
            Controls.Add(bottomTimePanel);
            MinimumSize = new Size(520, 320);
            Name = "ProcessOver";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "CPU";
            Load += ProcessOver_Load;
            ((System.ComponentModel.ISupportInitialize)chartMain).EndInit();
            graphLayout.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)chartRam).EndInit();
            leftInfoPanel.ResumeLayout(false);
            leftInfoPanel.PerformLayout();
            topHeaderPanel.ResumeLayout(false);
            topHeaderPanel.PerformLayout();
            bottomTimePanel.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.DataVisualization.Charting.Chart chartMain;
        private System.Windows.Forms.TableLayoutPanel graphLayout;
        private System.Windows.Forms.Panel leftInfoPanel;
        private System.Windows.Forms.Label lblCoreCount;
        private System.Windows.Forms.Label lblCpuTemp;
        private System.Windows.Forms.Label GPUtemp;
        private System.Windows.Forms.Panel topHeaderPanel;
        private System.Windows.Forms.Label lblHeaderTitle;
        private System.Windows.Forms.Panel bottomTimePanel;
        private System.Windows.Forms.Label lblTimeStart;
        private System.Windows.Forms.Label lblTimeMid;
        private System.Windows.Forms.Label lblTimeEnd;
        private System.Windows.Forms.Timer timerLive;
        private System.Windows.Forms.DataVisualization.Charting.Chart chartRam;
        private Label disks;
    }
}