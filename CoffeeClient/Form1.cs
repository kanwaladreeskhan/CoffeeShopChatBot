using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;

namespace CoffeeClient
{
    public partial class Form1 : Form
    {
        private const int Port = 8888;

        private TcpClient? _client;
        private StreamWriter? _writer;
        private StreamReader? _reader;
        private bool _closing;
        private bool _connected;

        private Panel _headerPanel;
        private Label _lblStatus;
        private FlowLayoutPanel _quickBar;
        private FlowLayoutPanel _chatContainer;
        private Panel _inputPanel;
        private TextBox _txtMessage;
        private Button _btnSend;

        public Form1()
        {
            InitializeComponent();
            BuildModernChatUi();

            Load += Form1_Load;
            FormClosed += Form1_FormClosed;
        }

        private void BuildModernChatUi()
        {
            Controls.Clear();

            Text = "Coffee Shop Ordering Assistant";
            ClientSize = new Size(680, 520);
            MinimumSize = new Size(520, 400);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 10F, FontStyle.Regular);

            // Top Header
            _headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = Color.FromArgb(30, 27, 24),
                Padding = new Padding(18, 0, 18, 0)
            };

            var lblTitle = new Label
            {
                Text = "Coffee Shop Chatbot",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.White
            };

            var lblSubtitle = new Label
            {
                Location = new Point(20, 35),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(203, 213, 225)
            };

            _lblStatus = new Label
            {
                Text = "Connecting...",
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(251, 191, 36)
            };
            _headerPanel.SizeChanged += (s, e) => PositionStatusLabel();

            _headerPanel.Controls.Add(lblTitle);
            _headerPanel.Controls.Add(lblSubtitle);
            _headerPanel.Controls.Add(_lblStatus);

            // Quick Order / Command Bar
            _quickBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(14, 7, 14, 5),
                WrapContents = false,
                AutoScroll = true
            };

            string[] quickCommands = new string[] { "Menu", "Latte", "Mocha", "Espresso", "Cappuccino", "Orders" };
            foreach (string cmd in quickCommands)
            {
                var chip = new Button
                {
                    Text = cmd,
                    AutoSize = true,
                    Height = 28,
                    Margin = new Padding(0, 0, 8, 0),
                    Padding = new Padding(8, 2, 8, 2),
                    BackColor = Color.White,
                    ForeColor = Color.FromArgb(51, 65, 85),
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                chip.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
                chip.FlatAppearance.BorderSize = 1;
                chip.Click += (s, e) => SendMessageText(cmd);
                _quickBar.Controls.Add(chip);
            }

            // Bottom Input Panel
            _inputPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 66,
                BackColor = Color.White,
                Padding = new Padding(16, 13, 16, 13)
            };

            var topBorder = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = Color.FromArgb(226, 232, 240)
            };

            _btnSend = new Button
            {
                Text = "Send",
                Dock = DockStyle.Right,
                Width = 96,
                BackColor = Color.FromArgb(120, 53, 15),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnSend.FlatAppearance.BorderSize = 0;
            _btnSend.Click += (s, e) => SendMessageText(_txtMessage.Text);

            var spacer = new Panel
            {
                Dock = DockStyle.Right,
                Width = 10
            };

            _txtMessage = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Regular),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(15, 23, 42),
                BorderStyle = BorderStyle.FixedSingle
            };

            _inputPanel.Controls.Add(_txtMessage);
            _inputPanel.Controls.Add(spacer);
            _inputPanel.Controls.Add(_btnSend);
            _inputPanel.Controls.Add(topBorder);

            AcceptButton = _btnSend;

            // Main Chat Messages Area
            _chatContainer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(16, 12, 16, 12)
            };
            _chatContainer.SizeChanged += (s, e) => ReflowBubbles();

            // Dock order matters in WinForms: Fill first, then Top/Bottom
            Controls.Add(_chatContainer);
            Controls.Add(_inputPanel);
            Controls.Add(_quickBar);
            Controls.Add(_headerPanel);

            PositionStatusLabel();
        }

        private void PositionStatusLabel()
        {
            if (_lblStatus == null || _headerPanel == null)
            {
                return;
            }

            _lblStatus.Location = new Point(
                Math.Max(180, _headerPanel.ClientSize.Width - _lblStatus.PreferredWidth - 18),
                22
            );
        }

        private void SetConnectionStatus(string statusText, Color color)
        {
            if (IsDisposed || Disposing || _lblStatus == null)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => SetConnectionStatus(statusText, color)));
                return;
            }

            _lblStatus.Text = statusText;
            _lblStatus.ForeColor = color;
            PositionStatusLabel();
        }

        private async void Form1_Load(object? sender, EventArgs e)
        {
            try
            {
                SetConnectionStatus("Connecting...", Color.FromArgb(251, 191, 36));
                AddSystemNote("Connecting to 127.0.0.1:" + Port + "...");

                _client = new TcpClient();
                await _client.ConnectAsync(IPAddress.Loopback, Port);

                NetworkStream stream = _client.GetStream();
                _reader = new StreamReader(stream, Encoding.UTF8);
                _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
                _connected = true;

                SetConnectionStatus("Connected", Color.FromArgb(74, 222, 128));
                AddSystemNote("Connected to Coffee Shop Chatbot!");

                string? reply;
                while (!_closing && (reply = await _reader.ReadLineAsync()) != null)
                {
                    AddBotMessage(reply);
                }

                if (!_closing)
                {
                    _connected = false;
                    SetConnectionStatus("Disconnected", Color.FromArgb(248, 113, 113));
                    AddSystemNote("Server closed the connection.");
                }
            }
            catch (ObjectDisposedException)
            {
                // Expected on close
            }
            catch (Exception ex)
            {
                _connected = false;
                if (!_closing)
                {
                    SetConnectionStatus("Offline", Color.FromArgb(248, 113, 113));
                    AddSystemNote("Connection error: " + ex.Message);
                }
            }
        }

        private void SendMessageText(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return;
            }

            if (!_connected || _writer == null)
            {
                AddSystemNote("Not connected to server yet.");
                return;
            }

            try
            {
                string trimmed = rawText.Trim();
                _writer.WriteLine(trimmed);
                AddClientMessage(trimmed);

                if (_txtMessage.Text.Length > 0)
                {
                    _txtMessage.Clear();
                }
                _txtMessage.Focus();
            }
            catch (Exception ex)
            {
                AddSystemNote("Failed to send: " + ex.Message);
            }
        }

        private void AddClientMessage(string text)
        {
            AddMessageBubble("You", text, isClient: true);
        }

        private void AddBotMessage(string rawReply)
        {
            string cleaned = rawReply.StartsWith("Bot >> ", StringComparison.Ordinal)
                ? rawReply.Substring(7)
                : rawReply;

            AddMessageBubble("Barista Bot", cleaned, isClient: false);
        }

        private void AddSystemNote(string note)
        {
            if (IsDisposed || Disposing || _chatContainer == null)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => AddSystemNote(note)));
                return;
            }

            var lblNote = new Label
            {
                Text = note,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
                ForeColor = Color.FromArgb(100, 116, 139),
                Margin = new Padding(4, 2, 4, 8)
            };

            _chatContainer.Controls.Add(lblNote);
            _chatContainer.ScrollControlIntoView(lblNote);
        }

        private void AddMessageBubble(string senderName, string messageText, bool isClient)
        {
            if (IsDisposed || Disposing || _chatContainer == null)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => AddMessageBubble(senderName, messageText, isClient)));
                return;
            }

            int maxBubbleWidth = Math.Max(220, (int)((_chatContainer.ClientSize.Width - 40) * 0.78));

            var bubble = new Panel
            {
                Tag = isClient ? "client" : "bot",
                BackColor = isClient ? Color.FromArgb(254, 243, 199) : Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(10, 8, 10, 8),
                Margin = new Padding(0, 0, 0, 10)
            };

            var lblSender = new Label
            {
                Name = "lblSender",
                Text = senderName,
                Location = new Point(10, 7),
                AutoSize = true,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = isClient ? Color.FromArgb(146, 64, 14) : Color.FromArgb(37, 99, 235)
            };

            var lblBody = new Label
            {
                Name = "lblBody",
                Text = messageText,
                Location = new Point(10, 24),
                AutoSize = true,
                MaximumSize = new Size(maxBubbleWidth - 22, 0),
                Font = new Font("Segoe UI", 9.8F, FontStyle.Regular),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            bubble.Width = Math.Min(maxBubbleWidth, Math.Max(lblSender.PreferredWidth + 24, lblBody.PreferredWidth + 24));
            bubble.Height = 24 + lblBody.PreferredHeight + 10;

            bubble.Controls.Add(lblSender);
            bubble.Controls.Add(lblBody);

            _chatContainer.Controls.Add(bubble);
            PositionSingleBubble(bubble);
            _chatContainer.ScrollControlIntoView(bubble);
        }

        private void ReflowBubbles()
        {
            if (_chatContainer == null)
            {
                return;
            }

            int maxBubbleWidth = Math.Max(220, (int)((_chatContainer.ClientSize.Width - 40) * 0.78));

            foreach (Control ctrl in _chatContainer.Controls)
            {
                if (ctrl is Panel bubble)
                {
                    Label? lblSender = bubble.Controls["lblSender"] as Label;
                    Label? lblBody = bubble.Controls["lblBody"] as Label;

                    if (lblBody != null)
                    {
                        lblBody.MaximumSize = new Size(maxBubbleWidth - 22, 0);
                        int senderW = lblSender != null ? lblSender.PreferredWidth + 24 : 120;
                        bubble.Width = Math.Min(maxBubbleWidth, Math.Max(senderW, lblBody.PreferredWidth + 24));
                        bubble.Height = 24 + lblBody.PreferredHeight + 10;
                    }

                    PositionSingleBubble(bubble);
                }
            }
        }

        private void PositionSingleBubble(Panel bubble)
        {
            string? role = bubble.Tag as string;
            int rowWidth = Math.Max(240, _chatContainer.ClientSize.Width - 36);

            if (role == "client")
            {
                int leftMargin = Math.Max(8, rowWidth - bubble.Width);
                bubble.Margin = new Padding(leftMargin, 0, 0, 10);
            }
            else
            {
                bubble.Margin = new Padding(0, 0, 8, 10);
            }
        }

        private void Form1_FormClosed(object? sender, FormClosedEventArgs e)
        {
            _closing = true;
            _connected = false;

            if (_writer != null) _writer.Dispose();
            if (_reader != null) _reader.Dispose();
            if (_client != null) _client.Dispose();
        }
    }
}