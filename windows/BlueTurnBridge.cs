using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BlueTurnBridge
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private const int DiscoveryPort = 47831;
        private const int DefaultTcpPort = 47832;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        private readonly TextBox txtIp = new TextBox();
        private readonly TextBox txtPin = new TextBox();
        private readonly Button btnSearch = new Button();
        private readonly Button btnConnect = new Button();
        private readonly Label lblStatus = new Label();
        private readonly CheckBox chkMapPages = new CheckBox();
        private readonly TextBox txtLog = new TextBox();

        private readonly object sync = new object();
        private readonly List<int> pressedVks = new List<int>();
        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer();
        private TcpClient client;
        private volatile bool mapPages = false;
        private volatile bool searching = false;
        private int tcpPort = DefaultTcpPort;

        public MainForm()
        {
            Text = "BlueTurn Bridge (iPhone → PC)";
            ClientSize = new Size(600, 560);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Yu Gothic UI", 9F);

            Label lblIntro = new Label();
            lblIntro.Location = new Point(16, 12);
            lblIntro.Size = new Size(568, 56);
            lblIntro.Text = "① iPhone の「BlueTurn Bridge」アプリを開き、表示された PIN を確認\r\n" +
                            "② 下の「iPhoneを探す」を押す（見つからない場合は iPhone の IP を入力）\r\n" +
                            "③ PIN を入力して「接続」を押す";

            Label lblIp = new Label();
            lblIp.Location = new Point(16, 80);
            lblIp.Size = new Size(88, 20);
            lblIp.Text = "iPhone の IP:";

            txtIp.Location = new Point(106, 76);
            txtIp.Size = new Size(150, 24);
            txtIp.Name = "txtIp";
            txtIp.Text = "192.168.1.";

            Label lblPin = new Label();
            lblPin.Location = new Point(268, 80);
            lblPin.Size = new Size(36, 20);
            lblPin.Text = "PIN:";

            txtPin.Location = new Point(306, 76);
            txtPin.Size = new Size(56, 24);
            txtPin.Name = "txtPin";
            txtPin.MaxLength = 8;
            txtPin.TextAlign = HorizontalAlignment.Center;

            btnSearch.Location = new Point(376, 74);
            btnSearch.Size = new Size(100, 28);
            btnSearch.Name = "btnSearch";
            btnSearch.Text = "iPhoneを探す";

            btnConnect.Location = new Point(482, 74);
            btnConnect.Size = new Size(102, 28);
            btnConnect.Name = "btnConnect";
            btnConnect.Text = "接続";

            lblStatus.Location = new Point(16, 114);
            lblStatus.Size = new Size(568, 24);
            lblStatus.Name = "lblStatus";
            lblStatus.Font = new Font(Font, FontStyle.Bold);
            lblStatus.Text = "iPhone アプリを起動して「iPhoneを探す」を押してください。";
            lblStatus.AutoEllipsis = true;

            chkMapPages.Location = new Point(16, 144);
            chkMapPages.Size = new Size(568, 24);
            chkMapPages.Name = "chkMapPages";
            chkMapPages.Text = "矢印キーを PageUp / PageDown に変換して送る（↑・← → PageUp、↓・→ → PageDown）";

            Label lblHint = new Label();
            lblHint.Location = new Point(16, 172);
            lblHint.Size = new Size(568, 34);
            lblHint.ForeColor = SystemColors.GrayText;
            lblHint.Text = "※ 接続後は、このウィンドウを最小化しても、ページめくりしたいアプリを前面にしてペダルを踏めます（入力先は現在アクティブなウィンドウ）。\r\n※ PIN は iPhone アプリを開くたびに変わります。";

            Label lblLog = new Label();
            lblLog.Location = new Point(16, 212);
            lblLog.Size = new Size(60, 18);
            lblLog.Text = "ログ:";

            txtLog.Location = new Point(16, 234);
            txtLog.Size = new Size(568, 310);
            txtLog.Name = "txtLog";
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BackColor = SystemColors.Window;
            txtLog.Font = new Font("Consolas", 9F);

            Controls.Add(lblIntro);
            Controls.Add(lblIp);
            Controls.Add(txtIp);
            Controls.Add(lblPin);
            Controls.Add(txtPin);
            Controls.Add(btnSearch);
            Controls.Add(btnConnect);
            Controls.Add(lblStatus);
            Controls.Add(chkMapPages);
            Controls.Add(lblHint);
            Controls.Add(lblLog);
            Controls.Add(txtLog);

            AcceptButton = btnConnect;
            btnSearch.Click += OnSearchClick;
            btnConnect.Click += OnConnectClick;
            chkMapPages.CheckedChanged += OnMapPagesChanged;
            Shown += OnFormShown;
            FormClosing += OnFormClosing;
        }

        private void OnFormShown(object sender, EventArgs e)
        {
            Log("起動しました。iPhone アプリを起動してから「iPhoneを探す」を押してください。");
            BeginSearch();
        }

        private void OnMapPagesChanged(object sender, EventArgs e)
        {
            mapPages = chkMapPages.Checked;
            Log(mapPages ? "矢印キー → PageUp/PageDown 変換: オン" : "矢印キー → PageUp/PageDown 変換: オフ");
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            TcpClient old;
            lock (sync)
            {
                old = client;
                client = null;
            }
            if (old != null)
            {
                try { old.Close(); } catch { }
            }
            ReleaseAllKeys();
        }

        // ---------------------------------------------------------------
        // UI helpers
        // ---------------------------------------------------------------

        private void Ui(Action action)
        {
            try
            {
                if (IsDisposed) return;
                if (InvokeRequired)
                {
                    if (!IsHandleCreated) return;
                    BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void Log(string message)
        {
            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + Environment.NewLine;
            Ui(delegate
            {
                if (!txtLog.IsDisposed) txtLog.AppendText(line);
            });
        }

        private void SetStatus(string text, bool? ok)
        {
            lblStatus.Text = text;
            if (ok.HasValue)
            {
                lblStatus.ForeColor = ok.Value ? Color.FromArgb(0, 120, 0) : Color.FromArgb(170, 30, 30);
            }
            else
            {
                lblStatus.ForeColor = SystemColors.ControlText;
            }
        }

        // ---------------------------------------------------------------
        // Discovery (UDP broadcast -> iPhone replies with its TCP port)
        // ---------------------------------------------------------------

        private void OnSearchClick(object sender, EventArgs e)
        {
            BeginSearch();
        }

        private void BeginSearch()
        {
            if (searching) return;
            searching = true;
            btnSearch.Enabled = false;
            SetStatus("iPhone を探しています…", null);
            Thread t = new Thread(SearchWorker);
            t.IsBackground = true;
            t.Start();
        }

        private void SearchWorker()
        {
            try
            {
                string foundIp;
                int foundPort;
                string foundName;
                if (Discover(2200, out foundIp, out foundPort, out foundName))
                {
                    Ui(delegate
                    {
                        txtIp.Text = foundIp;
                        tcpPort = foundPort;
                        SetStatus("見つかりました: " + foundName + " (" + foundIp + ")。PIN を入力して「接続」を押してください。", null);
                    });
                    Log("iPhone を発見: " + foundName + " / " + foundIp + ":" + foundPort);
                }
                else
                {
                    Ui(delegate
                    {
                        SetStatus("見つかりませんでした。同じ Wi-Fi にいるか確認し、iPhone アプリ下部の IP を直接入力してください。", false);
                    });
                    Log("検索: 応答なし");
                }
            }
            catch (Exception ex)
            {
                Log("検索エラー: " + ex.Message);
            }
            finally
            {
                Ui(delegate
                {
                    searching = false;
                    btnSearch.Enabled = true;
                });
            }
        }

        private static bool Discover(int timeoutMs, out string ip, out int port, out string name)
        {
            ip = "";
            port = DefaultTcpPort;
            name = "";
            byte[] payload = Encoding.UTF8.GetBytes("BLUETURN_DISCOVER_V1");
            using (UdpClient udp = new UdpClient(AddressFamily.InterNetwork))
            {
                udp.EnableBroadcast = true;

                // Limted broadcast (works on most home networks)
                TrySend(udp, payload, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));

                // Directed broadcast per interface (more reliable with multiple adapters)
                try
                {
                    foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (ni.OperationalStatus != OperationalStatus.Up) continue;
                        if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                        foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                        {
                            if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                            if (ua.IPv4Mask == null) continue;
                            byte[] addr = ua.Address.GetAddressBytes();
                            byte[] mask = ua.IPv4Mask.GetAddressBytes();
                            if (addr.Length != 4 || mask.Length != 4) continue;
                            byte[] bc = new byte[4];
                            for (int i = 0; i < 4; i++)
                            {
                                bc[i] = (byte)(addr[i] | (byte)~mask[i]);
                            }
                            TrySend(udp, payload, new IPEndPoint(new IPAddress(bc), DiscoveryPort));
                        }
                    }
                }
                catch { }

                DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (true)
                {
                    int remaining = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    if (remaining <= 0) break;
                    udp.Client.ReceiveTimeout = Math.Min(remaining, 300);
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    try
                    {
                        byte[] data = udp.Receive(ref remote);
                        string text = Encoding.UTF8.GetString(data).Trim();
                        if (text.StartsWith("BLUETURN_IPHONE_V1", StringComparison.Ordinal))
                        {
                            string[] parts = text.Split(new char[] { ' ' }, 3);
                            int p;
                            if (parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out p))
                            {
                                ip = remote.Address.ToString();
                                port = p;
                                name = parts.Length >= 3 ? parts[2] : "iPhone";
                                return true;
                            }
                        }
                    }
                    catch (SocketException)
                    {
                        // receive timeout: keep waiting until the deadline
                    }
                }
            }
            return false;
        }

        private static void TrySend(UdpClient udp, byte[] payload, IPEndPoint ep)
        {
            try { udp.Send(payload, payload.Length, ep); } catch { }
        }

        // ---------------------------------------------------------------
        // Connection
        // ---------------------------------------------------------------

        private void OnConnectClick(object sender, EventArgs e)
        {
            bool isConnected;
            lock (sync) { isConnected = client != null; }
            if (isConnected)
            {
                Disconnect();
                return;
            }

            string ipText = txtIp.Text.Trim();
            string pin = txtPin.Text.Trim();
            IPAddress address;
            if (!IPAddress.TryParse(ipText, out address))
            {
                SetStatus("iPhone の IP アドレスを入力してください（例: 192.168.1.23）", false);
                return;
            }
            if (pin.Length == 0)
            {
                SetStatus("iPhone アプリに表示された PIN を入力してください。", false);
                return;
            }

            DisconnectSilently();
            btnConnect.Enabled = false;
            SetStatus("接続しています…", null);
            int port = tcpPort;
            Thread t = new Thread(delegate() { ConnectWorker(address, port, pin); });
            t.IsBackground = true;
            t.Start();
        }

        private void ConnectWorker(IPAddress address, int port, string pin)
        {
            TcpClient newClient = new TcpClient();
            NetworkStream ns;
            StreamReader reader;
            try
            {
                IAsyncResult ar = newClient.BeginConnect(address, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(5000))
                {
                    try { newClient.Close(); } catch { }
                    FailConnect("接続がタイムアウトしました。iPhone アプリが開いているか、同じ Wi-Fi か確認してください。");
                    return;
                }
                newClient.EndConnect(ar);
                newClient.NoDelay = true;
                ns = newClient.GetStream();
                ns.ReadTimeout = 6000;
                ns.WriteTimeout = 6000;

                string hello = "{\"type\":\"hello\",\"pin\":\"" + EscapeJson(pin) + "\",\"name\":\"" + EscapeJson(Environment.MachineName) + "\"}\n";
                byte[] helloBytes = Encoding.UTF8.GetBytes(hello);
                ns.Write(helloBytes, 0, helloBytes.Length);

                reader = new StreamReader(ns, new UTF8Encoding(false), false, 4096, true);
                string response = reader.ReadLine();
                if (response == null) throw new IOException("iPhone から応答がありません");

                Dictionary<string, object> reply = ParseJson(response);
                string type = (reply != null && reply.ContainsKey("type")) ? Convert.ToString(reply["type"], CultureInfo.InvariantCulture) : "";
                if (type == "error")
                {
                    try { newClient.Close(); } catch { }
                    string reason = (reply.ContainsKey("reason")) ? Convert.ToString(reply["reason"], CultureInfo.InvariantCulture) : "";
                    FailConnect(reason == "bad_pin" ? "PIN が違います。iPhone アプリの PIN を確認してください。" : "iPhone が接続を拒否しました。");
                    return;
                }
                if (type != "ok")
                {
                    try { newClient.Close(); } catch { }
                    FailConnect("iPhone から想定外の応答がありました。");
                    return;
                }
            }
            catch (Exception ex)
            {
                try { newClient.Close(); } catch { }
                FailConnect("接続エラー: " + ex.Message);
                return;
            }

            lock (sync) { client = newClient; }
            ns.ReadTimeout = Timeout.Infinite;

            Ui(delegate
            {
                btnConnect.Enabled = true;
                btnConnect.Text = "切断";
                SetStatus("接続済み — ページめくりしたいアプリを前面にしてペダルを踏んでください。", true);
            });
            Log("iPhone に接続しました (" + address + ":" + port + ")");

            try
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0) continue;
                    Dictionary<string, object> msg = ParseJson(line);
                    if (msg == null) continue;
                    string msgType = msg.ContainsKey("type") ? Convert.ToString(msg["type"], CultureInfo.InvariantCulture) : "";
                    if (msgType == "key")
                    {
                        int usage = msg.ContainsKey("usage") ? Convert.ToInt32(msg["usage"], CultureInfo.InvariantCulture) : -1;
                        bool down = msg.ContainsKey("down") && Convert.ToBoolean(msg["down"], CultureInfo.InvariantCulture);
                        HandleRemoteKey(usage, down);
                    }
                }
                FinishConnection(newClient, "切断されました（iPhone アプリが閉じられた可能性があります）。");
            }
            catch (Exception ex)
            {
                FinishConnection(newClient, "接続エラー: " + ex.Message);
            }
        }

        private void FinishConnection(TcpClient finishedClient, string message)
        {
            bool wasCurrent;
            lock (sync)
            {
                wasCurrent = object.ReferenceEquals(client, finishedClient);
                if (wasCurrent) client = null;
            }
            try { finishedClient.Close(); } catch { }
            ReleaseAllKeys();
            if (!wasCurrent) return;

            Ui(delegate
            {
                btnConnect.Enabled = true;
                btnConnect.Text = "接続";
                SetStatus(message, false);
            });
            Log(message);
        }

        private void Disconnect()
        {
            TcpClient old;
            lock (sync)
            {
                old = client;
                client = null;
            }
            if (old != null)
            {
                try { old.Close(); } catch { }
            }
            ReleaseAllKeys();
            btnConnect.Enabled = true;
            btnConnect.Text = "接続";
            SetStatus("切断しました。", false);
            Log("切断しました");
        }

        private void DisconnectSilently()
        {
            TcpClient old;
            lock (sync)
            {
                old = client;
                client = null;
            }
            if (old != null)
            {
                try { old.Close(); } catch { }
            }
            ReleaseAllKeys();
        }

        private void FailConnect(string message)
        {
            Ui(delegate
            {
                btnConnect.Enabled = true;
                btnConnect.Text = "接続";
                SetStatus(message, false);
            });
            Log(message);
        }

        // ---------------------------------------------------------------
        // Key events
        // ---------------------------------------------------------------

        private void HandleRemoteKey(int usage, bool down)
        {
            int vk;
            string keyName;
            switch (usage)
            {
                case 0x52: vk = mapPages ? 0x21 : 0x26; keyName = mapPages ? "PageUp (↑から変換)" : "↑"; break;
                case 0x51: vk = mapPages ? 0x22 : 0x28; keyName = mapPages ? "PageDown (↓から変換)" : "↓"; break;
                case 0x50: vk = mapPages ? 0x21 : 0x25; keyName = mapPages ? "PageUp (←から変換)" : "←"; break;
                case 0x4F: vk = mapPages ? 0x22 : 0x27; keyName = mapPages ? "PageDown (→から変換)" : "→"; break;
                case 0x4B: vk = 0x21; keyName = "PageUp"; break;
                case 0x4E: vk = 0x22; keyName = "PageDown"; break;
                default:
                    if (down) Log("未対応のキー (HID 0x" + usage.ToString("X2") + ") を無視しました");
                    return;
            }
            InjectKey(vk, down);
            if (down) Log("キー: " + keyName);
        }

        private void InjectKey(int vk, bool down)
        {
            lock (pressedVks)
            {
                byte scan = (byte)MapVirtualKey((uint)vk, 0);
                if (down)
                {
                    if (!pressedVks.Contains(vk))
                    {
                        pressedVks.Add(vk);
                        keybd_event((byte)vk, scan, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
                    }
                }
                else
                {
                    if (pressedVks.Remove(vk))
                    {
                        keybd_event((byte)vk, scan, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero);
                    }
                }
            }
        }

        private void ReleaseAllKeys()
        {
            lock (pressedVks)
            {
                foreach (int vk in pressedVks)
                {
                    byte scan = (byte)MapVirtualKey((uint)vk, 0);
                    keybd_event((byte)vk, scan, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero);
                }
                pressedVks.Clear();
            }
        }

        // ---------------------------------------------------------------
        // JSON helpers
        // ---------------------------------------------------------------

        private Dictionary<string, object> ParseJson(string json)
        {
            try
            {
                return serializer.Deserialize<Dictionary<string, object>>(json);
            }
            catch
            {
                return null;
            }
        }

        private static string EscapeJson(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
