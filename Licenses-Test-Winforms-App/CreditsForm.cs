using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using LicenPro.SDK;
using LicenPro.SDK.Enums;

namespace Licenses_Test_Winforms_App
{
    /// <summary>
    /// "Credits &amp; usage" window for a Credit-Based or Usage-Based license (2026-11-23). Shows the balance the server
    /// holds, lets the customer use a metered feature (each use is charged once, even when a retry repeats it) and lists
    /// what was used in this session. Metering is online only: the server decides the cost and refuses a use the balance
    /// cannot cover. Same layout as the move window: header, sections, an info box, buttons.
    /// </summary>
    internal sealed class CreditsForm : Form
    {
        private static readonly Color Primary = Color.FromArgb(59, 130, 246);
        private static readonly Color Muted = Color.FromArgb(107, 114, 128);
        private static readonly Color Border = Color.FromArgb(229, 231, 235);
        private static readonly Color Success = Color.FromArgb(22, 163, 74);
        private static readonly Color Danger = Color.FromArgb(220, 38, 38);
        private static readonly Color Warning = Color.FromArgb(180, 83, 9);

        private readonly LicenseClient? _client;
        private readonly bool _metered;
        private readonly Label _balance = new()
        {
            Text = "—", Font = new Font("Segoe UI", 26F, FontStyle.Bold), AutoSize = false, Dock = DockStyle.Top, Height = 52,
            TextAlign = ContentAlignment.MiddleLeft
        };
        private readonly Label _balanceHint = new() { Dock = DockStyle.Top, Height = 22, ForeColor = Muted };
        /// <summary>SDK 1.18: the license's meter plan, its allowance left this period and the next renewal.</summary>
        private readonly Label _plan = new() { Dock = DockStyle.Top, Height = 22, ForeColor = Primary, Visible = false, UseMnemonic = false };
        private readonly TextBox _feature = new() { Text = "pdf-export", Dock = DockStyle.Fill };
        private readonly NumericUpDown _quantity = new() { Minimum = 1, Maximum = 1000, Value = 1, Dock = DockStyle.Fill };
        private readonly Button _btnUse = PrimaryButton("Use", Primary);
        private readonly Button _btnUse5 = OutlineButton("Use 5");
        private readonly Label _status = new() { Dock = DockStyle.Top, AutoSize = false, Height = 40, Padding = new Padding(0, 6, 0, 0) };
        private readonly ListView _history = new()
        {
            Dock = DockStyle.Top, Height = 170, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BorderStyle = BorderStyle.FixedSingle
        };
        private readonly Button _btnRefresh = OutlineButton("Refresh balance");
        private string _unit = "credits";

        /// <param name="client">The validated license client, or null when no license is loaded.</param>
        public CreditsForm(LicenseClient? client)
        {
            _client = client;
            var type = client?.License?.Type;
            _metered = type is LicenseType.MeteredToken or LicenseType.MeteredCount;
            _unit = type == LicenseType.MeteredCount ? "uses" : "credits";

            Text = "Credits & usage";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            Font = new Font("Segoe UI", 9F);
            BackColor = Color.White;

            _history.Columns.Add("Time", 70);
            _history.Columns.Add("Feature", 110);
            _history.Columns.Add("Qty", 45, HorizontalAlignment.Right);
            _history.Columns.Add("Cost", 60, HorizontalAlignment.Right);
            _history.Columns.Add("Left", 75, HorizontalAlignment.Right);
            _history.Columns.Add("Note", 170);

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 8), AutoScroll = true };
            // Docked to the top, so added bottom-up.
            body.Controls.Add(InfoBox());
            body.Controls.Add(Spacer(12));
            body.Controls.Add(_history);
            body.Controls.Add(SectionTitle("Used in this session", "Each line is one charge the server confirmed. A retried use shows \"replayed\" and was not charged again."));
            body.Controls.Add(Spacer(10));
            body.Controls.Add(Divider());
            body.Controls.Add(Spacer(8));
            body.Controls.Add(_status);
            body.Controls.Add(UseRow());
            body.Controls.Add(SectionTitle("Use a feature", type == LicenseType.MeteredCount
                ? "Usage-Based: every use takes the quantity you choose from the balance, whatever the feature."
                : "Credit-Based: the server charges the feature's price times the quantity."));
            body.Controls.Add(Spacer(10));
            body.Controls.Add(Divider());
            body.Controls.Add(Spacer(6));
            body.Controls.Add(_plan);
            body.Controls.Add(_balanceHint);
            body.Controls.Add(_balance);
            body.Controls.Add(new Label { Text = "Balance", Font = new Font("Segoe UI", 9F, FontStyle.Bold), Dock = DockStyle.Top, Height = 20, ForeColor = Muted });

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(20, 12, 20, 12),
                BackColor = Color.FromArgb(249, 250, 251)
            };
            var close = OutlineButton("Close");
            close.Width = 100;
            close.Click += (_, _) => Close();
            _btnRefresh.Width = 140;
            footer.Controls.Add(close);
            footer.Controls.Add(_btnRefresh);

            Controls.Add(body);
            Controls.Add(Divider(DockStyle.Bottom));
            Controls.Add(footer);
            Controls.Add(Divider());
            Controls.Add(Header(type));

            CancelButton = close;
            ClientSize = new Size(600, 800);
            // Fit a small screen (a 768 px VM): the body scrolls instead of the buttons hiding behind the taskbar.
            Load += (_, _) =>
            {
                var area = Screen.FromControl(Owner ?? this).WorkingArea;
                var chrome = Height - ClientSize.Height;
                if (Height > area.Height)
                    ClientSize = new Size(ClientSize.Width, area.Height - chrome);
                // Start at the top of the scrolling body (the first control in tab order sits low in it).
                if (_feature.Enabled)
                    ActiveControl = _feature;
            };
            Shown += async (_, _) =>
            {
                var area = Screen.FromControl(this).WorkingArea;
                if (Bottom > area.Bottom)
                    Top = Math.Max(area.Top, area.Bottom - Height);
                body.AutoScrollPosition = Point.Empty;
                await RefreshBalanceAsync();
            };

            _btnUse.Click += async (_, _) => await UseAsync((int)_quantity.Value);
            _btnUse5.Click += async (_, _) => await UseAsync(5);
            _btnRefresh.Click += async (_, _) => await RefreshBalanceAsync();

            if (!_metered)
            {
                _btnUse.Enabled = _btnUse5.Enabled = _btnRefresh.Enabled = _feature.Enabled = _quantity.Enabled = false;
                SetStatus(client == null
                    ? "Validate a Credit-Based or Usage-Based license first."
                    : "The loaded license is not Credit-Based or Usage-Based: it has no balance.", Muted);
            }
        }

        private async Task RefreshBalanceAsync()
        {
            if (!_metered || _client == null)
                return;
            _btnRefresh.Enabled = false;
            try
            {
                var result = await _client.GetBalanceAsync();
                if (!result.Success)
                {
                    SetStatus($"Could not read the balance: {result.Message}", Danger);
                    return;
                }
                if (!string.IsNullOrWhiteSpace(result.BalanceUnitLabel))
                    _unit = result.BalanceUnitLabel!;
                ShowBalance(result.Balance, result.IsLowBalance, result.LowBalanceThreshold);
                ShowPlan(result.PlanName, result.AllowanceRemaining, result.AllowanceAmount, result.NextRenewalAt);
            }
            catch (Exception ex)
            {
                SetStatus($"Could not reach the server: {ex.Message}", Danger);
            }
            finally
            {
                _btnRefresh.Enabled = true;
            }
        }

        private async Task UseAsync(int quantity)
        {
            if (!_metered || _client == null)
                return;
            var feature = _feature.Text.Trim();
            if (feature.Length == 0)
            {
                SetStatus("Enter the feature to use.", Danger);
                return;
            }

            SetBusy(true);
            // One id per use, kept for every retry: the server charges it once.
            var operationId = MeterManager.CreateOperationId("billcraft");
            try
            {
                var result = await _client.ConsumeMeterWithRetryAsync(feature, operationId, quantity);
                if (result.Success)
                {
                    ShowBalance(result.Balance, false, null);
                    SetStatus($"Done: used {Num(result.CostApplied)} {UnitFor(result.CostApplied)}. {Num(result.Balance)} {UnitFor(result.Balance)} left.", Success);
                    AddHistory(feature, quantity, result.CostApplied, result.Balance, result.IdempotentReplay ? "replayed (not charged again)" : "charged");
                }
                else if (result.IsInsufficientBalance)
                {
                    SetStatus($"Not enough {_unit} left for this. Ask the vendor for more, or wait for the next renewal.", Danger);
                    AddHistory(feature, quantity, 0, null, "refused: balance too low");
                    await RefreshBalanceAsync();
                }
                else if (result.ErrorCode == "DeviceNotActivated")
                {
                    SetStatus("This PC is not activated for this license, so it cannot use credits. Validate the license on this PC first.", Danger);
                    AddHistory(feature, quantity, 0, null, "refused: device not activated");
                }
                else if (result.ErrorCode == "UnverifiedResponse")
                {
                    SetStatus("The licensing server's answer could not be verified, so the feature was not unlocked.", Danger);
                    AddHistory(feature, quantity, 0, null, "refused: answer not verified");
                }
                else
                {
                    SetStatus($"Refused: {result.Message} ({result.ErrorCode})", Danger);
                    AddHistory(feature, quantity, 0, null, "refused: " + (result.ErrorCode ?? "error"));
                }
            }
            catch (Exception ex)
            {
                SetStatus($"Could not reach the server: {ex.Message}. Nothing was charged twice; try again.", Danger);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void ShowBalance(decimal balance, bool low, decimal? threshold)
        {
            _balance.Text = $"{Num(balance)} {UnitFor(balance)}";
            _balance.ForeColor = balance <= 0 ? Danger : low ? Warning : Color.FromArgb(17, 24, 39);
            _balanceHint.Text = balance <= 0
                ? "The balance is used up: uses are refused until it is topped up or renewed."
                : low
                    ? $"Low balance (alert at {Num(threshold ?? 0)} {_unit})."
                    : "The server holds the balance; it is shared by every device on this license.";
            _balanceHint.ForeColor = balance <= 0 ? Danger : low ? Warning : Muted;
        }

        /// <summary>"Plan: Pro monthly  ·  640 of 1,000 left this period  ·  renews 1 Jan 2027" (SDK 1.18).</summary>
        private void ShowPlan(string? planName, decimal? remaining, decimal? allowance, DateTime? nextRenewal)
        {
            if (string.IsNullOrWhiteSpace(planName))
            {
                _plan.Visible = false;
                return;
            }

            var parts = new List<string> { $"Plan: {planName}" };
            if (allowance is > 0)
                parts.Add($"{Num(remaining ?? 0)} of {Num(allowance.Value)} left this period");
            if (nextRenewal is { } renews)
                parts.Add($"renews {renews.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture)}");
            _plan.Text = string.Join("  ·  ", parts);
            _plan.Visible = true;
        }

        private void AddHistory(string feature, int quantity, decimal cost, decimal? left, string note)
        {
            var item = new ListViewItem(DateTime.Now.ToString("HH:mm:ss", CultureInfo.CurrentCulture));
            item.SubItems.Add(feature);
            item.SubItems.Add(quantity.ToString(CultureInfo.CurrentCulture));
            item.SubItems.Add(Num(cost));
            item.SubItems.Add(left.HasValue ? Num(left.Value) : "—");
            item.SubItems.Add(note);
            if (note.StartsWith("refused", StringComparison.Ordinal))
                item.ForeColor = Danger;
            _history.Items.Insert(0, item);
        }

        private void SetBusy(bool busy)
        {
            _btnUse.Enabled = _btnUse5.Enabled = !busy;
            if (busy)
                SetStatus("Asking the server...", Muted);
        }

        private void SetStatus(string text, Color color)
        {
            _status.Text = text;
            _status.ForeColor = color;
        }

        private static string Num(decimal value) => value.ToString("#,0.##", CultureInfo.CurrentCulture);

        /// <summary>"1 use" / "5 uses"; a custom unit label from the server is shown as it is.</summary>
        private string UnitFor(decimal amount) =>
            amount == 1 && _unit.EndsWith('s') && _unit is "uses" or "credits" ? _unit[..^1] : _unit;

        private Control UseRow()
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Top, Height = 60, ColumnCount = 4, RowCount = 2 };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
            row.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            row.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            row.Controls.Add(FieldLabel("Feature"), 0, 0);
            row.Controls.Add(FieldLabel("Quantity"), 1, 0);
            row.Controls.Add(_feature, 0, 1);
            row.Controls.Add(_quantity, 1, 1);
            _btnUse.Dock = DockStyle.Fill;
            _btnUse5.Dock = DockStyle.Fill;
            _btnUse.Margin = new Padding(6, 3, 3, 3);
            row.Controls.Add(_btnUse, 2, 1);
            row.Controls.Add(_btnUse5, 3, 1);
            return row;
        }

        private Control Header(LicenseType? type)
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 72, Padding = new Padding(24, 14, 24, 10) };
            var icon = new Label
            {
                Text = "◔", Font = new Font("Segoe UI Symbol", 16F, FontStyle.Bold), ForeColor = Primary, BackColor = Color.FromArgb(239, 246, 255),
                Size = new Size(44, 44), Location = new Point(24, 14), TextAlign = ContentAlignment.MiddleCenter
            };
            var title = new Label { Text = "Credits & usage", UseMnemonic = false, Font = new Font("Segoe UI", 12F, FontStyle.Bold), AutoSize = true, Location = new Point(80, 14) };
            var subtitle = new Label
            {
                Text = type switch
                {
                    LicenseType.MeteredCount => "Usage-Based license: the balance counts uses",
                    LicenseType.MeteredToken => "Credit-Based license: features cost credits",
                    _ => "For Credit-Based and Usage-Based licenses"
                },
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
                "•  Using a feature needs the internet: the server decides the cost and keeps the balance.\n" +
                "•  A plan can add credits every period; the vendor can also add credits that expire on a date.\n" +
                "•  Credits that expire first are used first.";
            var box = new Panel
            {
                Dock = DockStyle.Top, Height = AiAssistantForm.InfoBoxHeight(text), Padding = new Padding(14, 10, 14, 10),
                BackColor = Color.FromArgb(239, 246, 255), BorderStyle = BorderStyle.FixedSingle
            };
            box.Controls.Add(new Label { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(30, 64, 175), Text = text });
            box.Controls.Add(new Label
            {
                Dock = DockStyle.Top, Height = 20, Text = "How the balance works", Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138)
            });
            return box;
        }

        private static Control SectionTitle(string title, string description)
        {
            var panel = new Panel { Dock = DockStyle.Top, Height = 58 };
            panel.Controls.Add(new Label { Text = description, ForeColor = Muted, Dock = DockStyle.Top, Height = 34, AutoSize = false });
            panel.Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 10F, FontStyle.Bold), Dock = DockStyle.Top, Height = 22 });
            return panel;
        }

        private static Label FieldLabel(string text) =>
            new() { Text = text, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 0) };

        private static Control Divider(DockStyle dock = DockStyle.Top) =>
            new Panel { Dock = dock, Height = 1, BackColor = Border };

        private static Control Spacer(int height) => new Panel { Dock = DockStyle.Top, Height = height };

        private static Button PrimaryButton(string text, Color color)
        {
            var button = new Button
            {
                Text = text, Width = 90, BackColor = color, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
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
