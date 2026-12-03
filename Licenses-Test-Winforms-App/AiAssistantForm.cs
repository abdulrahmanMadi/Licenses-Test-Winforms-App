using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using LicenPro.Models.Usage;
using LicenPro.SDK;

namespace Licenses_Test_Winforms_App
{
    /// <summary>
    /// "AI assistant" window (2026-11-23, LicenPro.SDK 1.17). Shows the other way to count usage: not the license's own
    /// credits, but the AI tokens the app's assistant uses, reported to the vendor's LicenPro usage counter for this
    /// license. Works with every license type. The vendor turns it on under Product &gt; Usage API &gt; Settings
    /// ("Let the app report usage"). LicenPro counts and reports; the vendor bills from the numbers.
    /// The assistant's replies are simulated in this sample; the token counts are what a model would report.
    /// </summary>
    internal sealed class AiAssistantForm : Form
    {
        private static readonly Color Primary = Color.FromArgb(124, 58, 237);
        private static readonly Color PrimarySoft = Color.FromArgb(245, 243, 255);
        private static readonly Color Muted = Color.FromArgb(107, 114, 128);
        private static readonly Color Border = Color.FromArgb(229, 231, 235);
        private static readonly Color Success = Color.FromArgb(22, 163, 74);
        private static readonly Color Danger = Color.FromArgb(220, 38, 38);
        private static readonly Color Warning = Color.FromArgb(180, 83, 9);

        /// <summary>Simulated prompt overhead (instructions the assistant always sends), in tokens.</summary>
        private const int SystemPromptTokens = 180;

        private readonly LicenseClient? _client;
        private readonly ComboBox _model = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly TextBox _prompt = new()
        {
            Multiline = true, Dock = DockStyle.Top, Height = 62, ScrollBars = ScrollBars.Vertical,
            Text = "Write a polite reminder for invoice INV-1042 (EUR 1,250, due 10 days ago)."
        };
        private readonly Button _btnAsk = PrimaryButton("Ask", Primary);
        private readonly TextBox _reply = new()
        {
            Multiline = true, ReadOnly = true, Dock = DockStyle.Top, Height = 92, ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(249, 250, 251), BorderStyle = BorderStyle.FixedSingle
        };
        private readonly Label _status = new() { Dock = DockStyle.Top, AutoSize = false, Height = 38, Padding = new Padding(0, 4, 0, 0) };
        private readonly Label _monthTotal = new()
        {
            Text = "—", Font = new Font("Segoe UI", 20F, FontStyle.Bold), AutoSize = false, Dock = DockStyle.Top, Height = 40,
            TextAlign = ContentAlignment.MiddleLeft
        };
        private readonly Label _monthHint = new() { Dock = DockStyle.Top, Height = 20, ForeColor = Muted };
        private readonly ListView _byModel = new()
        {
            Dock = DockStyle.Top, Height = 86, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BorderStyle = BorderStyle.FixedSingle
        };
        private readonly ListView _history = new()
        {
            Dock = DockStyle.Top, Height = 120, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BorderStyle = BorderStyle.FixedSingle
        };
        private readonly Button _btnRefresh = OutlineButton("Refresh totals");
        private readonly Button _btnRetry = OutlineButton("Send unsent again");

        /// <summary>Reports the server did not get (network down). Kept with their event ids, so sending again never counts twice.</summary>
        private readonly List<UsageEvent> _unsent = new();

        /// <param name="client">The validated license client, or null when no license is loaded.</param>
        public AiAssistantForm(LicenseClient? client)
        {
            _client = client;

            Text = "AI assistant";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            Font = new Font("Segoe UI", 9F);
            BackColor = Color.White;

            _model.Items.AddRange(new object[] { "model-small", "model-large" });
            _model.SelectedIndex = 0;

            _byModel.Columns.Add("Model", 170);
            _byModel.Columns.Add("Requests", 80, HorizontalAlignment.Right);
            _byModel.Columns.Add("Input", 95, HorizontalAlignment.Right);
            _byModel.Columns.Add("Output", 95, HorizontalAlignment.Right);
            _byModel.Columns.Add("Total", 95, HorizontalAlignment.Right);

            _history.Columns.Add("Time", 70);
            _history.Columns.Add("Model", 100);
            _history.Columns.Add("Input", 70, HorizontalAlignment.Right);
            _history.Columns.Add("Output", 70, HorizontalAlignment.Right);
            _history.Columns.Add("Counter", 225);

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 8), AutoScroll = true };
            // Docked to the top, so added bottom-up.
            body.Controls.Add(InfoBox());
            body.Controls.Add(Spacer(12));
            body.Controls.Add(_byModel);
            body.Controls.Add(Spacer(4));
            body.Controls.Add(_monthHint);
            body.Controls.Add(_monthTotal);
            body.Controls.Add(SectionTitle("This license this month", "What the usage counter holds for this license: the app's reports and anything the vendor's server reported."));
            body.Controls.Add(Spacer(10));
            body.Controls.Add(Divider());
            body.Controls.Add(Spacer(8));
            body.Controls.Add(_history);
            body.Controls.Add(SectionTitle("Reported in this session", "One line per request. A request sent again shows \"already counted\": the same event id is never counted twice."));
            body.Controls.Add(Spacer(6));
            body.Controls.Add(_status);
            body.Controls.Add(_reply);
            body.Controls.Add(Spacer(6));
            body.Controls.Add(AskRow());
            body.Controls.Add(_prompt);
            body.Controls.Add(SectionTitle("Ask the assistant", "Each answer uses tokens. The app reports them for this license right after the answer."));

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(20, 12, 20, 12),
                BackColor = Color.FromArgb(249, 250, 251)
            };
            var close = OutlineButton("Close");
            close.Width = 100;
            close.Click += (_, _) => Close();
            _btnRefresh.Width = 130;
            _btnRetry.Width = 150;
            _btnRetry.Visible = false;
            footer.Controls.Add(close);
            footer.Controls.Add(_btnRefresh);
            footer.Controls.Add(_btnRetry);

            Controls.Add(body);
            Controls.Add(Divider(DockStyle.Bottom));
            Controls.Add(footer);
            Controls.Add(Divider());
            Controls.Add(Header());

            CancelButton = close;
            AcceptButton = _btnAsk;
            ClientSize = new Size(600, 820);
            // Fit a small screen (a 768 px VM): the body scrolls instead of the buttons hiding behind the taskbar.
            Load += (_, _) =>
            {
                var area = Screen.FromControl(Owner ?? this).WorkingArea;
                var chrome = Height - ClientSize.Height;
                if (Height > area.Height)
                    ClientSize = new Size(ClientSize.Width, area.Height - chrome);
                // The first control in tab order sits low in the scrolling body (controls are added bottom-up), so a
                // shortened window would open scrolled down past the question: start on the question instead.
                if (_prompt.Enabled)
                    ActiveControl = _prompt;
            };
            Shown += async (_, _) =>
            {
                var area = Screen.FromControl(this).WorkingArea;
                if (Bottom > area.Bottom)
                    Top = Math.Max(area.Top, area.Bottom - Height);
                body.AutoScrollPosition = Point.Empty;
                await RefreshTotalsAsync();
            };

            _btnAsk.Click += async (_, _) => await AskAsync();
            _btnRefresh.Click += async (_, _) => await RefreshTotalsAsync();
            _btnRetry.Click += async (_, _) => await SendUnsentAsync();

            if (client?.License == null)
            {
                _btnAsk.Enabled = _btnRefresh.Enabled = _prompt.Enabled = _model.Enabled = false;
                SetStatus("Validate a license first: the assistant reports its usage for that license.", Muted);
            }
        }

        private async Task AskAsync()
        {
            if (_client == null)
                return;
            var prompt = _prompt.Text.Trim();
            if (prompt.Length == 0)
            {
                SetStatus("Type a question for the assistant.", Danger);
                return;
            }

            var model = (string)_model.SelectedItem!;
            _btnAsk.Enabled = false;
            SetStatus("The assistant is writing...", Muted);
            await Task.Delay(400);
            var (reply, inputTokens, outputTokens) = Simulate(model, prompt);
            _reply.Text = reply;

            // One event per answer. Created once and kept if the report fails, so a retry sends the same id.
            var usage = UsageEvent.ForAiRequest(model, inputTokens, outputTokens);
            usage.EventId = UsageReportManager.CreateEventId("billcraft");
            usage.OccurredAt = DateTime.UtcNow;
            await ReportAsync(new List<UsageEvent> { usage });
            _btnAsk.Enabled = true;
        }

        private async Task ReportAsync(List<UsageEvent> events)
        {
            try
            {
                var result = await _client!.ReportUsageAsync(events);
                if (!result.Success && result.Results.Count == 0)
                {
                    if (result.IsRetryable)
                    {
                        Keep(events);
                        SetStatus($"The answer is ready, but the usage could not be reported ({result.ErrorCode}). It is kept and can be sent again.", Warning);
                        foreach (var e in events)
                            AddHistory(e, "not sent yet: " + result.ErrorCode, Warning);
                    }
                    else
                    {
                        SetStatus(Explain(result.ErrorCode, result.Message), Danger);
                        foreach (var e in events)
                            AddHistory(e, "refused: " + result.ErrorCode, Danger);
                    }
                    return;
                }

                foreach (var item in result.Results)
                {
                    var e = events.FirstOrDefault(x => x.EventId == item.EventId);
                    if (e == null)
                        continue;
                    _unsent.RemoveAll(x => x.EventId == e.EventId);
                    var (text, color) = item.Status switch
                    {
                        "accepted" => ("counted", Success),
                        "duplicate" => ("already counted (not counted again)", Muted),
                        "quarantined" => ("held for the vendor's review (over the hourly cap)", Warning),
                        _ => ("refused: " + (item.Code ?? "error"), Danger)
                    };
                    AddHistory(e, text, color);
                }
                _btnRetry.Visible = _unsent.Count > 0;

                var tokens = events.Sum(e => e.InputTokens + e.OutputTokens);
                SetStatus(result.Rejected > 0
                    ? $"The counter refused {result.Rejected} report(s): {result.Results.First(r => r.Status == "rejected").Message}"
                    : $"Reported {Num(tokens)} tokens for this license.", result.Rejected > 0 ? Danger : Success);
                await RefreshTotalsAsync();
            }
            catch (Exception ex)
            {
                Keep(events);
                SetStatus($"Could not reach the server: {ex.Message}. The usage is kept and can be sent again.", Warning);
            }
        }

        private async Task SendUnsentAsync()
        {
            if (_client == null || _unsent.Count == 0)
                return;
            _btnRetry.Enabled = false;
            SetStatus($"Sending {_unsent.Count} report(s) again with the same event ids...", Muted);
            await ReportAsync(_unsent.ToList());
            _btnRetry.Enabled = true;
        }

        private void Keep(IEnumerable<UsageEvent> events)
        {
            foreach (var e in events)
                if (_unsent.All(x => x.EventId != e.EventId))
                    _unsent.Add(e);
            _btnRetry.Visible = _unsent.Count > 0;
        }

        private async Task RefreshTotalsAsync()
        {
            if (_client?.License == null)
                return;
            _btnRefresh.Enabled = false;
            try
            {
                var usage = await _client.GetUsageAsync();
                if (!usage.Success)
                {
                    _monthTotal.Text = "—";
                    _monthHint.Text = Explain(usage.ErrorCode, usage.Message);
                    _monthHint.ForeColor = usage.ErrorCode is "AppReportingDisabled" or "UsageDisabled" ? Warning : Danger;
                    return;
                }

                _monthTotal.Text = $"{Num(usage.Total.TotalTokens)} tokens";
                var off = usage.AppReportingAllowed ? "" : "  ·  app reporting is off for this product";
                _monthHint.Text = usage.Total.EventCount == 0
                    ? "Nothing reported this month yet." + off
                    : $"{Num(usage.Total.EventCount)} request(s) since {usage.From:d MMM} (UTC)" + off;
                _monthHint.ForeColor = usage.AppReportingAllowed ? Muted : Warning;
                _byModel.Items.Clear();
                foreach (var m in usage.ByModel)
                {
                    var row = new ListViewItem(string.IsNullOrEmpty(m.Model) ? m.Meter ?? "—" : m.Model);
                    row.SubItems.Add(Num(m.EventCount));
                    row.SubItems.Add(Num(m.InputTokens + m.CachedInputTokens + m.CacheWriteTokens));
                    row.SubItems.Add(Num(m.OutputTokens + m.ReasoningTokens));
                    row.SubItems.Add(Num(m.TotalTokens));
                    _byModel.Items.Add(row);
                }
            }
            catch (Exception ex)
            {
                _monthHint.Text = $"Could not reach the server: {ex.Message}";
                _monthHint.ForeColor = Danger;
            }
            finally
            {
                _btnRefresh.Enabled = true;
            }
        }

        /// <summary>A canned answer and the tokens a model would report for it (about 4 characters per token).</summary>
        private static (string Reply, long InputTokens, long OutputTokens) Simulate(string model, string prompt)
        {
            var reply = model == "model-large"
                ? "Subject: Friendly reminder - invoice INV-1042\r\n\r\nDear customer,\r\n\r\nWe hope all is well. Our records show that invoice INV-1042 " +
                  "for EUR 1,250 was due ten days ago. If you have already paid, please disregard this message; otherwise we would be grateful " +
                  "if you could arrange payment this week. The invoice is attached for convenience. Do not hesitate to contact us with any questions.\r\n\r\nKind regards,\r\nBillCraft Accounts"
                : "Hello, a quick reminder that invoice INV-1042 (EUR 1,250) was due 10 days ago. Could you arrange payment this week? Thank you! - BillCraft";
            long Tokens(string text) => Math.Max(1, (long)Math.Ceiling(text.Length / 4.0));
            return (reply, SystemPromptTokens + Tokens(prompt), Tokens(reply));
        }

        private static string Explain(string? code, string? message) => code switch
        {
            "AppReportingDisabled" => "The vendor has not turned on app reporting for this product (Usage API > Settings > Let the app report usage).",
            "UsageDisabled" => "The vendor's usage counter is turned off for this product.",
            "LicenseExpired" => "This license has expired, so its usage is not counted.",
            "LicenseInvalid" => "This license is not valid any more.",
            "ApiKeyNotForProduct" => "The app's API key does not belong to this license's product.",
            _ => $"{message} ({code})"
        };

        private void AddHistory(UsageEvent e, string note, Color color)
        {
            var item = new ListViewItem(DateTime.Now.ToString("HH:mm:ss", CultureInfo.CurrentCulture)) { ForeColor = color == Success ? Color.FromArgb(17, 24, 39) : color };
            item.SubItems.Add(e.Model);
            item.SubItems.Add(Num(e.InputTokens));
            item.SubItems.Add(Num(e.OutputTokens));
            item.SubItems.Add(note);
            _history.Items.Insert(0, item);
        }

        private void SetStatus(string text, Color color)
        {
            _status.Text = text;
            _status.ForeColor = color;
        }

        private static string Num(long value) => value.ToString("#,0", CultureInfo.CurrentCulture);

        private Control AskRow()
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Top, Height = 40, ColumnCount = 3, RowCount = 1, Padding = new Padding(0, 4, 0, 0) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.Controls.Add(new Label { Text = "Model", Font = new Font("Segoe UI", 9F, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            row.Controls.Add(_model, 1, 0);
            _btnAsk.Dock = DockStyle.Right;
            _btnAsk.Width = 110;
            row.Controls.Add(_btnAsk, 2, 0);
            return row;
        }

        private Control Header()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 72, Padding = new Padding(24, 14, 24, 10) };
            var icon = new Label
            {
                Text = "✦", Font = new Font("Segoe UI Symbol", 16F, FontStyle.Bold), ForeColor = Primary, BackColor = PrimarySoft,
                Size = new Size(44, 44), Location = new Point(24, 14), TextAlign = ContentAlignment.MiddleCenter
            };
            var title = new Label { Text = "AI assistant", UseMnemonic = false, Font = new Font("Segoe UI", 12F, FontStyle.Bold), AutoSize = true, Location = new Point(80, 14) };
            var subtitle = new Label
            {
                Text = "The AI tokens it uses are counted for this license",
                ForeColor = Muted, AutoSize = true, Location = new Point(81, 40)
            };
            header.Controls.Add(icon);
            header.Controls.Add(title);
            header.Controls.Add(subtitle);
            return header;
        }

        private static Control InfoBox()
        {
            const string text =
                "•  This is not the license's credits: the app reports the AI tokens it used, and the vendor bills from them.\n" +
                "•  Works with any license type. The vendor turns it on per product.\n" +
                "•  Each answer has its own event id, so sending it again never counts twice.\n" +
                "•  The answers here are simulated; the token counts are what a model would report.";
            var box = new Panel
            {
                Dock = DockStyle.Top, Height = InfoBoxHeight(text), Padding = new Padding(14, 10, 14, 10), BackColor = PrimarySoft,
                BorderStyle = BorderStyle.FixedSingle
            };
            box.Controls.Add(new Label { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(76, 29, 149), Text = text });
            box.Controls.Add(new Label
            {
                Dock = DockStyle.Top, Height = 20, Text = "How AI usage is counted", Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(76, 29, 149)
            });
            return box;
        }

        /// <summary>
        /// Height that fits the info box's text at the body's width (600 px window, 24 px body padding, 14 px box
        /// padding, a scrollbar): a fixed height cut the last line off once the text wrapped.
        /// </summary>
        internal static int InfoBoxHeight(string text)
        {
            using var font = new Font("Segoe UI", 9F);
            var textWidth = 600 - 2 * 24 - 2 * 14 - 2 - SystemInformation.VerticalScrollBarWidth;
            var textHeight = TextRenderer.MeasureText(text, font, new Size(textWidth, 0), TextFormatFlags.WordBreak).Height;
            return 10 + 20 + textHeight + 10 + 6;
        }

        private static Control SectionTitle(string title, string description)
        {
            var panel = new Panel { Dock = DockStyle.Top, Height = 58 };
            panel.Controls.Add(new Label { Text = description, ForeColor = Muted, Dock = DockStyle.Top, Height = 34, AutoSize = false });
            panel.Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 10F, FontStyle.Bold), Dock = DockStyle.Top, Height = 22 });
            return panel;
        }

        private static Control Divider(DockStyle dock = DockStyle.Top) =>
            new Panel { Dock = dock, Height = 1, BackColor = Border };

        private static Control Spacer(int height) => new Panel { Dock = DockStyle.Top, Height = height };

        private static Button PrimaryButton(string text, Color color)
        {
            var button = new Button
            {
                Text = text, Width = 90, Height = 32, BackColor = color, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold), Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            button.EnabledChanged += (_, _) =>
            {
                button.BackColor = button.Enabled ? color : Color.FromArgb(209, 213, 219);
                button.ForeColor = button.Enabled ? Color.White : Color.FromArgb(107, 114, 128);
            };
            return button;
        }

        private static Button OutlineButton(string text)
        {
            var button = new Button { Text = text, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Color.White, Cursor = Cursors.Hand };
            button.FlatAppearance.BorderColor = Border;
            return button;
        }
    }
}
