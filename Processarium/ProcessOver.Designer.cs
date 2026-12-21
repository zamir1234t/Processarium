// ProcessOver.Designer.cs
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
            System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea1 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
            System.Windows.Forms.DataVisualization.Charting.Legend legend1 = new System.Windows.Forms.DataVisualization.Charting.Legend();
            System.Windows.Forms.DataVisualization.Charting.Series series1 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea2 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
            System.Windows.Forms.DataVisualization.Charting.Legend legend2 = new System.Windows.Forms.DataVisualization.Charting.Legend();
            System.Windows.Forms.DataVisualization.Charting.Series series2 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea3 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
            System.Windows.Forms.DataVisualization.Charting.Legend legend3 = new System.Windows.Forms.DataVisualization.Charting.Legend();
            System.Windows.Forms.DataVisualization.Charting.Series series3 = new System.Windows.Forms.DataVisualization.Charting.Series();
            chartMain = new System.Windows.Forms.DataVisualization.Charting.Chart();
            graphLayout = new TableLayoutPanel();
            chartDisk = new System.Windows.Forms.DataVisualization.Charting.Chart();
            leftInfoPanel = new Panel();
            label1 = new Label();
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
            chart1 = new System.Windows.Forms.DataVisualization.Charting.Chart();
            ((System.ComponentModel.ISupportInitialize)chartMain).BeginInit();
            graphLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)chartDisk).BeginInit();
            leftInfoPanel.SuspendLayout();
            topHeaderPanel.SuspendLayout();
            bottomTimePanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)chart1).BeginInit();
            SuspendLayout();
            // 
            // chartMain
            // 
            chartArea1.AxisX.Interval = 10D;
            chartArea1.AxisX.IntervalType = System.Windows.Forms.DataVisualization.Charting.DateTimeIntervalType.Seconds;
            chartArea1.AxisX.LabelStyle.Format = "HH:mm:ss";
            chartArea1.AxisX.LineColor = Color.SteelBlue;
            chartArea1.AxisX.MajorGrid.LineColor = Color.FromArgb(190, 215, 240);
            chartArea1.AxisY.LineColor = Color.SteelBlue;
            chartArea1.AxisY.MajorGrid.LineColor = Color.FromArgb(190, 215, 240);
            chartArea1.AxisY.Maximum = 100D;
            chartArea1.AxisY.Minimum = 0D;
            chartArea1.AxisY.Title = "%";
            chartArea1.AxisY.TitleForeColor = Color.SteelBlue;
            chartArea1.BackColor = Color.White;
            chartArea1.Name = "chartAreaMain";
            chartMain.ChartAreas.Add(chartArea1);
            chartMain.Dock = DockStyle.Fill;
            legend1.Enabled = false;
            legend1.Name = "legendMain";
            chartMain.Legends.Add(legend1);
            chartMain.Location = new Point(3, 3);
            chartMain.Name = "chartMain";
            series1.BorderWidth = 2;
            series1.ChartArea = "chartAreaMain";
            series1.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series1.Color = Color.FromArgb(0, 99, 177);
            series1.Legend = "legendMain";
            series1.Name = "seriesTotal";
            chartMain.Series.Add(series1);
            chartMain.Size = new Size(272, 161);
            chartMain.TabIndex = 0;
            // 
            // graphLayout
            // 
            graphLayout.BackColor = Color.White;
            graphLayout.ColumnCount = 2;
            graphLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49.82079F));
            graphLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50.17921F));
            graphLayout.Controls.Add(chartMain, 0, 0);
            graphLayout.Controls.Add(chartDisk, 1, 0);
            graphLayout.Controls.Add(chart1, 0, 1);
            graphLayout.Dock = DockStyle.Fill;
            graphLayout.Location = new Point(208, 30);
            graphLayout.Name = "graphLayout";
            graphLayout.RowCount = 2;
            graphLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            graphLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            graphLayout.Size = new Size(558, 334);
            graphLayout.TabIndex = 4;
            // 
            // chartDisk
            // 
            chartArea2.Name = "ChartArea1";
            chartDisk.ChartAreas.Add(chartArea2);
            chartDisk.Dock = DockStyle.Fill;
            legend2.Name = "Legend1";
            chartDisk.Legends.Add(legend2);
            chartDisk.Location = new Point(281, 3);
            chartDisk.Name = "chartDisk";
            series2.ChartArea = "ChartArea1";
            series2.Legend = "Legend1";
            series2.Name = "Series1";
            chartDisk.Series.Add(series2);
            chartDisk.Size = new Size(274, 161);
            chartDisk.TabIndex = 1;
            chartDisk.Text = "chart1";
            // 
            // leftInfoPanel
            // 
            leftInfoPanel.BackColor = Color.WhiteSmoke;
            leftInfoPanel.Controls.Add(label1);
            leftInfoPanel.Controls.Add(GPUtemp);
            leftInfoPanel.Controls.Add(lblCpuTemp);
            leftInfoPanel.Controls.Add(lblCoreCount);
            leftInfoPanel.Dock = DockStyle.Left;
            leftInfoPanel.Location = new Point(0, 30);
            leftInfoPanel.Name = "leftInfoPanel";
            leftInfoPanel.Padding = new Padding(10, 8, 10, 8);
            leftInfoPanel.Size = new Size(208, 334);
            leftInfoPanel.TabIndex = 1;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(10, 86);
            label1.Name = "label1";
            label1.Size = new Size(38, 15);
            label1.TabIndex = 3;
            label1.Text = "label1";
            label1.Click += label1_Click;
            // 
            // GPUtemp
            // 
            GPUtemp.Dock = DockStyle.Top;
            GPUtemp.Location = new Point(10, 54);
            GPUtemp.Name = "GPUtemp";
            GPUtemp.Size = new Size(188, 22);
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
            topHeaderPanel.Size = new Size(766, 30);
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
            bottomTimePanel.Location = new Point(0, 364);
            bottomTimePanel.Name = "bottomTimePanel";
            bottomTimePanel.Size = new Size(766, 26);
            bottomTimePanel.TabIndex = 3;
            // 
            // lblTimeMid
            // 
            lblTimeMid.Dock = DockStyle.Fill;
            lblTimeMid.Location = new Point(90, 0);
            lblTimeMid.Name = "lblTimeMid";
            lblTimeMid.Size = new Size(586, 26);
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
            lblTimeEnd.Location = new Point(676, 0);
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
            // chart1
            // 
            chartArea3.Name = "ChartArea1";
            chart1.ChartAreas.Add(chartArea3);
            chart1.Dock = DockStyle.Fill;
            legend3.Name = "Legend1";
            chart1.Legends.Add(legend3);
            chart1.Location = new Point(3, 170);
            chart1.Name = "chart1";
            series3.ChartArea = "ChartArea1";
            series3.Legend = "Legend1";
            series3.Name = "Series1";
            chart1.Series.Add(series3);
            chart1.Size = new Size(272, 161);
            chart1.TabIndex = 2;
            chart1.Text = "chart1";
            // 
            // ProcessOver
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.White;
            ClientSize = new Size(766, 390);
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
            ((System.ComponentModel.ISupportInitialize)chartDisk).EndInit();
            leftInfoPanel.ResumeLayout(false);
            leftInfoPanel.PerformLayout();
            topHeaderPanel.ResumeLayout(false);
            topHeaderPanel.PerformLayout();
            bottomTimePanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)chart1).EndInit();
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
        private System.Windows.Forms.DataVisualization.Charting.Chart chartDisk;
        private Label label1;
        private System.Windows.Forms.DataVisualization.Charting.Chart chart1;
    }
}