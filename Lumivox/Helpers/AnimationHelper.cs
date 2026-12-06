using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Lumivox.Helpers;

public static class MotionSettings
{
    public static bool ReduceMotion { get; set; }
}

public static class AnimationHelper
{
    public static Color C(string hex)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return (Color)ColorConverter.ConvertFromString("#FF8B5CFF");
        }
    }

    public static Brush R(string key) => (Brush)Application.Current.FindResource(key);
    public static Style S(string key) => (Style)Application.Current.FindResource(key);

    public static Color Shade(Color c, double f)
    {
        byte M(byte v) => (byte)Math.Clamp(f < 0 ? v * (1 + f) : v + (255 - v) * f, 0, 255);
        return Color.FromRgb(M(c.R), M(c.G), M(c.B));
    }

    public static void FadeIn(UIElement el, double delayMs = 0, double dx = 0, double dy = 14)
    {
        if (MotionSettings.ReduceMotion)
        {
            el.Opacity = 1;
            el.RenderTransform = Transform.Identity;
            return;
        }

        double target = el.Opacity > 0 ? el.Opacity : 1;
        var tt = new TranslateTransform(dx, dy);
        el.RenderTransform = tt;
        var dur = TimeSpan.FromMilliseconds(420);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var begin = TimeSpan.FromMilliseconds(delayMs);

        el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, target, dur) { BeginTime = begin, EasingFunction = ease });
        tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(dx, 0, dur) { BeginTime = begin, EasingFunction = ease });
        tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, 0, dur) { BeginTime = begin, EasingFunction = ease });
    }

    public static void Stagger(Panel p, double step = 45)
    {
        int i = 0;
        foreach (UIElement c in p.Children)
        {
            FadeIn(c, Math.Min(i++, 14) * step);
        }
    }

    public static void ScalePop(UIElement el)
    {
        if (MotionSettings.ReduceMotion) return;
        var st = new ScaleTransform(0.75, 0.75);
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.RenderTransform = st;
        var anim = new DoubleAnimation(0.75, 1.0, TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 }
        };
        st.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
    }

    public static void Hover(Border b, Color rest, Color hover)
    {
        var brush = new SolidColorBrush(rest);
        b.Background = brush;
        b.MouseEnter += (_, _) =>
        {
            if (MotionSettings.ReduceMotion) { brush.Color = hover; return; }
            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(hover, TimeSpan.FromMilliseconds(140)));
        };
        b.MouseLeave += (_, _) =>
        {
            if (MotionSettings.ReduceMotion) { brush.Color = rest; return; }
            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(rest, TimeSpan.FromMilliseconds(240)));
        };
    }

    public static void DismissSlideOut(UIElement el, Action onCompleted)
    {
        if (MotionSettings.ReduceMotion)
        {
            onCompleted();
            return;
        }

        var dur = TimeSpan.FromMilliseconds(280);
        var fade = new DoubleAnimation(0, dur);
        fade.Completed += (_, _) => onCompleted();

        if (el.RenderTransform is not TranslateTransform tt)
        {
            tt = new TranslateTransform();
            el.RenderTransform = tt;
        }

        tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(90, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
        el.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
