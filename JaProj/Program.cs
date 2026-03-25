using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;

namespace JaProj
{
    static class Program
    {
        // C DLL
        [DllImport("CppDLL.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "MyRotateProcC")]
        private static extern void MyRotateProcC(
            IntPtr input, IntPtr output,
            int width, int height,
            int inStride, int outStride,
            int angle, int startY, int endY);

        [DllImport("JAAsm.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "MyRotateProcASM")]
        private static extern void MyRotateProcASM(
            IntPtr input, IntPtr output,
            int width, int height,
            int inStride, int outStride,
            int angle, int startY, int endY);

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Form form = new Form
            {
                Text = "Obracanie obrazu — C# vs ASM (wielowątkowość)",
                Size = new Size(1050, 820),
                StartPosition = FormStartPosition.CenterScreen,
                BackColor = Color.White
            };

            PictureBox picInput = new PictureBox
            {
                Location = new Point(30, 30),
                Size = new Size(480, 480),
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom
            };
            PictureBox picOutput = new PictureBox
            {
                Location = new Point(540, 30),
                Size = new Size(480, 480),
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom
            };
            form.Controls.Add(picInput);
            form.Controls.Add(picOutput);

            Label lblAngle = new Label { Text = "Kąt:", Location = new Point(40, 530), AutoSize = true, Font = new Font("Segoe UI", 10) };
            ComboBox cmbAngle = new ComboBox { Location = new Point(90, 525), Width = 80, Font = new Font("Segoe UI", 10), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbAngle.Items.AddRange(new object[] { "90", "180", "270" });
            cmbAngle.SelectedIndex = 0;

            Label lblThreads = new Label { Text = "Wątki:", Location = new Point(200, 530), AutoSize = true, Font = new Font("Segoe UI", 10) };

            NumericUpDown numThreads = new NumericUpDown
            {
                Location = new Point(255, 525),
                Width = 80,
                Font = new Font("Segoe UI", 10),
                Minimum = 0,
                Maximum = 64,
                Value = Environment.ProcessorCount
            };
            numThreads.ValueChanged += (s, e) =>
            {
                if (numThreads.Value == 0)
                    numThreads.Value = Environment.ProcessorCount;
            };

            CheckBox chkC = new CheckBox { Text = "C", Location = new Point(370, 525), Font = new Font("Segoe UI", 10), Checked = true };
            CheckBox chkASM = new CheckBox { Text = "ASM", Location = new Point(480, 525), Font = new Font("Segoe UI", 10) };
            chkC.CheckedChanged += (s, e) => { if (chkC.Checked) chkASM.Checked = false; };
            chkASM.CheckedChanged += (s, e) => { if (chkASM.Checked) chkC.Checked = false; };

            Button btnLoad = new Button { Text = "Wczytaj obraz", Location = new Point(30, 570), Size = new Size(160, 40), Font = new Font("Segoe UI", 10) };
            Button btnRun = new Button { Text = "Obróć obraz", Location = new Point(210, 570), Size = new Size(160, 40), Font = new Font("Segoe UI", 10) };
            Button btnSave = new Button { Text = "Zapisz wynik", Location = new Point(390, 570), Size = new Size(160, 40), Font = new Font("Segoe UI", 10) };

            Label lblTime = new Label { Text = "Czas: - ms", Location = new Point(570, 578), AutoSize = true, Font = new Font("Segoe UI", 10) };

            form.Controls.AddRange(new Control[] { lblAngle, cmbAngle, lblThreads, numThreads, chkC, chkASM, btnLoad, btnRun, btnSave, lblTime });

            Bitmap bmpInput = null;
            Bitmap bmpOutput = null;

            btnLoad.Click += (sender, e) =>
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Pliki graficzne (*.jpg;*.png;*.bmp)|*.jpg;*.png;*.bmp";
                    if (ofd.ShowDialog() == DialogResult.OK)
                    {
                        bmpInput?.Dispose();
                        bmpOutput?.Dispose();
                        bmpOutput = null;
                        bmpInput = new Bitmap(ofd.FileName);
                        bmpInput = bmpInput.Clone(
                            new Rectangle(0, 0, bmpInput.Width, bmpInput.Height),
                            PixelFormat.Format32bppArgb
                        );
                        picInput.Image = bmpInput;
                        picOutput.Image = null;
                    }
                }
            };

            btnSave.Click += (sender, e) =>
            {
                if (bmpOutput == null)
                {
                    MessageBox.Show("Brak obrazu wyjściowego do zapisania.", "Uwaga", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                using (SaveFileDialog sfd = new SaveFileDialog())
                {
                    sfd.Filter = "Bitmap (*.bmp)|*.bmp|PNG (*.png)|*.png|JPEG (*.jpg)|*.jpg";
                    sfd.DefaultExt = "png";
                    if (sfd.ShowDialog() == DialogResult.OK)
                    {
                        ImageFormat fmt = ImageFormat.Png;
                        if (sfd.FileName.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)) fmt = ImageFormat.Bmp;
                        else if (sfd.FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) fmt = ImageFormat.Jpeg;
                        bmpOutput.Save(sfd.FileName, fmt);
                    }
                }
            };

            btnRun.Click += (sender, e) =>
            {
                if (bmpInput == null)
                {
                    MessageBox.Show("Najpierw wczytaj obraz.", "Błąd", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int angle = int.Parse((string)cmbAngle.SelectedItem);
                int threadsCount = (int)numThreads.Value;
                threadsCount = (threadsCount == 0) ? Environment.ProcessorCount : threadsCount;

                int inW = bmpInput.Width;
                int inH = bmpInput.Height;
                int outW = (angle == 180) ? inW : inH;
                int outH = (angle == 180) ? inH : inW;

                bmpOutput?.Dispose();
                bmpOutput = new Bitmap(outW, outH, PixelFormat.Format32bppArgb);

                Rectangle rectIn = new Rectangle(0, 0, inW, inH);
                Rectangle rectOut = new Rectangle(0, 0, outW, outH);

                BitmapData dataIn = null;
                BitmapData dataOut = null;

                try
                {
                    dataIn = bmpInput.LockBits(rectIn, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    dataOut = bmpOutput.LockBits(rectOut, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);

                    int baseSlice = inH / threadsCount;
                    int remainder = inH % threadsCount;
                    Thread[] threads = new Thread[threadsCount];
                    Stopwatch sw = Stopwatch.StartNew();
                    for (int i = 0; i < threadsCount; i++)
                    {
                        int extra = (i < remainder) ? 1 : 0;
                        int startY = i * baseSlice + Math.Min(i, remainder);
                        int endY = startY + baseSlice + extra;
                        int localStart = startY;
                        int localEnd = endY;
                        int localAngle = angle;
                        int inStride = dataIn.Stride;
                        int outStride = dataOut.Stride;

                        // logowanie wartości
                        Console.WriteLine($"Thread {i} starting: StartY={startY}, EndY={endY}, Angle={angle}, inStride={inStride}, outStride={outStride}");

                        if (chkC.Checked)
                        {
                            threads[i] = new Thread(() =>
                                MyRotateProcC(dataIn.Scan0, dataOut.Scan0,
                                              inW, inH, inStride, outStride,
                                              localAngle, localStart, localEnd));
                        }
                        else
                        {
                            threads[i] = new Thread(() =>
                                MyRotateProcASM(dataIn.Scan0, dataOut.Scan0,
                                                inW, inH, inStride, outStride,
                                                localAngle, localStart, localEnd));
                        }

                        threads[i].IsBackground = true;
                        threads[i].Start();
                    }

                    foreach (Thread t in threads) t.Join();
                    sw.Stop();
                    lblTime.Text = "Czas: " + sw.ElapsedMilliseconds + " ms";
                }
                finally
                {
                    if (dataIn != null) bmpInput.UnlockBits(dataIn);
                    if (dataOut != null) bmpOutput.UnlockBits(dataOut);
                    picOutput.Image = bmpOutput;
                }
            };

            Application.Run(form);
        }
    }
}
