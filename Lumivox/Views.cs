using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Lumivox;

public partial class MainWindow
{
    // ---------- Small builders ----------
    static StackPanel Heading(string title, string sub)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        sp.Children.Add(T(title, 28, "TextBrush", true));
        var s = T(sub, 13.5, "MutedBrush"); s.Margin = new Thickness(0, 4, 0, 0);
        sp.Children.Add(s);
        return sp;
    }

    static TextBlock Section(string text)
    {
        var t = T(text, 10.5, "MutedBrush", true);
        t.Margin = new Thickness(4, 12, 0, 8);
        return t;
    }

    static Button Btn(string text, string style = "Ghost", double padX = 14)
    {
        var b = new Button { Content = text, Padding = new Thickness(padX, 8, padX, 8), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        if (style != "") b.Style = S(style);
        return b;
    }

    static Grid Row3(FrameworkElement left, FrameworkElement mid, FrameworkElement right)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        left.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(mid, 1); Grid.SetColumn(right, 2);
        g.Children.Add(left); g.Children.Add(mid); g.Children.Add(right);
        return g;
    }

    static StackPanel Info(string title, string sub)
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) };
        sp.Children.Add(T(title, 14, "TextBrush", true));
        var s = T(sub, 12, "MutedBrush"); s.Margin = new Thickness(0, 2, 0, 0);
        sp.Children.Add(s);
        return sp;
    }

    static Border IconBadge(string glyph, string a, string b, double size = 46) => new()
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(14), Background = Grad(a, b),
        Child = new TextBlock { Text = glyph, FontSize = size * .45, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };

    Border Tile(string glyph, string title, string sub, double width, Brush? banner, FrameworkElement? footer, Action onClick)
    {
        var sp = new StackPanel();
        if (banner != null)
        {
            var g = T(glyph, 30); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(new Border { Height = 70, CornerRadius = new CornerRadius(12), Background = banner, Margin = new Thickness(0, 0, 0, 12), Child = g });
        }
        else
        {
            var g = T(glyph, 22, "Accent2Brush"); g.Margin = new Thickness(0, 0, 0, 8);
            sp.Children.Add(g);
        }
        sp.Children.Add(T(title, 14, "TextBrush", true));
        var s = T(sub, 12, "MutedBrush"); s.Margin = new Thickness(0, 3, 0, 0);
        sp.Children.Add(s);
        if (footer != null) { footer.Margin = new Thickness(0, 12, 0, 0); sp.Children.Add(footer); }

        var b = Card(sp);
        b.Width = width; b.Margin = new Thickness(0, 0, 12, 12); b.Cursor = System.Windows.Input.Cursors.Hand;
        var lift = new TranslateTransform();
        b.RenderTransform = lift;
        b.MouseEnter += (_, _) => lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-4, TimeSpan.FromMilliseconds(160)));
        b.MouseLeave += (_, _) => lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)));
        b.MouseLeftButtonUp += (_, _) => onClick();
        return b;
    }

    // ---------- Circle (friends) ----------
    void ShowFriends() => ShowView("◉", "Circle", "Everyone you hang out with.", false, root =>
    {
        root.Children.Add(Heading("Your Circle", "See who's around and jump into a chat."));
        root.Children.Add(Section("ONLINE — 3"));
        foreach (var p in new[] { Lyra, Juno, Axel }) root.Children.Add(PersonCard(p, true));
        root.Children.Add(Section("OFFLINE — 4"));
        foreach (var p in new[] { Sage, Echo, Kiro, Ember }) root.Children.Add(PersonCard(p, false));
    });

    Border PersonCard(Person p, bool online)
    {
        var chat = Btn("💬", "Ghost", 12); chat.ToolTip = "Message";
        chat.Click += (_, _) => ShowToast($"💬 Opening a chat with {p.Name}…");
        var more = Btn("⋯", "Ghost", 12); more.ToolTip = "More";
        more.Click += (_, _) => ShowToast($"{p.Name}: mute, block and nickname options live here.");
        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        btns.Children.Add(chat); btns.Children.Add(more);
        return Card(Row3(Avatar(p, 44, online), Info(p.Name, online ? (p.Status.Length > 0 ? p.Status : "Online") : "Offline"), btns));
    }

    // ---------- Knocks (message requests) ----------
    void ShowRequests() => ShowView("✉", "Knocks", "People who want to say hi.", false, root =>
    {
        root.Children.Add(Heading("Knocks", "Accept to start chatting, or ignore quietly."));
        var items = new (Person P, string Note)[]
        {
            (Echo, "Wants to join your next game night"), (Kiro, "Saw your clip in clip-vault"), (Ember, "Mutual friend: Lyra"),
        };
        int left = items.Length;
        foreach (var (p, note) in items)
        {
            Border? card = null;
            var ok = Btn("Accept", "Primary", 16);
            var no = Btn("Ignore", "Ghost", 14);
            void Dismiss(string msg)
            {
                var c = card!;
                var dur = TimeSpan.FromMilliseconds(280);
                var fade = new DoubleAnimation(0, dur);
                fade.Completed += (_, _) =>
                {
                    root.Children.Remove(c);
                    if (--left == 0)
                    {
                        var empty = T("✨ You're all caught up.", 16, "MutedBrush");
                        empty.Margin = new Thickness(0, 30, 0, 0);
                        root.Children.Add(empty);
                        FadeIn(empty);
                    }
                };
                if (c.RenderTransform is TranslateTransform tt)
                    tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(90, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
                c.BeginAnimation(OpacityProperty, fade);
                ShowToast(msg);
            }
            ok.Click += (_, _) => Dismiss($"✓ {p.Name} added to your Circle");
            no.Click += (_, _) => Dismiss($"{p.Name}'s knock was ignored");
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            btns.Children.Add(ok); btns.Children.Add(no);
            card = Card(Row3(Avatar(p, 44), Info(p.Name, note), btns));
            root.Children.Add(card);
        }
    });

    // ---------- Voice ----------
    void ShowVoice(string name) => ShowView("◖", name, "Voice lounge", false, root =>
    {
        root.Children.Add(Heading(name, "3 people connected • crystal clear audio"));
        var wrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
        wrap.Children.Add(VoiceTile(Lyra, true, false));
        wrap.Children.Add(VoiceTile(Juno, false, true));
        wrap.Children.Add(VoiceTile(Me, false, false));
        root.Children.Add(wrap);

        var bar = new WrapPanel();
        var mic = Chip("🎙  Mic on");
        bool micOn = true;
        mic.Click += (_, _) =>
        {
            micOn = !micOn;
            mic.Content = micOn ? "🎙  Mic on" : "🔇  Muted";
            mic.Background = R(micOn ? "SurfaceBrush" : "DangerBrush");
        };
        var deaf = Chip("🎧  Listening");
        bool hear = true;
        deaf.Click += (_, _) =>
        {
            hear = !hear;
            deaf.Content = hear ? "🎧  Listening" : "🙉  Deafened";
            deaf.Background = R(hear ? "SurfaceBrush" : "DangerBrush");
        };
        var share = Chip("🖥  Share screen"); share.Click += (_, _) => ShowToast("🖥 Screen share will use the voice/video transport phase.");
        var leave = Chip("⏏  Leave"); leave.Background = R("DangerBrush");
        leave.Click += (_, _) => { ChPlaza.IsChecked = true; LoadChannel("plaza"); ShowToast("You left the lounge."); };
        bar.Children.Add(mic); bar.Children.Add(deaf); bar.Children.Add(share); bar.Children.Add(leave);
        root.Children.Add(bar);
    });

    static Button Chip(string text) => new()
    {
        Content = text, Padding = new Thickness(18, 11, 18, 11), Margin = new Thickness(0, 0, 10, 10), Background = R("SurfaceBrush"),
    };

    Border VoiceTile(Person p, bool speaking, bool muted)
    {
        var tone = C(p.Hex);
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var av = Avatar(p, 62); av.HorizontalAlignment = HorizontalAlignment.Center;
        sp.Children.Add(av);
        var n = T(p.Name + (muted ? "  🔇" : ""), 13, "TextBrush", true); n.Margin = new Thickness(0, 10, 0, 6); n.HorizontalAlignment = HorizontalAlignment.Center;
        sp.Children.Add(n);
        sp.Children.Add(speaking ? Equalizer() : new Border { Height = 18 });

        var ring = new SolidColorBrush(C("#29D3C5"));
        var tile = new Border
        {
            Width = 210, Height = 160, Margin = new Thickness(0, 0, 12, 12), CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2),
            Background = new LinearGradientBrush(Color.FromArgb(80, tone.R, tone.G, tone.B), Color.FromArgb(18, tone.R, tone.G, tone.B), 60),
            BorderBrush = speaking ? ring : Brushes.Transparent, Child = sp,
        };
        if (speaking)
            ring.BeginAnimation(Brush.OpacityProperty, new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(700)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        return tile;
    }

    StackPanel Equalizer()
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Height = 18, HorizontalAlignment = HorizontalAlignment.Center };
        for (int i = 0; i < 5; i++)
        {
            var st = new ScaleTransform(1, 0.25);
            sp.Children.Add(new Rectangle
            {
                Width = 3, Height = 18, RadiusX = 1.5, RadiusY = 1.5, Margin = new Thickness(1.5, 0, 1.5, 0), Fill = R("Accent2Brush"),
                RenderTransformOrigin = new Point(0.5, 1), RenderTransform = st,
            });
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(260 + _rng.Next(280)))
            {
                AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase(),
            });
        }
        return sp;
    }

    // ---------- Plugboard (apps & integrations) ----------
    void ShowPlugboard() => ShowView("▦", "Plugboard", "Bots, commands and integrations.", false, root =>
    {
        root.Children.Add(Heading("Plugboard", "Switch tools on and off for the whole Collective."));
        var apps = new (string Glyph, string Name, string Desc, string A, string B, bool On)[]
        {
            ("📣", "Beacon Bot",  "Scheduled announcements and reminders.", "#8B5CFF", "#4F7CFF", true),
            ("🎵", "Soundwave",   "Queue music inside voice lounges.",       "#29D3C5", "#1B8E9A", true),
            ("🛡", "Guardian",    "Auto-moderation and spam shield.",        "#FF5C7A", "#C2375A", true),
            ("📊", "Pixel Poll",  "Quick polls and community votes.",        "#FFB45C", "#E5654A", false),
            ("🔗", "Relay",       "Webhooks to connect outside services.",   "#6FE0A0", "#2FA56C", false),
        };
        foreach (var a in apps)
        {
            var sw = new CheckBox { Style = S("Switch"), IsChecked = a.On, VerticalAlignment = VerticalAlignment.Center };
            sw.Checked += (_, _) => ShowToast($"{a.Name} enabled");
            sw.Unchecked += (_, _) => ShowToast($"{a.Name} disabled");
            root.Children.Add(Card(Row3(IconBadge(a.Glyph, a.A, a.B), Info(a.Name, a.Desc), sw)));
        }
    });

    // ---------- Happenings (events) ----------
    void ShowHappenings() => ShowView("◈", "Happenings", "Events across the Collective.", false, root =>
    {
        root.Children.Add(Heading("Happenings", "Plan it, join it, remember it."));
        var evs = new (string Mon, string Day, string Title, string Desc)[]
        {
            ("DEC", "12", "Friday Night Showdown", "Bracket-style duels • 8:00 PM • Arcade Den"),
            ("DEC", "15", "Clip Critique Hour",    "Bring an edit, get kind feedback • 6:30 PM • clip-vault"),
            ("DEC", "20", "Starlit Listening Party", "Everyone adds one track • 9:00 PM • Starlit Lounge"),
        };
        foreach (var ev in evs)
        {
            var badge = new Border
            {
                Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Background = Grad("#8B5CFF", "#4F7CFF"),
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { Centered(T(ev.Mon, 10, "TextBrush", true)), Centered(T(ev.Day, 20, "TextBrush", true)) },
                },
            };
            var btn = Btn("☆  Interested", "", 14);
            bool on = false;
            btn.Click += (_, _) =>
            {
                on = !on;
                btn.Content = on ? "★  Interested" : "☆  Interested";
                btn.Background = on ? R("AccentBrush") : R("SurfaceBrush");
                ShowToast(on ? $"We'll remind you about {ev.Title}" : "Reminder removed");
            };
            root.Children.Add(Card(Row3(badge, Info(ev.Title, ev.Desc), btn)));
        }
    });

    static TextBlock Centered(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; return t; }

    // ---------- Explore ----------
    void ShowExplore() => ShowView("⌕", "Explore", "Find new communities.", false, root =>
    {
        root.Children.Add(Heading("Explore", "Communities that match your wavelength."));
        var wrap = new WrapPanel();
        var list = new (string Glyph, string Name, string Desc, string A, string B)[]
        {
            ("🍎", "Pixel Orchard",     "Cozy pixel-art makers • 2.4k online", "#6FE0A0", "#2FA56C"),
            ("📻", "Night Owls Radio",  "Late-night talk and lo-fi • 1.1k online", "#8B5CFF", "#4F7CFF"),
            ("🌆", "Synthwave Café",    "Retro beats and neon vibes • 860 online", "#FF7FB0", "#C2375A"),
            ("⚡", "Speedrun Harbor",   "Routes, splits and world records • 3.2k online", "#FFB45C", "#E5654A"),
            ("📚", "Study Lagoon",      "Focus rooms and quiet company • 5.0k online", "#29D3C5", "#1B8E9A"),
            ("🎮", "Retro Relay",       "Classic games, modern friends • 970 online", "#B084FF", "#6B45D6"),
        };
        foreach (var c in list)
        {
            var join = new Button { Content = "Join", Style = S("Primary"), Padding = new Thickness(0, 8, 0, 8) };
            join.Click += (_, _) => { join.Content = "✓ Joined"; join.Background = R("SurfaceBrush"); ShowToast($"Welcome to {c.Name}!"); };
            wrap.Children.Add(Tile(c.Glyph, c.Name, c.Desc, 250, Grad(c.A, c.B), join, () => { }));
        }
        root.Children.Add(wrap);
    });

    // ---------- Settings ----------
    void ShowSettings() => ShowView("⚙", "Settings", "Make Lumivox feel like yours.", false, root =>
    {
        root.Children.Add(Heading("Settings", "Everything about you, in one place."));
        var wrap = new WrapPanel();
        var list = new (string Glyph, string Name, string Desc)[]
        {
            ("👤", "My account", "Name, email and sign-in"), ("🎨", "Appearance", "Themes and density"),
            ("🔒", "Privacy & safety", "Who can reach you"), ("🧩", "Connected apps", "Authorized integrations"),
            ("🎙", "Voice & video", "Devices and quality"), ("🔔", "Notifications", "Pings and sounds"),
            ("⌨", "Keybinds", "Shortcuts your way"), ("🌐", "Language", "Region and time"),
            ("♿", "Accessibility", "Motion and contrast"), ("🛠", "Advanced", "Developer options"),
        };
        foreach (var s in list)
            wrap.Children.Add(Tile(s.Glyph, s.Name, s.Desc, 200, null, null, () => ShowToast($"{s.Name} opens in the next build.")));
        root.Children.Add(wrap);
    });

    // ---------- Create server ----------
    void ShowCreate() => ShowView("＋", "New server", "Start something new.", false, root =>
    {
        root.Children.Add(Heading("Create your space", "Give your community a name — you can change everything later."));
        var name = new TextBox { Width = 380, Height = 46, HorizontalAlignment = HorizontalAlignment.Left, Tag = "Name your server" };
        var go = Btn("Launch it  ✦", "Primary", 22);
        go.Margin = new Thickness(0, 14, 0, 0); go.HorizontalAlignment = HorizontalAlignment.Left;
        go.Click += (_, _) => ShowToast(name.Text.Trim().Length == 0 ? "Pick a name first ✎" : $"“{name.Text.Trim()}” will exist once the backend is connected.");
        root.Children.Add(Card(new StackPanel { Children = { name, go } }, 22));
    });
}
