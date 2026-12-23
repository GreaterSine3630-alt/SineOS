using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Network;

namespace SineOS
{
    public static class NetLib
    {
        public static bool IsReady { get; private set; }
        public static string StatusMessage { get; private set; } = "Network not initialized";
        public static string LocalIp { get; private set; } = "0.0.0.0";

        public static bool EnsureNetwork()
        {
            if (IsReady) return true;

            try
            {
                var existing = NetworkManager.Primary.IPConfig;
                if (existing != null && existing.Address != null)
                {
                    LocalIp = existing.Address.ToString();
                    IsReady = true;
                    StatusMessage = "Online (" + LocalIp + ")";
                    return true;
                }

                var dhcpClient = new DhcpClient();
                if (dhcpClient.SendDiscoverPacket() != -1)
                {
                    var config = NetworkManager.Primary.IPConfig;
                    if (config != null && config.Address != null)
                    {
                        LocalIp = config.Address.ToString();
                        IsReady = true;
                        StatusMessage = "Online (" + LocalIp + " | GW: " + config.DefaultGateway + ")";
                        return true;
                    }
                }

                StatusMessage = "DHCP timed out (attach -netdev user,id=net0 -device e1000,netdev=net0 in QEMU)";
                return false;
            }
            catch (Exception ex)
            {
                StatusMessage = "Network init failed: " + ex.Message;
                return false;
            }
        }

        public static IPAddress ResolveHost(string hostOrIp)
        {
            if (IPAddress.TryParse(hostOrIp, out IPAddress parsed))
                return parsed;

            IPAddress[] addresses = Dns.GetHostAddresses(hostOrIp);
            if (addresses == null || addresses.Length == 0)
                throw new Exception("DNS lookup failed for '" + hostOrIp + "'");

            for (int i = 0; i < addresses.Length; i++)
            {
                if (addresses[i].AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    return addresses[i];
            }
            return addresses[0];
        }

        public static string HttpGet(string url, out string headers, out string resolvedHost)
        {
            if (!EnsureNetwork())
                throw new Exception(StatusMessage);

            string trimmed = url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? url.Substring(7) : url;
            int slashIdx = trimmed.IndexOf('/');
            string hostPort = slashIdx >= 0 ? trimmed.Substring(0, slashIdx) : trimmed;
            string path = slashIdx >= 0 ? trimmed.Substring(slashIdx) : "/";

            int port = 80;
            string host = hostPort;
            int colonIdx = hostPort.IndexOf(':');
            if (colonIdx >= 0)
            {
                host = hostPort.Substring(0, colonIdx);
                int.TryParse(hostPort.Substring(colonIdx + 1), out port);
            }

            resolvedHost = host;
            IPAddress targetIp = ResolveHost(host);

            using (var client = new TcpClient())
            {
                client.Connect(new IPEndPoint(targetIp, port));

                string req = "GET " + path + " HTTP/1.1\r\nHost: " + host + "\r\nUser-Agent: Mozilla/2.0 (SineOS; SineSurf 1.0)\r\nAccept: text/html,text/plain\r\nConnection: close\r\n\r\n";
                byte[] reqBytes = Encoding.ASCII.GetBytes(req);
                NetworkStream stream = client.GetStream();
                stream.Write(reqBytes, 0, reqBytes.Length);

                var ms = new MemoryStream();
                byte[] buf = new byte[1024];
                int read;
                while ((read = stream.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, read);
                    if (ms.Length > 65536) break;
                }

                string fullResponse = Encoding.UTF8.GetString(ms.ToArray());
                int bodySplit = fullResponse.IndexOf("\r\n\r\n");
                headers = bodySplit >= 0 ? fullResponse.Substring(0, bodySplit) : "";
                string body = bodySplit >= 0 ? fullResponse.Substring(bodySplit + 4) : fullResponse;

                if (headers.IndexOf("Transfer-Encoding: chunked", StringComparison.OrdinalIgnoreCase) >= 0)
                    body = DecodeChunkedBody(body);

                return body;
            }
        }

        private static string DecodeChunkedBody(string raw)
        {
            var sb = new StringBuilder();
            int pos = 0;
            while (pos < raw.Length)
            {
                int lineEnd = raw.IndexOf("\r\n", pos);
                if (lineEnd < 0) break;
                string hex = raw.Substring(pos, lineEnd - pos).Trim();
                int semi = hex.IndexOf(';');
                if (semi >= 0) hex = hex.Substring(0, semi);

                if (!int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out int chunkSize) || chunkSize <= 0)
                    break;

                int dataStart = lineEnd + 2;
                if (dataStart + chunkSize > raw.Length)
                {
                    sb.Append(raw.Substring(dataStart));
                    break;
                }
                sb.Append(raw.Substring(dataStart, chunkSize));
                pos = dataStart + chunkSize + 2;
            }
            return sb.Length > 0 ? sb.ToString() : raw;
        }
    }

    public class WebLink
    {
        public string Label { get; set; }
        public string Url { get; set; }
        public int LineIndex { get; set; }
    }

    public static class WebBrowser
    {
        private static readonly Stack<string> _history = new Stack<string>();
        private static string _currentUrl = "about:home";
        private static string _pageTitle = "SineSurf 1.0 - Home";
        private static List<string> _lines = new List<string>();
        private static List<WebLink> _links = new List<WebLink>();
        private static int _scrollOffset = 0;

        public static void Run(string initialUrl = "about:home")
        {
            Canvas canvas = Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            int sw = (int)canvas.Width;
            int sh = (int)canvas.Height;

            int winW = Math.Min(760, sw - 24);
            int winH = Math.Min(500, sh - 36);
            int winX = (sw - winW) / 2;
            int winY = (sh - winH) / 2;

            var win = new GuiWindow("SineSurf 1.0 - 90s Web Navigator", winX, winY, winW, winH);

            GuiTextBox urlBox = null;
            GuiLabel statusLbl = null;
            GuiProgressBar loadBar = null;

            void Navigate(string rawUrl, bool pushHistory = true)
            {
                string target = string.IsNullOrWhiteSpace(rawUrl) ? "about:home" : rawUrl.Trim();
                if (!target.StartsWith("about:", StringComparison.OrdinalIgnoreCase) &&
                    !target.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                {
                    target = "http://" + target;
                }

                if (pushHistory && !string.Equals(_currentUrl, target, StringComparison.OrdinalIgnoreCase))
                    _history.Push(_currentUrl);

                _currentUrl = target;
                if (urlBox != null) urlBox.Text = _currentUrl;
                _scrollOffset = 0;

                if (statusLbl != null) statusLbl.Text = "Connecting to " + _currentUrl + "...";
                if (loadBar != null) loadBar.Value = 40;

                LoadUrlContent(_currentUrl, (winW - 52) / font.Width);

                win.Title = "SineSurf 1.0 - " + _pageTitle;
                if (statusLbl != null) statusLbl.Text = "Done (" + _lines.Count + " lines, " + _links.Count + " links) | Wheel/Up/Down: Scroll";
                if (loadBar != null) loadBar.Value = 100;
            }

            win.Add(new GuiButton(10, 6, 56, 26, "Back", () =>
            {
                if (_history.Count > 0)
                    Navigate(_history.Pop(), pushHistory: false);
            }));

            win.Add(new GuiButton(72, 6, 56, 26, "Home", () => Navigate("about:home")));
            win.Add(new GuiButton(134, 6, 68, 26, "Reload", () => Navigate(_currentUrl, pushHistory: false)));

            urlBox = win.Add(new GuiTextBox(208, 6, winW - 356, 26, initialUrl, "Enter http://... or about:home"));
            urlBox.OnSubmit = text => Navigate(text);

            win.Add(new GuiButton(winW - 142, 6, 54, 26, "Go", () => Navigate(urlBox.Text)));
            win.Add(new GuiButton(winW - 82, 6, 72, 26, "Close", () => win.CloseRequested = true));

            int viewX = 10;
            int viewY = 40;
            int viewW = winW - 20;
            int viewH = winH - 108;
            int visibleRows = Math.Max(4, (viewH - 16) / (font.Height + 4));

            var viewport = win.Add(new GuiCanvasBox(viewX, viewY, viewW, viewH));
            viewport.BackgroundColor = Color.FromArgb(242, 242, 238);

            viewport.OnMouseInteract = (mx, my, left, right) =>
            {
                if (!MouseHelper.LeftClicked) return;
                int clickedRow = _scrollOffset + ((my - 8) / (font.Height + 4));
                for (int i = 0; i < _links.Count; i++)
                {
                    if (_links[i].LineIndex == clickedRow)
                    {
                        try { Console.Beep(680, 25); } catch { }
                        Navigate(_links[i].Url);
                        break;
                    }
                }
            };

            viewport.OnPaint = (c, bx, by, bw, bh) =>
            {
                int maxScroll = Math.Max(0, _lines.Count - visibleRows);
                if (MouseHelper.ScrollDelta != 0)
                    _scrollOffset = Math.Max(0, Math.Min(maxScroll, _scrollOffset - MouseHelper.ScrollDelta * 2));

                int drawY = by + 8;
                for (int r = 0; r < visibleRows; r++)
                {
                    int lineIdx = _scrollOffset + r;
                    if (lineIdx >= _lines.Count) break;

                    string line = _lines[lineIdx];
                    WebLink linkOnLine = null;
                    for (int k = 0; k < _links.Count; k++)
                    {
                        if (_links[k].LineIndex == lineIdx) { linkOnLine = _links[k]; break; }
                    }

                    if (line == "---")
                    {
                        c.DrawFilledRectangle(Color.DarkGray, bx + 12, drawY + font.Height / 2, bw - 28, 2);
                    }
                    else if (line.StartsWith("# "))
                    {
                        string heading = line.Substring(2);
                        c.DrawString(heading, font, Color.DarkBlue, bx + 12, drawY);
                        c.DrawFilledRectangle(Color.DarkBlue, bx + 12, drawY + font.Height + 1, Math.Min(bw - 28, heading.Length * font.Width), 1);
                    }
                    else if (linkOnLine != null)
                    {
                        int hoverY = by + 8 + r * (font.Height + 4);
                        bool hovered = MouseHelper.IsInside(bx + 8, hoverY, bw - 16, font.Height + 2);
                        Color linkColor = hovered ? Color.Crimson : Color.Blue;
                        c.DrawString(line, font, linkColor, bx + 14, drawY);
                        c.DrawFilledRectangle(linkColor, bx + 14, drawY + font.Height, Math.Min(bw - 32, line.Length * font.Width), 1);
                    }
                    else
                    {
                        c.DrawString(line, font, Color.FromArgb(20, 20, 24), bx + 12, drawY);
                    }

                    drawY += font.Height + 4;
                }

                if (_lines.Count > visibleRows)
                {
                    int barH = Math.Max(18, (bh * visibleRows) / _lines.Count);
                    int barY = by + ((bh - barH) * _scrollOffset) / Math.Max(1, maxScroll);
                    c.DrawFilledRectangle(Color.LightGray, bx + bw - 12, by + 2, 10, bh - 4);
                    c.DrawFilledRectangle(Color.Navy, bx + bw - 11, barY, 8, barH);
                }
            };

            statusLbl = win.Add(new GuiLabel(12, winH - 60, "Ready.", Color.LightGray));
            loadBar = win.Add(new GuiProgressBar(winW - 150, winH - 62, 138, 18, 100, 100));

            // Add PageUp / PageDown scrolling buttons on the bottom status bar
            win.Add(new GuiButton(winW - 235, winH - 64, 38, 22, "Up", () =>
            {
                _scrollOffset = Math.Max(0, _scrollOffset - 6);
            }));
            win.Add(new GuiButton(winW - 193, winH - 64, 38, 22, "Dn", () =>
            {
                int maxScroll = Math.Max(0, _lines.Count - visibleRows);
                _scrollOffset = Math.Min(maxScroll, _scrollOffset + 6);
            }));

            Navigate(initialUrl, pushHistory: false);
            win.ShowModal();
        }

        private static void LoadUrlContent(string url, int wrapCols)
        {
            _lines.Clear();
            _links.Clear();
            string lower = url.ToLower();

            if (lower == "about:home")
            {
                _pageTitle = "SineSurf Portal 1996";
                AddHeading("Welcome to SineSurf 1.0 (SineOS Web Navigator)");
                AddBlank();
                AddWrapped("Click any blue link below, or type an http:// address above and press Enter.", wrapCols);
                AddRule();
                AddHeading("Retro & Live HTTP Directory");
                AddLink("[FrogFind Retro Search (http://frogfind.com)]", "http://frogfind.com");
                AddLink("[68k.news Retro Headlines (http://68k.news)]", "http://68k.news");
                AddLink("[World's First Website (http://cern.ch)]", "http://cern.ch");
                AddLink("[Example Domain (http://example.com)]", "http://example.com");
                AddLink("[Local Host Server (http://10.0.2.2:8000)]", "http://10.0.2");
                AddRule();
                AddHeading("Local SineOS Pages");
                AddLink("[SineOS System Overview]", "about:sineos");
                AddLink("[SineOS Arcade & 3D Games]", "about:games");
                return;
            }

            if (lower == "about:sineos")
            {
                _pageTitle = "About SineOS";
                AddHeading("SineOS v1.0 Architecture");
                AddBlank();
                AddWrapped("* Kernel: COSMOS Gen3 NativeAOT x86_64", wrapCols);
                AddWrapped("* GUI Toolkit: GuiLib (Windows, TextBoxes, CheckBoxes, Paint)", wrapCols);
                AddWrapped("* 3D Engine: Shapes3D (Solid flat-shaded & wireframe scenes)", wrapCols);
                AddWrapped("* 2D Engine: GameEngine (Sprite2D, BMP & pixel-art loader)", wrapCols);
                AddWrapped("* Network: DHCP + IPv4 + DNS + HTTP/1.1 Chunked Decoder", wrapCols);
                AddBlank();
                AddLink("<< Back to SineSurf Home", "about:home");
                return;
            }

            if (lower == "about:games")
            {
                _pageTitle = "SineOS Game Center";
                AddHeading("Installed Arcade & 3D Titles");
                AddBlank();
                AddWrapped("  * 3dracer   : 3D Obstacle Runner (Scene3D)", wrapCols);
                AddWrapped("  * breakout  : Mouse & Keyboard Brick Breaker", wrapCols);
                AddWrapped("  * dodger    : Pixel-Art Space Dodger", wrapCols);
                AddWrapped("  * smb       : Super Mario Bros World 1-1", wrapCols);
                AddWrapped("  * pacman    : Classic Maze Chase", wrapCols);
                AddWrapped("  * snake     : Retro Grid Snake", wrapCols);
                AddBlank();
                AddLink("<< Back to SineSurf Home", "about:home");
                return;
            }

            try
            {
                string rawHtml = NetLib.HttpGet(url, out string headers, out string resolvedHost);
                _pageTitle = resolvedHost;

                if (headers.IndexOf("Location: https://", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _pageTitle = "HTTPS Not Supported";
                    rawHtml = "<html><title>HTTPS Required</title><body>" +
                              "<h1>HTTPS Encryption Required</h1>" +
                              "<p><b>" + resolvedHost + "</b> redirected to an encrypted <b>HTTPS://</b> URL.</p>" +
                              "<p>SineSurf 1.0 supports plain HTTP (port 80) pages. Try these retro HTTP sites:</p>" +
                              "<a href=\"http://frogfind.com\">FrogFind Retro Search (http://frogfind.com)</a>" +
                              "<a href=\"http://68k.news\">68k.news World Headlines (http://68k.news)</a>" +
                              "<a href=\"http://cern.ch\">CERN First Website (http://cern.ch)</a>" +
                              "</body></html>";
                }

                ParseHtmlToLines(rawHtml, url, wrapCols);
            }
            catch (Exception ex)
            {
                _pageTitle = "Connection Failed";
                AddHeading("Unable to load: " + url);
                AddBlank();
                AddWrapped("Error: " + ex.Message, wrapCols);
                AddBlank();
                AddLink("<< Return to SineSurf Home", "about:home");
            }
        }

        private static void ParseHtmlToLines(string html, string baseUrl, int wrapCols)
        {
            // Extract <title> before stripping <head>
            int tStart = html.IndexOf("<title>", StringComparison.OrdinalIgnoreCase);
            int tEnd = html.IndexOf("</title>", StringComparison.OrdinalIgnoreCase);
            if (tStart >= 0 && tEnd > tStart + 7)
                _pageTitle = DecodeEntities(StripAllTags(html.Substring(tStart + 7, tEnd - (tStart + 7)))).Trim();

            // Remove <head>, <script>, <style>, and HTML comments completely
            html = StripTagBlock(html, "head");
            html = StripTagBlock(html, "script");
            html = StripTagBlock(html, "style");
            html = StripComments(html);

            StringBuilder textBuf = new StringBuilder();
            bool inHeading = false;
            int i = 0;

            while (i < html.Length)
            {
                if (html[i] == '<')
                {
                    int close = html.IndexOf('>', i);
                    if (close < 0) break;
                    string tag = html.Substring(i + 1, close - i - 1).Trim();
                    string lowerTag = tag.ToLower();

                    if (lowerTag.StartsWith("h1") || lowerTag.StartsWith("h2") || lowerTag.StartsWith("h3"))
                    {
                        FlushBuffer(textBuf, wrapCols, false);
                        AddBlank();
                        inHeading = true;
                    }
                    else if (lowerTag.StartsWith("/h1") || lowerTag.StartsWith("/h2") || lowerTag.StartsWith("/h3"))
                    {
                        FlushBuffer(textBuf, wrapCols, inHeading);
                        inHeading = false;
                    }
                    else if (lowerTag.StartsWith("hr"))
                    {
                        FlushBuffer(textBuf, wrapCols, inHeading);
                        AddRule();
                    }
                    else if (lowerTag.StartsWith("li"))
                    {
                        FlushBuffer(textBuf, wrapCols, inHeading);
                        textBuf.Append("  * ");
                    }
                    else if (lowerTag.StartsWith("br") || lowerTag.StartsWith("/p") ||
                             lowerTag.StartsWith("/div") || lowerTag.StartsWith("/li") ||
                             lowerTag.StartsWith("/tr"))
                    {
                        FlushBuffer(textBuf, wrapCols, inHeading);
                    }
                    else if (lowerTag.StartsWith("a ") || lowerTag == "a")
                    {
                        int hrefPos = tag.IndexOf("href=", StringComparison.OrdinalIgnoreCase);
                        int endA = html.IndexOf("</a>", close, StringComparison.OrdinalIgnoreCase);
                        if (hrefPos >= 0 && endA > close)
                        {
                            string afterHref = tag.Substring(hrefPos + 5).TrimStart();
                            string rawHref = "";
                            if (afterHref.StartsWith("\""))
                            {
                                int q2 = afterHref.IndexOf('"', 1);
                                rawHref = q2 > 1 ? afterHref.Substring(1, q2 - 1) : afterHref.Trim('"');
                            }
                            else if (afterHref.StartsWith("'"))
                            {
                                int q2 = afterHref.IndexOf('\'', 1);
                                rawHref = q2 > 1 ? afterHref.Substring(1, q2 - 1) : afterHref.Trim('\'');
                            }
                            else
                            {
                                int sp = afterHref.IndexOf(' ');
                                rawHref = sp > 0 ? afterHref.Substring(0, sp) : afterHref;
                            }

                            string innerHtml = html.Substring(close + 1, endA - close - 1);
                            string linkText = DecodeEntities(StripAllTags(innerHtml)).Trim();

                            if (!string.IsNullOrEmpty(linkText) && !string.IsNullOrEmpty(rawHref) && !rawHref.StartsWith("#"))
                            {
                                FlushBuffer(textBuf, wrapCols, inHeading);
                                string resolved = ResolveUrl(baseUrl, rawHref);
                                if (linkText.Length > wrapCols - 4)
                                    linkText = linkText.Substring(0, wrapCols - 7) + "...";
                                AddLink("[" + linkText + "]", resolved);
                            }
                            i = endA + 4;
                            continue;
                        }
                    }

                    i = close + 1;
                }
                else
                {
                    char ch = html[i];
                    if (ch == '\r') { }
                    else if (ch == '\n' || ch == '\t') textBuf.Append(' ');
                    else textBuf.Append(ch);
                    i++;
                }
            }

            FlushBuffer(textBuf, wrapCols, inHeading);
            AddRule();
            AddLink("<< Back to SineSurf Home", "about:home");
        }

        private static void FlushBuffer(StringBuilder buf, int wrapCols, bool asHeading)
        {
            if (buf.Length == 0) return;
            string decoded = DecodeEntities(buf.ToString());
            buf.Clear();

            // Collapse multiple spaces into single spaces
            while (decoded.Contains("  "))
                decoded = decoded.Replace("  ", " ");

            string trimmed = decoded.Trim();
            if (string.IsNullOrEmpty(trimmed)) return;

            if (asHeading)
                AddHeading(trimmed);
            else
                AddWrapped(trimmed, wrapCols);
        }

        private static string DecodeEntities(string s)
        {
            return s.Replace("&amp;", "&")
                    .Replace("&lt;", "<")
                    .Replace("&gt;", ">")
                    .Replace("&quot;", "\"")
                    .Replace("&#39;", "'")
                    .Replace("&apos;", "'")
                    .Replace("&rsquo;", "'")
                    .Replace("&lsquo;", "'")
                    .Replace("&rdquo;", "\"")
                    .Replace("&ldquo;", "\"")
                    .Replace("&mdash;", "--")
                    .Replace("&ndash;", "-")
                    .Replace("&bull;", "*")
                    .Replace("&copy;", "(c)")
                    .Replace("&nbsp;", " ");
        }

        private static string StripAllTags(string input)
        {
            var sb = new StringBuilder(input.Length);
            bool inside = false;
            for (int i = 0; i < input.Length; i++)
            {
                if (input[i] == '<') inside = true;
                else if (input[i] == '>') inside = false;
                else if (!inside) sb.Append(input[i]);
            }
            return sb.ToString();
        }

        private static string StripComments(string html)
        {
            while (true)
            {
                int s = html.IndexOf("<!--");
                if (s < 0) break;
                int e = html.IndexOf("-->", s + 4);
                if (e < 0) { html = html.Substring(0, s); break; }
                html = html.Remove(s, (e + 3) - s);
            }
            return html;
        }

        private static string StripTagBlock(string html, string tagName)
        {
            while (true)
            {
                int s = html.IndexOf("<" + tagName, StringComparison.OrdinalIgnoreCase);
                if (s < 0) break;
                int e = html.IndexOf("</" + tagName + ">", s, StringComparison.OrdinalIgnoreCase);
                if (e < 0) { html = html.Substring(0, s); break; }
                html = html.Remove(s, (e + tagName.Length + 3) - s);
            }
            return html;
        }

        private static string ResolveUrl(string baseUrl, string href)
        {
            if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
                return href;

            if (href.StartsWith("//"))
                return "http:" + href;

            if (href.StartsWith("/"))
            {
                int schemeEnd = baseUrl.IndexOf("://");
                int pathStart = schemeEnd >= 0 ? baseUrl.IndexOf('/', schemeEnd + 3) : -1;
                string origin = pathStart >= 0 ? baseUrl.Substring(0, pathStart) : baseUrl;
                return origin + href;
            }

            int lastSlash = baseUrl.LastIndexOf('/');
            int schemePos = baseUrl.IndexOf("://");
            if (lastSlash > schemePos + 2)
                return baseUrl.Substring(0, lastSlash + 1) + href;

            return baseUrl + "/" + href;
        }

        private static void AddHeading(string text) => _lines.Add("# " + text);
        private static void AddRule() => _lines.Add("---");
        private static void AddBlank() => _lines.Add("");
        private static void AddLink(string label, string url)
        {
            _links.Add(new WebLink { Label = label, Url = url, LineIndex = _lines.Count });
            _lines.Add(label);
        }

        private static void AddWrapped(string text, int maxCols)
        {
            maxCols = Math.Max(20, maxCols);
            while (text.Length > maxCols)
            {
                int split = text.LastIndexOf(' ', maxCols);
                if (split <= 0) split = maxCols;
                _lines.Add(text.Substring(0, split).Trim());
                text = text.Substring(split).TrimStart();
            }
            if (text.Length > 0) _lines.Add(text);
        }
    }
}
