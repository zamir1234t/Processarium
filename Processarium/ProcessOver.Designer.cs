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
            System.Windows.Forms.DataVisualization.Charting.Series series2 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.Series series3 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.Series series4 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.Series series5 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.Series series6 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.Series series7 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.Series series8 = new System.Windows.Forms.DataVisualization.Charting.Series();
            chartMain = new System.Windows.Forms.DataVisualization.Charting.Chart();
            leftLegendPanel = new Panel();
            lblCpuTemp = new Label();
            lblSeriesHeader = new Label();
            lblTypeActual = new Label();
            pnlActual0 = new Panel();
            chkActual0 = new CheckBox();
            pnlActual1 = new Panel();
            chkActual1 = new CheckBox();
            pnlActual2 = new Panel();
            chkActual2 = new CheckBox();
            pnlActual3 = new Panel();
            chkActual3 = new CheckBox();
            lblTypeTarget = new Label();
            pnlTarget0 = new Panel();
            chkTarget0 = new CheckBox();
            pnlTarget1 = new Panel();
            chkTarget1 = new CheckBox();
            pnlTarget2 = new Panel();
            chkTarget2 = new CheckBox();
            pnlTarget3 = new Panel();
            chkTarget3 = new CheckBox();
            topHeaderPanel = new Panel();
            lblHeaderSubtitle = new Label();
            lblHeaderTitle = new Label();
            bottomTimePanel = new Panel();
            lblTimeMid = new Label();
            lblTimeStart = new Label();
            lblTimeEnd = new Label();
            timerLive = new System.Windows.Forms.Timer(components);
            GPUtemp = new Label();
            ((System.ComponentModel.ISupportInitialize)chartMain).BeginInit();
            leftLegendPanel.SuspendLayout();
            topHeaderPanel.SuspendLayout();
            bottomTimePanel.SuspendLayout();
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
            chartMain.Location = new Point(200, 30);
            chartMain.Name = "chartMain";
            series1.BorderWidth = 2;
            series1.ChartArea = "chartAreaMain";
            series1.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series1.Color = Color.Navy;
            series1.Legend = "legendMain";
            series1.Name = "seriesActual0";
            series2.ChartArea = "chartAreaMain";
            series2.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series2.Color = Color.LightBlue;
            series2.Legend = "legendMain";
            series2.Name = "seriesTarget0";
            series3.BorderWidth = 2;
            series3.ChartArea = "chartAreaMain";
            series3.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series3.Color = Color.MediumBlue;
            series3.Legend = "legendMain";
            series3.Name = "seriesActual1";
            series4.ChartArea = "chartAreaMain";
            series4.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series4.Color = Color.SkyBlue;
            series4.Legend = "legendMain";
            series4.Name = "seriesTarget1";
            series5.BorderWidth = 2;
            series5.ChartArea = "chartAreaMain";
            series5.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series5.Color = Color.DarkBlue;
            series5.Legend = "legendMain";
            series5.Name = "seriesActual2";
            series6.ChartArea = "chartAreaMain";
            series6.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series6.Color = Color.FromArgb(160, 200, 235);
            series6.Legend = "legendMain";
            series6.Name = "seriesTarget2";
            series7.BorderWidth = 2;
            series7.ChartArea = "chartAreaMain";
            series7.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series7.Color = Color.Blue;
            series7.Legend = "legendMain";
            series7.Name = "seriesActual3";
            series8.ChartArea = "chartAreaMain";
            series8.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.FastLine;
            series8.Color = Color.FromArgb(120, 170, 220);
            series8.Legend = "legendMain";
            series8.Name = "seriesTarget3";
            chartMain.Series.Add(series1);
            chartMain.Series.Add(series2);
            chartMain.Series.Add(series3);
            chartMain.Series.Add(series4);
            chartMain.Series.Add(series5);
            chartMain.Series.Add(series6);
            chartMain.Series.Add(series7);
            chartMain.Series.Add(series8);
            chartMain.Size = new Size(900, 644);
            chartMain.TabIndex = 0;
            // 
            // leftLegendPanel
            // 
            leftLegendPanel.BackColor = Color.WhiteSmoke;
            leftLegendPanel.Controls.Add(GPUtemp);
            leftLegendPanel.Controls.Add(lblCpuTemp);
            leftLegendPanel.Controls.Add(lblSeriesHeader);
            leftLegendPanel.Controls.Add(lblTypeActual);
            leftLegendPanel.Controls.Add(pnlActual0);
            leftLegendPanel.Controls.Add(chkActual0);
            leftLegendPanel.Controls.Add(pnlActual1);
            leftLegendPanel.Controls.Add(chkActual1);
            leftLegendPanel.Controls.Add(pnlActual2);
            leftLegendPanel.Controls.Add(chkActual2);
            leftLegendPanel.Controls.Add(pnlActual3);
            leftLegendPanel.Controls.Add(chkActual3);
            leftLegendPanel.Controls.Add(lblTypeTarget);
            leftLegendPanel.Controls.Add(pnlTarget0);
            leftLegendPanel.Controls.Add(chkTarget0);
            leftLegendPanel.Controls.Add(pnlTarget1);
            leftLegendPanel.Controls.Add(chkTarget1);
            leftLegendPanel.Controls.Add(pnlTarget2);
            leftLegendPanel.Controls.Add(chkTarget2);
            leftLegendPanel.Controls.Add(pnlTarget3);
            leftLegendPanel.Controls.Add(chkTarget3);
            leftLegendPanel.Dock = DockStyle.Left;
            leftLegendPanel.Location = new Point(0, 30);
            leftLegendPanel.Name = "leftLegendPanel";
            leftLegendPanel.Size = new Size(200, 644);
            leftLegendPanel.TabIndex = 1;
            // 
            // lblCpuTemp
            // 
            lblCpuTemp.AutoSize = true;
            lblCpuTemp.Location = new Point(12, 626);
            lblCpuTemp.Name = "lblCpuTemp";
            lblCpuTemp.Size = new Size(38, 15);
            lblCpuTemp.TabIndex = 19;
            lblCpuTemp.Text = "label1";
            lblCpuTemp.Click += label1_Click;
            // 
            // lblSeriesHeader
            // 
            lblSeriesHeader.AutoSize = true;
            lblSeriesHeader.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblSeriesHeader.Location = new Point(8, 8);
            lblSeriesHeader.Name = "lblSeriesHeader";
            lblSeriesHeader.Size = new Size(41, 15);
            lblSeriesHeader.TabIndex = 0;
            lblSeriesHeader.Text = "Series";
            // 
            // lblTypeActual
            // 
            lblTypeActual.AutoSize = true;
            lblTypeActual.ForeColor = Color.Navy;
            lblTypeActual.Location = new Point(8, 30);
            lblTypeActual.Name = "lblTypeActual";
            lblTypeActual.Size = new Size(71, 15);
            lblTypeActual.TabIndex = 1;
            lblTypeActual.Text = "Type: Actual";
            // 
            // pnlActual0
            // 
            pnlActual0.BackColor = Color.Navy;
            pnlActual0.Location = new Point(12, 52);
            pnlActual0.Name = "pnlActual0";
            pnlActual0.Size = new Size(18, 12);
            pnlActual0.TabIndex = 2;
            // 
            // chkActual0
            // 
            chkActual0.AutoSize = true;
            chkActual0.Checked = true;
            chkActual0.CheckState = CheckState.Checked;
            chkActual0.Location = new Point(36, 50);
            chkActual0.Name = "chkActual0";
            chkActual0.Size = new Size(61, 19);
            chkActual0.TabIndex = 3;
            chkActual0.Text = "CPU: 0";
            // 
            // pnlActual1
            // 
            pnlActual1.BackColor = Color.MediumBlue;
            pnlActual1.Location = new Point(12, 74);
            pnlActual1.Name = "pnlActual1";
            pnlActual1.Size = new Size(18, 12);
            pnlActual1.TabIndex = 4;
            // 
            // chkActual1
            // 
            chkActual1.AutoSize = true;
            chkActual1.Checked = true;
            chkActual1.CheckState = CheckState.Checked;
            chkActual1.Location = new Point(36, 72);
            chkActual1.Name = "chkActual1";
            chkActual1.Size = new Size(61, 19);
            chkActual1.TabIndex = 5;
            chkActual1.Text = "CPU: 1";
            // 
            // pnlActual2
            // 
            pnlActual2.BackColor = Color.DarkBlue;
            pnlActual2.Location = new Point(12, 96);
            pnlActual2.Name = "pnlActual2";
            pnlActual2.Size = new Size(18, 12);
            pnlActual2.TabIndex = 6;
            // 
            // chkActual2
            // 
            chkActual2.AutoSize = true;
            chkActual2.Checked = true;
            chkActual2.CheckState = CheckState.Checked;
            chkActual2.Location = new Point(36, 94);
            chkActual2.Name = "chkActual2";
            chkActual2.Size = new Size(61, 19);
            chkActual2.TabIndex = 7;
            chkActual2.Text = "CPU: 2";
            // 
            // pnlActual3
            // 
            pnlActual3.BackColor = Color.Blue;
            pnlActual3.Location = new Point(12, 118);
            pnlActual3.Name = "pnlActual3";
            pnlActual3.Size = new Size(18, 12);
            pnlActual3.TabIndex = 8;
            // 
            // chkActual3
            // 
            chkActual3.AutoSize = true;
            chkActual3.Checked = true;
            chkActual3.CheckState = CheckState.Checked;
            chkActual3.Location = new Point(36, 116);
            chkActual3.Name = "chkActual3";
            chkActual3.Size = new Size(61, 19);
            chkActual3.TabIndex = 9;
            chkActual3.Text = "CPU: 3";
            // 
            // lblTypeTarget
            // 
            lblTypeTarget.AutoSize = true;
            lblTypeTarget.ForeColor = Color.SteelBlue;
            lblTypeTarget.Location = new Point(8, 146);
            lblTypeTarget.Name = "lblTypeTarget";
            lblTypeTarget.Size = new Size(69, 15);
            lblTypeTarget.TabIndex = 10;
            lblTypeTarget.Text = "Type: Target";
            // 
            // pnlTarget0
            // 
            pnlTarget0.BackColor = Color.LightBlue;
            pnlTarget0.Location = new Point(12, 168);
            pnlTarget0.Name = "pnlTarget0";
            pnlTarget0.Size = new Size(18, 12);
            pnlTarget0.TabIndex = 11;
            // 
            // chkTarget0
            // 
            chkTarget0.AutoSize = true;
            chkTarget0.Checked = true;
            chkTarget0.CheckState = CheckState.Checked;
            chkTarget0.Location = new Point(36, 166);
            chkTarget0.Name = "chkTarget0";
            chkTarget0.Size = new Size(61, 19);
            chkTarget0.TabIndex = 12;
            chkTarget0.Text = "CPU: 0";
            // 
            // pnlTarget1
            // 
            pnlTarget1.BackColor = Color.SkyBlue;
            pnlTarget1.Location = new Point(12, 190);
            pnlTarget1.Name = "pnlTarget1";
            pnlTarget1.Size = new Size(18, 12);
            pnlTarget1.TabIndex = 13;
            // 
            // chkTarget1
            // 
            chkTarget1.AutoSize = true;
            chkTarget1.Checked = true;
            chkTarget1.CheckState = CheckState.Checked;
            chkTarget1.Location = new Point(36, 188);
            chkTarget1.Name = "chkTarget1";
            chkTarget1.Size = new Size(61, 19);
            chkTarget1.TabIndex = 14;
            chkTarget1.Text = "CPU: 1";
            // 
            // pnlTarget2
            // 
            pnlTarget2.BackColor = Color.FromArgb(160, 200, 235);
            pnlTarget2.Location = new Point(12, 212);
            pnlTarget2.Name = "pnlTarget2";
            pnlTarget2.Size = new Size(18, 12);
            pnlTarget2.TabIndex = 15;
            // 
            // chkTarget2
            // 
            chkTarget2.AutoSize = true;
            chkTarget2.Checked = true;
            chkTarget2.CheckState = CheckState.Checked;
            chkTarget2.Location = new Point(36, 210);
            chkTarget2.Name = "chkTarget2";
            chkTarget2.Size = new Size(61, 19);
            chkTarget2.TabIndex = 16;
            chkTarget2.Text = "CPU: 2";
            // 
            // pnlTarget3
            // 
            pnlTarget3.BackColor = Color.FromArgb(120, 170, 220);
            pnlTarget3.Location = new Point(12, 234);
            pnlTarget3.Name = "pnlTarget3";
            pnlTarget3.Size = new Size(18, 12);
            pnlTarget3.TabIndex = 17;
            // 
            // chkTarget3
            // 
            chkTarget3.AutoSize = true;
            chkTarget3.Checked = true;
            chkTarget3.CheckState = CheckState.Checked;
            chkTarget3.Location = new Point(36, 232);
            chkTarget3.Name = "chkTarget3";
            chkTarget3.Size = new Size(61, 19);
            chkTarget3.TabIndex = 18;
            chkTarget3.Text = "CPU: 3";
            // 
            // topHeaderPanel
            // 
            topHeaderPanel.BackColor = Color.White;
            topHeaderPanel.Controls.Add(lblHeaderSubtitle);
            topHeaderPanel.Controls.Add(lblHeaderTitle);
            topHeaderPanel.Dock = DockStyle.Top;
            topHeaderPanel.Location = new Point(0, 0);
            topHeaderPanel.Name = "topHeaderPanel";
            topHeaderPanel.Size = new Size(1100, 30);
            topHeaderPanel.TabIndex = 2;
            // 
            // lblHeaderSubtitle
            // 
            lblHeaderSubtitle.AutoSize = true;
            lblHeaderSubtitle.ForeColor = Color.DimGray;
            lblHeaderSubtitle.Location = new Point(120, 8);
            lblHeaderSubtitle.Name = "lblHeaderSubtitle";
            lblHeaderSubtitle.Size = new Size(104, 15);
            lblHeaderSubtitle.TabIndex = 0;
            lblHeaderSubtitle.Text = "State by Type, Cpu";
            // 
            // lblHeaderTitle
            // 
            lblHeaderTitle.AutoSize = true;
            lblHeaderTitle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblHeaderTitle.Location = new Point(6, 6);
            lblHeaderTitle.Name = "lblHeaderTitle";
            lblHeaderTitle.Size = new Size(92, 15);
            lblHeaderTitle.TabIndex = 1;
            lblHeaderTitle.Text = "CPU Idle States";
            // 
            // bottomTimePanel
            // 
            bottomTimePanel.BackColor = Color.LightSkyBlue;
            bottomTimePanel.Controls.Add(lblTimeMid);
            bottomTimePanel.Controls.Add(lblTimeStart);
            bottomTimePanel.Controls.Add(lblTimeEnd);
            bottomTimePanel.Dock = DockStyle.Bottom;
            bottomTimePanel.Location = new Point(0, 674);
            bottomTimePanel.Name = "bottomTimePanel";
            bottomTimePanel.Size = new Size(1100, 26);
            bottomTimePanel.TabIndex = 3;
            // 
            // lblTimeMid
            // 
            lblTimeMid.Dock = DockStyle.Fill;
            lblTimeMid.Location = new Point(90, 0);
            lblTimeMid.Name = "lblTimeMid";
            lblTimeMid.Size = new Size(920, 26);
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
            lblTimeEnd.Location = new Point(1010, 0);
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
            // GPUtemp
            // 
            GPUtemp.AutoSize = true;
            GPUtemp.Location = new Point(12, 600);
            GPUtemp.Name = "GPUtemp";
            GPUtemp.Size = new Size(38, 15);
            GPUtemp.TabIndex = 20;
            GPUtemp.Text = "label1";
            // 
            // ProcessOver
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.White;
            ClientSize = new Size(1100, 700);
            Controls.Add(chartMain);
            Controls.Add(leftLegendPanel);
            Controls.Add(topHeaderPanel);
            Controls.Add(bottomTimePanel);
            Name = "ProcessOver";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "CPU Idle States";
            Load += ProcessOver_Load;
            ((System.ComponentModel.ISupportInitialize)chartMain).EndInit();
            leftLegendPanel.ResumeLayout(false);
            leftLegendPanel.PerformLayout();
            topHeaderPanel.ResumeLayout(false);
            topHeaderPanel.PerformLayout();
            bottomTimePanel.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.DataVisualization.Charting.Chart chartMain;
        private System.Windows.Forms.DataVisualization.Charting.ChartArea chartAreaMain;
        private System.Windows.Forms.DataVisualization.Charting.Legend legendMain;
        private System.Windows.Forms.DataVisualization.Charting.Series seriesActual0;
        private System.Windows.Forms.DataVisualization.Charting.Series seriesTarget0;
        private System.Windows.Forms.DataVisualization.Charting.Series seriesActual1;
        private System.Windows.Forms.DataVisualization.Charting.Series seriesTarget1;
        private System.Windows.Forms.DataVisualization.Charting.Series seriesActual2;
        private System.Windows.Forms.DataVisualization.Charting.Series seriesTarget2;
        private System.Windows.Forms.DataVisualization.Charting.Series seriesActual3;
        private System.Windows.Forms.DataVisualization.Charting.Series seriesTarget3;
        private System.Windows.Forms.Panel leftLegendPanel;
        private System.Windows.Forms.Label lblSeriesHeader;
        private System.Windows.Forms.Label lblTypeActual;
        private System.Windows.Forms.Label lblTypeTarget;
        private System.Windows.Forms.Panel pnlActual0;
        private System.Windows.Forms.CheckBox chkActual0;
        private System.Windows.Forms.Panel pnlActual1;
        private System.Windows.Forms.CheckBox chkActual1;
        private System.Windows.Forms.Panel pnlActual2;
        private System.Windows.Forms.CheckBox chkActual2;
        private System.Windows.Forms.Panel pnlActual3;
        private System.Windows.Forms.CheckBox chkActual3;
        private System.Windows.Forms.Panel pnlTarget0;
        private System.Windows.Forms.CheckBox chkTarget0;
        private System.Windows.Forms.Panel pnlTarget1;
        private System.Windows.Forms.CheckBox chkTarget1;
        private System.Windows.Forms.Panel pnlTarget2;
        private System.Windows.Forms.CheckBox chkTarget2;
        private System.Windows.Forms.Panel pnlTarget3;
        private System.Windows.Forms.CheckBox chkTarget3;
        private System.Windows.Forms.Panel topHeaderPanel;
        private System.Windows.Forms.Label lblHeaderTitle;
        private System.Windows.Forms.Label lblHeaderSubtitle;
        private System.Windows.Forms.Panel bottomTimePanel;
        private System.Windows.Forms.Label lblTimeStart;
        private System.Windows.Forms.Label lblTimeMid;
        private System.Windows.Forms.Label lblTimeEnd;
        private System.Windows.Forms.Timer timerLive;
        private Label lblCpuTemp;
        private Label GPUtemp;
    }
}