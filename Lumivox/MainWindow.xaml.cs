using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Lumivox;

public record Person(string Name, string Hex, string Status = "");
public record Msg(Person Who, string Time, string Text);

public partial class MainWindow : Window
{
    // ---------- Data ----------
    static readonly Person Me    = new("cryp3d", "#8B5CFF", "Playing Rivals");
    static readonly Person Lyra  = new("Lyra",  "#29D3C5", "Mixing a playlist");
    static readonly Person Juno  = new("Juno",  "#FFB45C", "Building a new loadout");
    static readonly Person Axel  = new("Axel",  "#B084FF", "In Arcade Den");
    static readonly Person Sage  = new("Sage",  "#7FA6FF");
    static readonly Person Echo  = new("Echo",  "#FF7FB0");
    static readonly Person Kiro  = new("Kiro",  "#6FE0A0");
    static readonly Person Ember = new("Ember", "#FF8A5C");

    static readonly Dictionary<string, (string Name, string Desc, Msg[] Msgs)> Channels = new()
    {
        ["plaza"] = ("plaza", "The Collective's living room — drop in, say hi.", new[]
        {
            new Msg(Lyra, "10:42 AM", "Hey everyone, welcome to the Collective! 👋"),
            new Msg(Juno, "10:45 AM", "Anyone up for a round later? I opened a new voice room."),
            new Msg(Me,   "11:02 AM", "Sounds good, I'll be around. 🔥"),
        }),
        ["beacon"] = ("beacon", "Official news and updates from the crew.", new[]
        {
            new Msg(Axel, "9:00 AM", "📣 Friday Night Showdown is on! Check Happenings for details."),
            new Msg(Lyra, "9:20 AM", "New roles are live — grab yours in the Plugboard."),
        }),
        ["clips"] = ("clip-vault", "Best clips, edits and screenshots.", new[]
        {
            new Msg(Juno,  "8:12 PM", "Just dropped my newest edit 🎬 sync is clean this time."),
            new Msg(Ember, "8:15 PM", "That transition at 0:07 is insane."),
        }),
        ["static"] = ("static", "Off-topic noise. Anything goes (be kind).", new[]
        {
            new Msg(Echo, "1:03 PM", "Unpopular opinion: pineapple on pizza is elite."),
            new Msg(Axel, "1:05 PM", "Blocked. Reported. Deleted. 😂"),
        }),
    };

    static readonly string[] Replies =
    {
        "Haha, love that 😄", "Wait, really? Tell me more.", "I'm in. Give me five minutes.",
        "Okay that is actually a great idea ✨", "Let's gooo 🚀", "Noted, I'll bring snacks.", "Can't argue with that.",
    };

    static readonly Color CardRest  = C("#FF1A1C27");
    static readonly Color CardHover = C("#FF242739");

    string _channel = "plaza";
    bool _isChat = true;
    bool _membersOpen = true;
    bool _micOn = true;
    int _toastId;
    readonly Random _rng = new();

    public MainWindow()
    {
        InitializeComponent();
        BuildMembers();
        LoadChannel("plaza");
    }

    // ---------- Helpers ----------
    static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    static Brush R(string key) => (Brush)Application.Current.FindResource(key);
    static Style S(string key) => (Style)Application.Current.FindResource(key);

    static Color Shade(Color c, double f)
    {
        byte M(byte v) => (byte)Math.Clamp(f < 0 ? v * (1 + f) : v + (255 - v) * f, 0, 255);
        return Color.FromRgb(M(c.R), M(c.G), M(c.B));
    }

    static LinearGradientBrush Grad(string a, string b, double angle = 35) => new(C(a), C(b), angle);

    static TextBlock T(string text, double size = 13, string brush = "TextBrush", bool bold = false) => new()
    {
        Text = text, FontSize = size, Foreground = R(brush),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap,
    };

    static void FadeIn(UIElement el, double delayMs = 0, double dx = 0, double dy = 14)
    {
        double target = el.Opacity;
        var tt = new TranslateTransform(dx, dy);
        el.RenderTransform = tt;
        var dur = TimeSpan.FromMilliseconds(420);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var begin = TimeSpan.FromMilliseconds(delayMs);
        el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, target, dur) { BeginTime = begin, EasingFunction = ease });
        tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(dx, 0, dur) { BeginTime = begin, EasingFunction = ease });
        tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, 0, dur) { BeginTime = begin, EasingFunction = ease });
    }

    static void Stagger(Panel p, double step = 45)
    {
        int i = 0;
        foreach (UIElement c in p.Children) FadeIn(c, Math.Min(i++, 14) * step);
    }

    static void Hover(Border b, Color rest, Color hover)
    {
        var brush = new SolidColorBrush(rest);
        b.Background = brush;
        b.MouseEnter += (_, _) => brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(hover, TimeSpan.FromMilliseconds(140)));
        b.MouseLeave += (_, _) => brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(rest, TimeSpan.FromMilliseconds(240)));
    }

    static FrameworkElement Avatar(Person p, double size, bool? online = null)
    {
        var tone = C(p.Hex);
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(size / 2),
            Background = new LinearGradientBrush(Shade(tone, .2), Shade(tone, -.3), 45),
            Child = new TextBlock
            {
                Text = p.Name[..1].ToUpperInvariant(), FontWeight = FontWeights.Bold, FontSize = size * .42,
                Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        });
        if (online is bool on)
        {
            var d = size * .34;
            g.Children.Add(new Ellipse
            {
                Width = d, Height = d, Fill = R(on ? "SuccessBrush" : "MutedBrush"), Stroke = R("PanelBrush"), StrokeThickness = 2.5,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -2, -2),
            });
        }
        return g;
    }

    static Border Card(UIElement content, double pad = 14)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(14), Padding = new Thickness(pad), Margin = new Thickness(0, 0, 0, 10),
            BorderBrush = R("HairlineBrush"), BorderThickness = new Thickness(1), Child = content,
        };
        Hover(b, CardRest, CardHover);
        return b;
    }

    // ---------- Window lifecycle ----------
    void Window_Loaded(object sender, RoutedEventArgs e)
    {
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(380)));
        FadeIn(RailBar, 0, -30, 0);
        FadeIn(SidePanel, 90, -30, 0);
        FadeIn(ContentGrid, 180, 0, 18);
        FadeIn(MembersPane, 270, 30, 0);
    }

    // ---------- Navigation ----------
    void Rail_Click(object sender, RoutedEventArgs e)
    {
        switch (((FrameworkElement)sender).Name)
        {
            case "RailHome":     WorkspaceTitle.Text = "Direct messages"; NavCircle.IsChecked = true; ShowFriends(); break;
            case "RailStarlit":  WorkspaceTitle.Text = "Starlit Collective"; ChPlaza.IsChecked = true; LoadChannel("plaza"); break;
            case "RailArcade":   WorkspaceTitle.Text = "Arcade Den"; ChClips.IsChecked = true; LoadChannel("clips"); break;
            case "RailAdd":      ShowCreate(); break;
            case "RailExplore":  ShowExplore(); break;
            case "RailSettings": ShowSettings(); break;
        }
        FadeIn(WorkspaceTitle, 0, 0, 6);
    }

    void Nav_Click(object sender, RoutedEventArgs e)
    {
        switch (((FrameworkElement)sender).Name)
        {
            case "NavCircle":    ShowFriends(); break;
            case "NavKnocks":    ShowRequests(); break;
            case "NavFind":      ShowExplore(); break;
            case "ChPlaza":      LoadChannel("plaza"); break;
            case "ChBeacon":     LoadChannel("beacon"); break;
            case "ChClips":      LoadChannel("clips"); break;
            case "ChStatic":     LoadChannel("static"); break;
            case "VcStarlit":    ShowVoice("Starlit Lounge"); break;
            case "VcArcade":     ShowVoice("Arcade Den"); break;
            case "NavPlugboard": ShowPlugboard(); break;
            case "NavHappenings": ShowHappenings(); break;
        }
    }

    void OpenSettings_Click(object s, RoutedEventArgs e) { RailSettings.IsChecked = true; ShowSettings(); }
    void Call_Click(object s, RoutedEventArgs e) { VcStarlit.IsChecked = true; ShowVoice("Starlit Lounge"); }
    void Bell_Click(object s, RoutedEventArgs e) => ShowToast("🔔 You're all caught up.");
    void Pin_Click(object s, RoutedEventArgs e) => ShowToast("📌 No pinned messages yet.");
    void Attach_Click(object s, RoutedEventArgs e) => ShowToast("＋ File picker arrives with the backend phase.");
    void Emoji_Click(object s, RoutedEventArgs e) => ShowToast("☺ Emoji picker coming soon.");
    void Search_KeyDown(object s, KeyEventArgs e) { if (e.Key == Key.Enter) ShowToast("⌕ Search coming soon."); }

    void Mic_Click(object s, RoutedEventArgs e)
    {
        _micOn = !_micOn;
        MicButton.Content = _micOn ? "🎙" : "🔇";
        MicButton.Foreground = R(_micOn ? "MutedBrush" : "DangerBrush");
        ShowToast(_micOn ? "🎙 Microphone on" : "🔇 Microphone muted");
    }

    void ToggleMembers_Click(object s, RoutedEventArgs e)
    {
        _membersOpen = !_membersOpen;
        MembersPane.BeginAnimation(WidthProperty, new DoubleAnimation(_membersOpen ? 260 : 0, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        });
    }

    // ---------- View engine ----------
    void ShowView(string icon, string title, string desc, bool chat, Action<StackPanel>? build = null)
    {
        _isChat = chat;
        HideTyping();
        HeaderIcon.Text = icon;
        HeaderTitle.Text = title;
        HeaderDesc.Text = desc;
        FadeIn(HeaderInfo, 0, 12, 0);
        MessagesPanel.Children.Clear();
        build?.Invoke(MessagesPanel);
        Stagger(MessagesPanel);
        MessagesScroll.ScrollToTop();
        ComposerBar.Visibility = chat ? Visibility.Visible : Visibility.Collapsed;
        if (chat) FadeIn(ComposerBar, 140, 0, 16);
    }

    void ScrollEnd() => Dispatcher.BeginInvoke(new Action(MessagesScroll.ScrollToEnd), DispatcherPriority.Background);

    // ---------- Chat ----------
    void LoadChannel(string key)
    {
        _channel = key;
        var ch = Channels[key];
        MessageInput.Tag = $"Message #{ch.Name}";
        ShowView("#", ch.Name, ch.Desc, true, root =>
        {
            root.Children.Add(WelcomeBanner(ch.Name));
            root.Children.Add(DateDivider("TODAY"));
            foreach (var m in ch.Msgs) root.Children.Add(MessageRow(m.Who, m.Time, m.Text));
        });
        ScrollEnd();
    }

    Border WelcomeBanner(string name)
    {
        var sp = new StackPanel();
        sp.Children.Add(T($"Welcome to #{name}", 24, "TextBrush", true));
        var sub = T("This is where the story starts. Say hello and introduce yourself.", 13, "SoftTextBrush");
        sub.Margin = new Thickness(0, 6, 0, 0);
        sp.Children.Add(sub);
        return new Border
        {
            CornerRadius = new CornerRadius(18), Padding = new Thickness(24), Margin = new Thickness(0, 0, 0, 20),
            BorderBrush = R("HairlineBrush"), BorderThickness = new Thickness(1),
            Background = new LinearGradientBrush(Color.FromArgb(70, 139, 92, 255), Color.FromArgb(40, 41, 211, 197), 20),
            Child = sp,
        };
    }

    static Grid DateDivider(string text)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        var l1 = new Border { Height = 1, Background = R("HairlineBrush"), VerticalAlignment = VerticalAlignment.Center };
        var lbl = T(text, 10, "MutedBrush", true); lbl.Margin = new Thickness(12, 0, 12, 0);
        var l2 = new Border { Height = 1, Background = R("HairlineBrush"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(lbl, 1); Grid.SetColumn(l2, 2);
        g.Children.Add(l1); g.Children.Add(lbl); g.Children.Add(l2);
        return g;
    }

    Border MessageRow(Person p, string time, string text)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        var av = Avatar(p, 38); av.VerticalAlignment = VerticalAlignment.Top;
        var head = new TextBlock();
        head.Inlines.Add(new Run(p.Name) { Foreground = new SolidColorBrush(Shade(C(p.Hex), .25)), FontWeight = FontWeights.Bold });
        head.Inlines.Add(new Run("   " + time) { Foreground = R("MutedBrush"), FontSize = 10.5 });
        var body = T(text, 14, "SoftTextBrush"); body.Margin = new Thickness(0, 4, 0, 0);
        var col = new StackPanel(); col.Children.Add(head); col.Children.Add(body);
        Grid.SetColumn(col, 1);
        g.Children.Add(av); g.Children.Add(col);

        var row = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 2, 0, 2), Child = g };
        Hover(row, Color.FromArgb(0, 255, 255, 255), Color.FromArgb(14, 255, 255, 255));
        return row;
    }

    void AddMessage(Person who, string text)
    {
        var row = MessageRow(who, DateTime.Now.ToString("h:mm tt"), text);
        MessagesPanel.Children.Add(row);
        FadeIn(row, 0, who == Me ? 26 : -26, 0);
        ScrollEnd();
    }

    void Send_Click(object s, RoutedEventArgs e) => SendMessage();
    void MessageInput_KeyDown(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { SendMessage(); e.Handled = true; } }

    void SendMessage()
    {
        var text = MessageInput.Text.Trim();
        if (text.Length == 0 || !_isChat) return;
        AddMessage(Me, text);
        MessageInput.Clear();
        _ = SimulateReplyAsync();
    }

    async Task SimulateReplyAsync()
    {
        var ch = _channel;
        var who = new[] { Lyra, Juno, Axel }[_rng.Next(3)];
        await Task.Delay(600);
        if (ch != _channel || !_isChat) return;
        ShowTyping(who.Name);
        await Task.Delay(1400 + _rng.Next(900));
        HideTyping();
        if (ch != _channel || !_isChat) return;
        AddMessage(who, Replies[_rng.Next(Replies.Length)]);
    }

    void ShowTyping(string name)
    {
        TypingText.Text = $"{name} is typing…";
        TypingBar.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
    }

    void HideTyping() => TypingBar.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)));

    // ---------- Toast ----------
    async void ShowToast(string text)
    {
        var id = ++_toastId;
        ToastText.Text = text;
        ToastBar.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)));
        ToastTx.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(380))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 },
        });
        await Task.Delay(2400);
        if (id != _toastId) return;
        ToastBar.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)));
        ToastTx.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(24, TimeSpan.FromMilliseconds(260)));
    }

    // ---------- Members ----------
    void BuildMembers()
    {
        var p = MembersPanel;
        p.Children.Clear();
        var h = T("MEMBERS — 8", 10.5, "MutedBrush", true); h.Margin = new Thickness(4, 0, 0, 10);
        p.Children.Add(h);
        var on = T("ONLINE — 4", 10.5, "MutedBrush", true); on.Margin = new Thickness(4, 8, 0, 6);
        p.Children.Add(on);
        foreach (var m in new[] { Me, Lyra, Juno, Axel }) p.Children.Add(MemberRow(m, true));
        var off = T("OFFLINE — 4", 10.5, "MutedBrush", true); off.Margin = new Thickness(4, 18, 0, 6);
        p.Children.Add(off);
        foreach (var m in new[] { Sage, Echo, Kiro, Ember }) p.Children.Add(MemberRow(m, false));
        Stagger(p, 35);
    }

    Border MemberRow(Person m, bool online)
    {
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0) };
        info.Children.Add(T(m.Name, 13, online ? "TextBrush" : "MutedBrush", online));
        if (online && m.Status.Length > 0) info.Children.Add(T(m.Status, 10.5, "MutedBrush"));
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Avatar(m, 32, online));
        row.Children.Add(info);
        var b = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(6, 5, 6, 5), Child = row, Opacity = online ? 1 : 0.6, Cursor = Cursors.Hand };
        Hover(b, Color.FromArgb(0, 255, 255, 255), Color.FromArgb(16, 255, 255, 255));
        b.MouseLeftButtonUp += (_, _) => ShowToast($"{m.Name} — profile cards are next on the list.");
        return b;
    }
}
