using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Lumivox.Helpers;
using Lumivox.Shared.Models;
using Lumivox.ViewModels;

namespace Lumivox.Views;

public partial class KnocksView : UserControl
{
    public KnocksView()
    {
        InitializeComponent();
    }

    private void KnockAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.DataContext is not FriendRequestDto req || DataContext is not KnocksViewModel vm)
            return;

        bool accept = btn.Tag?.ToString() == "accept";
        DependencyObject? cur = btn;
        Border? card = null;
        while (cur is not null)
        {
            if (cur is Border b && b.Name == "CardBorder") { card = b; break; }
            cur = VisualTreeHelper.GetParent(cur);
        }

        if (card is not null)
        {
            AnimationHelper.DismissSlideOut(card, async () =>
            {
                if (accept) await vm.AcceptAsync(req);
                else await vm.IgnoreAsync(req);
            });
        }
    }
}
