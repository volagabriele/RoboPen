using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FanucSender
{
    public class Form1 : Form
    {
        // --- UI Controls ---
        private TextBox txtPhrase;
        private Button btnStart;
        private Button btnStop;
        private Label lblStatus;
        private Label lblCurrentChar;
        private Label lblCurrentValue;
        private Label lblProgress;
        private ProgressBar progressBar;
        private RichTextBox rtbLog;
        private Label lblCountdown;
        private NumericUpDown nudTimer;
        private NumericUpDown nudPollInterval;

        // --- Logic ---
        private List<(char letter, int value)> sequence;
        private int currentIndex = 0;
        private CancellationTokenSource cts;

        private static readonly HttpClient httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

        // URL scrittura registro Lettere (R[20])
        private const string URL_WRITE_LETTER = "http://192.168.36.200/KAREL/ComSet?sValue={0}&sIndx=20&sRealFlag=-1&sFc=2";
        // URL scrittura registro S (R[23])
        private const string URL_WRITE_S = "http://192.168.36.200/KAREL/ComSet?sValue={0}&sIndx=23&sRealFlag=-1&sFc=2";
        // URL lettura registro S (R[23])
        private const string URL_READ_S = "http://192.168.36.200/KAREL/ComGet?sIndx=23";

        public Form1()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = "Fanuc Robot - Register Sender";
            this.Size = new Size(660, 640);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(30, 30, 30);

            var lblTitle = new Label
            {
                Text = "FANUC REGISTER SENDER",
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = Color.Orange,
                AutoSize = true,
                Location = new Point(20, 15)
            };

            var lblPhrase = new Label
            {
                Text = "Frase da inviare:",
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.LightGray,
                AutoSize = true,
                Location = new Point(20, 55)
            };

            txtPhrase = new TextBox
            {
                Location = new Point(20, 75),
                Size = new Size(610, 28),
                Font = new Font("Segoe UI", 11),
                BackColor = Color.FromArgb(50, 50, 50),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                CharacterCasing = CharacterCasing.Upper
            };

            // --- Timer massimo di sicurezza ---
            var lblTimer = new Label
            {
                Text = "Timeout max attesa robot (sec):",
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.LightGray,
                AutoSize = true,
                Location = new Point(20, 118)
            };

            nudTimer = new NumericUpDown
            {
                Location = new Point(238, 114),
                Size = new Size(75, 26),
                Minimum = 1,
                Maximum = 3600,
                Value = 30,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = Color.FromArgb(50, 50, 50),
                ForeColor = Color.Gold,
                TextAlign = HorizontalAlignment.Center,
                BorderStyle = BorderStyle.FixedSingle,
                DecimalPlaces = 0
            };

            var lblTimerSec = new Label
            {
                Text = "sec",
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.LightGray,
                AutoSize = true,
                Location = new Point(320, 118)
            };

            // --- Intervallo polling ---
            var lblPoll = new Label
            {
                Text = "Polling ogni (ms):",
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.LightGray,
                AutoSize = true,
                Location = new Point(360, 118)
            };

            nudPollInterval = new NumericUpDown
            {
                Location = new Point(484, 114),
                Size = new Size(75, 26),
                Minimum = 100,
                Maximum = 5000,
                Value = 500,
                Increment = 100,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = Color.FromArgb(50, 50, 50),
                ForeColor = Color.LightSkyBlue,
                TextAlign = HorizontalAlignment.Center,
                BorderStyle = BorderStyle.FixedSingle,
                DecimalPlaces = 0
            };

            var lblPollMs = new Label
            {
                Text = "ms",
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.LightGray,
                AutoSize = true,
                Location = new Point(566, 118)
            };

            // --- Bottoni ---
            btnStart = new Button
            {
                Text = "▶  AVVIA",
                Location = new Point(20, 152),
                Size = new Size(295, 36),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = Color.FromArgb(0, 180, 80),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnStart.FlatAppearance.BorderSize = 0;
            btnStart.Click += BtnStart_Click;

            btnStop = new Button
            {
                Text = "■  STOP",
                Location = new Point(325, 152),
                Size = new Size(295, 36),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = Color.FromArgb(200, 50, 50),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Enabled = false
            };
            btnStop.FlatAppearance.BorderSize = 0;
            btnStop.Click += BtnStop_Click;

            // --- Pannello stato ---
            var panelStatus = new Panel
            {
                Location = new Point(20, 200),
                Size = new Size(610, 100),
                BackColor = Color.FromArgb(45, 45, 45)
            };

            lblStatus = new Label
            {
                Text = "In attesa...",
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.LightGray,
                AutoSize = true,
                Location = new Point(10, 8)
            };

            lblCurrentChar = new Label
            {
                Text = "Carattere: -",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.Orange,
                AutoSize = true,
                Location = new Point(10, 30)
            };

            lblCurrentValue = new Label
            {
                Text = "Valore sValue: -",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.CornflowerBlue,
                AutoSize = true,
                Location = new Point(10, 55)
            };

            lblCountdown = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.Gold,
                AutoSize = true,
                Location = new Point(320, 30)
            };

            lblProgress = new Label
            {
                Text = "Progresso: 0 / 0",
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.LightGray,
                AutoSize = true,
                Location = new Point(320, 55)
            };

            panelStatus.Controls.AddRange(new Control[]
            {
                lblStatus, lblCurrentChar, lblCurrentValue, lblCountdown, lblProgress
            });

            progressBar = new ProgressBar
            {
                Location = new Point(20, 310),
                Size = new Size(610, 16),
                Style = ProgressBarStyle.Continuous,
                ForeColor = Color.Orange
            };

            var lblLog = new Label
            {
                Text = "Log invii:",
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.LightGray,
                AutoSize = true,
                Location = new Point(20, 335)
            };

            rtbLog = new RichTextBox
            {
                Location = new Point(20, 355),
                Size = new Size(610, 240),
                Font = new Font("Consolas", 9),
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Color.LimeGreen,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                ScrollBars = RichTextBoxScrollBars.Vertical
            };

            this.Controls.AddRange(new Control[]
            {
                lblTitle,
                lblPhrase, txtPhrase,
                lblTimer, nudTimer, lblTimerSec,
                lblPoll, nudPollInterval, lblPollMs,
                btnStart, btnStop,
                panelStatus,
                progressBar,
                lblLog, rtbLog
            });
        }

        private List<(char, int)> BuildSequence(string phrase)
        {
            var result = new List<(char, int)>();
            foreach (char c in phrase.ToUpper())
            {
                if (c == ' ')
                    result.Add((' ', 27));
                else if (c >= 'A' && c <= 'Z')
                    result.Add((c, c - 'A' + 1));
            }
            return result;
        }

        private void BtnStart_Click(object sender, EventArgs e)
        {
            string phrase = txtPhrase.Text.Trim();
            if (string.IsNullOrEmpty(phrase))
            {
                MessageBox.Show("Inserisci una frase prima di avviare.", "Attenzione",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            sequence = BuildSequence(phrase);
            if (sequence.Count == 0)
            {
                MessageBox.Show("La frase non contiene lettere o spazi validi.", "Attenzione",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            currentIndex = 0;
            rtbLog.Clear();
            progressBar.Minimum = 0;
            progressBar.Maximum = sequence.Count;
            progressBar.Value = 0;

            btnStart.Enabled = false;
            btnStop.Enabled = true;
            txtPhrase.Enabled = false;
            nudTimer.Enabled = false;
            nudPollInterval.Enabled = false;

            cts = new CancellationTokenSource();

            int timeoutSec = (int)nudTimer.Value;
            int pollMs = (int)nudPollInterval.Value;

            Log($"Sequenza: {sequence.Count} caratteri | timeout: {timeoutSec}s | polling: {pollMs}ms");
            Log("Registro S=R[23]  |  Registro Lettere=R[20]");
            Log("----------------------------------------------");

            _ = RunSequenceAsync(timeoutSec, pollMs, cts.Token);
        }

        private void BtnStop_Click(object sender, EventArgs e)
        {
            cts?.Cancel();
            SetUI_Stopped();
            lblStatus.Text = "Fermato dall'utente.";
            Log("--- INVIO FERMATO ---");
        }

        private async Task RunSequenceAsync(int timeoutSec, int pollMs, CancellationToken token)
        {
            for (int i = 0; i < sequence.Count; i++)
            {
                if (token.IsCancellationRequested) break;

                currentIndex = i;
                var (letter, value) = sequence[i];
                string charDisplay = letter == ' ' ? "SPAZIO" : letter.ToString();

                UpdateStatus($"Invio '{charDisplay}'...", charDisplay, value, i + 1, sequence.Count);

                // STEP 1: scrivi PRIMA la lettera in R[20] (deve essere pronta prima del via)
                Log($"[{DateTime.Now:HH:mm:ss}] '{charDisplay}' → Imposto R[20]={value} (lettera)");
                bool ok = await WriteRegisterAsync(URL_WRITE_LETTER, value, token);
                if (!ok || token.IsCancellationRequested) break;

                OpenBrowser(string.Format(URL_WRITE_LETTER, value));

                // STEP 2: SOLO DOPO dai il via al robot impostando R[23]=1
                Log($"[{DateTime.Now:HH:mm:ss}] '{charDisplay}' → Imposto R[23]=1 (via al robot)");
                ok = await WriteRegisterAsync(URL_WRITE_S, 1, token);
                if (!ok || token.IsCancellationRequested) break;

                OpenBrowser(string.Format(URL_WRITE_S, 1));

                // STEP 3: polling su R[23] finché non torna a 0 (robot ha finito)
                UpdateLabel(lblStatus, $"Attendo che il robot esegua '{charDisplay}'...");
                Log($"[{DateTime.Now:HH:mm:ss}] Polling R[23]... attendo valore 0");

                bool done = await WaitForRegisterZeroAsync(pollMs, timeoutSec, token);

                if (token.IsCancellationRequested) break;

                if (done)
                    Log($"[{DateTime.Now:HH:mm:ss}] '{charDisplay}' → Robot ha completato ✓");
                else
                    Log($"[{DateTime.Now:HH:mm:ss}] '{charDisplay}' → TIMEOUT ({timeoutSec}s) — passo al prossimo");

                UpdateProgressBar(i + 1);
            }

            if (!token.IsCancellationRequested)
            {
                UpdateLabel(lblStatus, "Sequenza completata!");
                Log("=== SEQUENZA COMPLETATA ===");
            }

            Invoke(new Action(SetUI_Stopped));
        }

        // Scrive un valore su un registro tramite HTTP GET
        private async Task<bool> WriteRegisterAsync(string urlTemplate, int value, CancellationToken token)
        {
            string url = string.Format(urlTemplate, value);
            try
            {
                await httpClient.GetAsync(url, token);
                return true;
            }
            catch (Exception ex)
            {
                Log($"  ERRORE scrittura: {ex.Message}");
                return false;
            }
        }

        // Legge il valore di R[23] e aspetta che sia 0
        private async Task<bool> WaitForRegisterZeroAsync(int pollMs, int timeoutSec, CancellationToken token)
        {
            var deadline = DateTime.Now.AddSeconds(timeoutSec);
            int elapsed = 0;

            while (DateTime.Now < deadline && !token.IsCancellationRequested)
            {
                try
                {
                    var response = await httpClient.GetStringAsync(URL_READ_S);
                    // La risposta Fanuc ComGet è tipicamente un testo con il valore numerico
                    // es: "0" oppure XML/JSON a seconda del firmware — parse greedy del primo numero
                    string cleaned = System.Text.RegularExpressions.Regex.Match(response, @"-?\d+(\.\d+)?").Value;
                    if (double.TryParse(cleaned, System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out double val))
                    {
                        UpdateLabel(lblCountdown, $"R[23]={val} | atteso: 0 | {(int)(deadline - DateTime.Now).TotalSeconds}s");
                        if (Math.Abs(val) < 0.01)
                            return true;
                    }
                }
                catch (Exception ex)
                {
                    Log($"  ERRORE polling: {ex.Message}");
                }

                await Task.Delay(pollMs, token).ContinueWith(_ => { }); // ignora cancellation sul delay
                elapsed += pollMs;
            }

            UpdateLabel(lblCountdown, "");
            return false;
        }

        private void OpenBrowser(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch { /* ignora se il browser non si apre */ }
        }

        private void UpdateStatus(string status, string charDisplay, int value, int idx, int total)
        {
            if (InvokeRequired)
            {
                Invoke(new Action(() => UpdateStatus(status, charDisplay, value, idx, total)));
                return;
            }
            lblStatus.Text = status;
            lblCurrentChar.Text = $"Carattere: [{charDisplay}]";
            lblCurrentValue.Text = $"Valore sValue: {value}";
            lblProgress.Text = $"Progresso: {idx} / {total}";
        }

        private void UpdateLabel(Label lbl, string text)
        {
            if (InvokeRequired) Invoke(new Action(() => lbl.Text = text));
            else lbl.Text = text;
        }

        private void UpdateProgressBar(int value)
        {
            if (InvokeRequired) Invoke(new Action(() => progressBar.Value = value));
            else progressBar.Value = value;
        }

        private void SetUI_Stopped()
        {
            btnStart.Enabled = true;
            btnStop.Enabled = false;
            txtPhrase.Enabled = true;
            nudTimer.Enabled = true;
            nudPollInterval.Enabled = true;
            lblCountdown.Text = "";
        }

        private void Log(string message)
        {
            if (rtbLog.InvokeRequired)
                rtbLog.Invoke(new Action(() => Log(message)));
            else
            {
                rtbLog.AppendText(message + "\n");
                rtbLog.ScrollToCaret();
            }
        }
    }
}